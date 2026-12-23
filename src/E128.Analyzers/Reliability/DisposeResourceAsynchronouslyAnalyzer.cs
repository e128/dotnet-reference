using System;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128356: Flags a using declaration or statement over an async-disposable value in a context
///     that can await. The await using form releases the resource without blocking the thread.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DisposeResourceAsynchronouslyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128356";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Dispose asynchronously",
        "Use await using for a resource that implements IAsyncDisposable",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A using statement over an IAsyncDisposable calls the blocking Dispose method. The await using form calls DisposeAsync and yields the thread while the resource is released.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (XunitTestHelper.IsTestCompilation(start.Compilation, start.CancellationToken))
            {
                return;
            }

            var asyncDisposable = start.Compilation.GetTypeByMetadataName(AsyncDisposableTypeName);
            if (asyncDisposable is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeLocalDeclaration(nodeContext, asyncDisposable),
                SyntaxKind.LocalDeclarationStatement);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeUsingStatement(nodeContext, asyncDisposable),
                SyntaxKind.UsingStatement);
        });
    }

    private static void AnalyzeLocalDeclaration(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol asyncDisposable)
    {
        var statement = (LocalDeclarationStatementSyntax)context.Node;
        if (!statement.UsingKeyword.IsKind(SyntaxKind.UsingKeyword)
            || statement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)
            || statement.Declaration is not { Variables.Count: 1 } declaration
            || declaration.Variables[0] is not { Initializer: not null } variable
            || context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not ILocalSymbol local)
        {
            return;
        }

        Analyze(context, statement, statement.UsingKeyword, local.Type, asyncDisposable);
    }

    private static void AnalyzeUsingStatement(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol asyncDisposable)
    {
        var statement = (UsingStatementSyntax)context.Node;
        if (statement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)
            || statement.Declaration is not { Variables.Count: 1 } declaration
            || declaration.Variables[0] is not { Initializer: not null } variable
            || context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not ILocalSymbol local)
        {
            return;
        }

        Analyze(context, statement, statement.UsingKeyword, local.Type, asyncDisposable);
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        StatementSyntax statement,
        SyntaxToken usingKeyword,
        ITypeSymbol type,
        INamedTypeSymbol asyncDisposable)
    {
        if (!IsAsyncDisposable(type, asyncDisposable) || !CanAwait(statement, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, usingKeyword.GetLocation()));
    }

    private static bool IsAsyncDisposable(ITypeSymbol type, INamedTypeSymbol asyncDisposable)
    {
        if (TypeSymbols.Implements(type, asyncDisposable))
        {
            return true;
        }

        if (type is not ITypeParameterSymbol parameter)
        {
            return false;
        }

        foreach (var constraint in parameter.ConstraintTypes)
        {
            if (SymbolEqualityComparer.Default.Equals(constraint, asyncDisposable))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     The scope can become await using when its own function is async or returns a task type.
    ///     A lock between the statement and its function blocks the rewrite.
    /// </summary>
    private static bool CanAwait(StatementSyntax statement, SyntaxNodeAnalysisContext context)
    {
        for (var node = statement.Parent; node is not null; node = node.Parent)
        {
            switch (node)
            {
                case LockStatementSyntax:
                case AccessorDeclarationSyntax:
                    return false;

                case LocalFunctionStatementSyntax localFunction:
                    return HasAsyncModifier(localFunction.Modifiers)
                           || ReturnsTask(context.SemanticModel.GetDeclaredSymbol(
                               localFunction,
                               context.CancellationToken));

                case MethodDeclarationSyntax method:
                    return HasAsyncModifier(method.Modifiers)
                           || ReturnsTask(context.SemanticModel.GetDeclaredSymbol(
                               method,
                               context.CancellationToken));

                case GlobalStatementSyntax:
                    return true;

                case AnonymousFunctionExpressionSyntax lambda:
                    return HasAsyncModifier(lambda.Modifiers) || LambdaReturnsTask(lambda, context);

                default:
                    continue;
            }
        }

        return false;
    }

    private static bool HasAsyncModifier(SyntaxTokenList modifiers)
    {
        return modifiers.Any(SyntaxKind.AsyncKeyword);
    }

    private static bool ReturnsTask(IMethodSymbol? method)
    {
        return method is not null && TaskTypes.IsTaskOrValueTask(method.ReturnType);
    }

    private static bool LambdaReturnsTask(
        AnonymousFunctionExpressionSyntax lambda,
        SyntaxNodeAnalysisContext context)
    {
        var typeInfo = context.SemanticModel.GetTypeInfo(lambda, context.CancellationToken);
        var type = typeInfo.Type ?? typeInfo.ConvertedType;
        return type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke }
               && TaskTypes.IsTaskOrValueTask(invoke.ReturnType);
    }
}
