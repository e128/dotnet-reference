using System;
using System.Collections.Immutable;
using System.Threading;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128289: Flags a return of a local that the method disposes before the caller receives it.
///     A using scope or an explicit dispose runs before the return value reaches the caller.
///     Ported from IDisposableAnalyzers IDISP011.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReturnedDisposedInstanceAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128289";

    private const string DisposableTypeName = "System.IDisposable";

    private const string AsyncDisposableTypeName = "System.IAsyncDisposable";

    private const string DisposeMethodName = "Dispose";

    private const string DisposeAsyncMethodName = "DisposeAsync";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Disposed instance is returned",
        "The returned instance is disposed. Return it before disposal, or do not dispose it.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A using scope or an explicit dispose runs before the caller receives the value. The caller holds a disposed instance. Ported from IDisposableAnalyzers IDISP011.");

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
            nodeContext => AnalyzeReturn(nodeContext, disposable, asyncDisposable),
            SyntaxKind.ReturnStatement);
    }

    private static void AnalyzeReturn(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable)
    {
        var returnStatement = (ReturnStatementSyntax)context.Node;

        if (FindReturnedSymbol(returnStatement, context) is not { } target
            || !IsDisposable(target.Type, disposable, asyncDisposable)
            || !IsDisposedBefore(returnStatement, target.Symbol, disposable, asyncDisposable, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, target.Expression.GetLocation()));
    }

    private static (ExpressionSyntax Expression, ISymbol Symbol, ITypeSymbol Type)? FindReturnedSymbol(
        ReturnStatementSyntax returnStatement,
        SyntaxNodeAnalysisContext context)
    {
        if (returnStatement.Expression is null)
        {
            return null;
        }

        var expression = Unwrap(returnStatement.Expression);

        if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax)
            || context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol is not { } symbol
            || symbol is not (ILocalSymbol or IParameterSymbol)
            || context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type is not { } type)
        {
            return null;
        }

        return (expression, symbol, type);
    }

    private static bool IsDisposedBefore(
        ReturnStatementSyntax returnStatement,
        ISymbol symbol,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var ancestor in returnStatement.Ancestors())
        {
            if (IsBoundary(ancestor))
            {
                return false;
            }

            if (DisposalAt(ancestor, returnStatement, symbol, disposable, asyncDisposable, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBoundary(SyntaxNode ancestor)
    {
        return ancestor is AnonymousFunctionExpressionSyntax
            or LocalFunctionStatementSyntax
            or AccessorDeclarationSyntax
            or BaseMethodDeclarationSyntax;
    }

    private static bool DisposalAt(
        SyntaxNode ancestor,
        ReturnStatementSyntax returnStatement,
        ISymbol symbol,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        SyntaxNodeAnalysisContext context)
    {
        if (ancestor is UsingStatementSyntax usingStatement)
        {
            return usingStatement.Statement.Span.Contains(returnStatement.Span)
                   && UsingSymbol(usingStatement, context.SemanticModel, context.CancellationToken)
                   is { } usingSymbol
                   && SymbolEqualityComparer.Default.Equals(usingSymbol, symbol);
        }

        return ancestor is BlockSyntax block
               && BlockDisposes(block, returnStatement, symbol, disposable, asyncDisposable, context);
    }

    private static bool BlockDisposes(
        BlockSyntax block,
        ReturnStatementSyntax returnStatement,
        ISymbol symbol,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var statement in block.Statements)
        {
            if (statement.Span.Contains(returnStatement.Span))
            {
                return false;
            }

            if (IsUsingDeclaration(statement, symbol, context)
                || IsDisposeStatement(statement, symbol, disposable, asyncDisposable, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUsingDeclaration(
        StatementSyntax statement,
        ISymbol symbol,
        SyntaxNodeAnalysisContext context)
    {
        if (statement is not LocalDeclarationStatementSyntax localDeclaration
            || !localDeclaration.UsingKeyword.IsKind(SyntaxKind.UsingKeyword))
        {
            return false;
        }

        foreach (var variable in localDeclaration.Declaration.Variables)
        {
            if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is { } declared
                && SymbolEqualityComparer.Default.Equals(declared, symbol))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDisposeStatement(
        StatementSyntax statement,
        ISymbol symbol,
        INamedTypeSymbol? disposable,
        INamedTypeSymbol? asyncDisposable,
        SyntaxNodeAnalysisContext context)
    {
        if (statement is not ExpressionStatementSyntax expressionStatement
            || Unwrap(expressionStatement.Expression) is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax member
            || invocation.ArgumentList.Arguments.Count is not 0
            || !IsDisposeName(member.Name.Identifier.ValueText)
            || !SymbolEqualityComparer.Default.Equals(
                context.SemanticModel.GetSymbolInfo(member.Expression, context.CancellationToken).Symbol,
                symbol)
            || context.SemanticModel.GetTypeInfo(member.Expression, context.CancellationToken).Type
            is not { } receiverType)
        {
            return false;
        }

        return IsDisposable(receiverType, disposable, asyncDisposable);
    }

    private static bool IsDisposeName(string name)
    {
        return string.Equals(name, DisposeMethodName, StringComparison.Ordinal)
               || string.Equals(name, DisposeAsyncMethodName, StringComparison.Ordinal);
    }

    private static ISymbol? UsingSymbol(
        UsingStatementSyntax usingStatement,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (usingStatement.Declaration is { Variables.Count: 1 } declaration)
        {
            return model.GetDeclaredSymbol(declaration.Variables[0], cancellationToken);
        }

        return usingStatement.Expression is { } expression
            ? model.GetSymbolInfo(expression, cancellationToken).Symbol
            : null;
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

        while (current is AwaitExpressionSyntax awaitExpression)
        {
            current = awaitExpression.Expression;
        }

        return current;
    }
}
