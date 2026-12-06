using System;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128288: Flags a dispose of an injected parameter. The caller owns the value, so the
///     receiver must not release it. Ported from IDisposableAnalyzers IDISP007.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InjectedDisposableDisposedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128288";

    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private const string DisposeMethodName = "Dispose";

    private const string DisposeAsyncMethodName = "DisposeAsync";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Injected disposable is disposed",
        "An injected disposable is disposed. Let the injector dispose it.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "The caller owns an injected value. Disposing it in the receiver releases a resource the caller still expects. Ported from IDisposableAnalyzers IDISP007.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var disposable = context.Compilation.GetTypeByMetadataName(DisposableTypeName);
        var asyncDisposable = context.Compilation.GetTypeByMetadataName(AsyncDisposableTypeName);

        if (disposable is null && asyncDisposable is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, disposable, asyncDisposable),
            SyntaxKind.InvocationExpression);

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeUsingStatement(nodeContext, disposable, asyncDisposable),
            SyntaxKind.UsingStatement);
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.Expression is not MemberAccessExpressionSyntax member
            || invocation.ArgumentList.Arguments.Count is not 0
            || !IsDisposeName(member.Name.Identifier.ValueText)
            || ReceiverParameter(member.Expression, disposable, asyncDisposable, context) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static void AnalyzeUsingStatement(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable)
    {
        var usingStatement = (UsingStatementSyntax)context.Node;

        if (usingStatement.Expression is not { } expression
            || ReceiverParameter(expression, disposable, asyncDisposable, context) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, expression.GetLocation()));
    }

    private static IParameterSymbol? ReceiverParameter(
        ExpressionSyntax expression,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        SyntaxNodeAnalysisContext context)
    {
        var current = Unwrap(expression);

        if (context.SemanticModel.GetSymbolInfo(current, context.CancellationToken).Symbol
            is not IParameterSymbol { RefKind: RefKind.None } parameter
            || !IsDisposable(parameter.Type, disposable, asyncDisposable))
        {
            return null;
        }

        return parameter;
    }

    private static bool IsDisposeName(string name)
    {
        return string.Equals(name, DisposeMethodName, StringComparison.Ordinal)
               || string.Equals(name, DisposeAsyncMethodName, StringComparison.Ordinal);
    }

    private static bool IsDisposable(
        ITypeSymbol type,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable)
    {
        return !IsTaskLike(type)
               && (Implements(type, disposable) || Implements(type, asyncDisposable));
    }

    private static bool IsTaskLike(ITypeSymbol type)
    {
        return TypeSymbols.IsNamed(type, "Task", "System.Threading.Tasks")
               || TypeSymbols.IsNamed(type, "ValueTask", "System.Threading.Tasks");
    }

    private static bool Implements(ITypeSymbol type, INamedTypeSymbol? interfaceType)
    {
        if (interfaceType is null)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(type, interfaceType))
        {
            return true;
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(implemented, interfaceType))
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current;
    }
}
