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
///     E128290: Flags a task returned from a using scope, because the scope disposes its
///     resource before the task completes. Ported from IDisposableAnalyzers IDISP013.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TaskReturnedFromUsingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128290";

    private const string TaskTypeName = "System.Threading.Tasks.Task";

    private const string TaskOfTTypeName = "System.Threading.Tasks.Task`1";

    private const string ValueTaskTypeName = "System.Threading.Tasks.ValueTask";

    private const string ValueTaskOfTTypeName = "System.Threading.Tasks.ValueTask`1";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Task is returned from a using scope",
        "The task is returned from a using scope. Await it before the scope ends.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A using scope disposes its resource when the method returns, before the task completes. The caller can observe a disposed resource. Ported from IDisposableAnalyzers IDISP013.");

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

        var task = context.Compilation.GetTypeByMetadataName(TaskTypeName);
        var taskOfT = context.Compilation.GetTypeByMetadataName(TaskOfTTypeName);
        var valueTask = context.Compilation.GetTypeByMetadataName(ValueTaskTypeName);
        var valueTaskOfT = context.Compilation.GetTypeByMetadataName(ValueTaskOfTTypeName);

        if (task is null && valueTask is null)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeReturn(nodeContext, task, taskOfT, valueTask, valueTaskOfT),
            SyntaxKind.ReturnStatement);
    }

    private static void AnalyzeReturn(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? task,
        INamedTypeSymbol? taskOfT,
        INamedTypeSymbol? valueTask,
        INamedTypeSymbol? valueTaskOfT)
    {
        var returnStatement = (ReturnStatementSyntax)context.Node;
        if (returnStatement.Expression is null
            || returnStatement.Expression is AwaitExpressionSyntax
            || Unwrap(returnStatement.Expression) is not InvocationExpressionSyntax invocation
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol method
            || !IsTaskLike(method.ReturnType, task, taskOfT, valueTask, valueTaskOfT)
            || Receiver(invocation) is not { } receiver
            || context.SemanticModel.GetSymbolInfo(receiver, context.CancellationToken).Symbol is not { } receiverSymbol)
        {
            return;
        }

        if (FindUsingSymbol(returnStatement, receiverSymbol, context.SemanticModel, context.CancellationToken) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsTaskLike(
        ITypeSymbol type,
        INamedTypeSymbol? task,
        INamedTypeSymbol? taskOfT,
        INamedTypeSymbol? valueTask,
        INamedTypeSymbol? valueTaskOfT)
    {
        return TypeSymbols.DerivesFrom(type, task)
               || TypeSymbols.MatchesOriginalDefinition(type, taskOfT)
               || TypeSymbols.DerivesFrom(type, valueTask)
               || TypeSymbols.MatchesOriginalDefinition(type, valueTaskOfT);
    }

    private static ExpressionSyntax? Receiver(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Expression,
            IdentifierNameSyntax identifier => identifier,
            _ => null
        };
    }

    private static ISymbol? FindUsingSymbol(
        ReturnStatementSyntax returnStatement,
        ISymbol receiver,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var ancestor in returnStatement.Ancestors())
        {
            if (IsBoundary(ancestor))
            {
                return null;
            }

            if (FindUsingAt(ancestor, returnStatement, receiver, model, cancellationToken) is { } usingSymbol)
            {
                return usingSymbol;
            }
        }

        return null;
    }

    private static bool IsBoundary(SyntaxNode ancestor)
    {
        return ancestor is AnonymousFunctionExpressionSyntax
            or LocalFunctionStatementSyntax
            or AccessorDeclarationSyntax
            or BaseMethodDeclarationSyntax;
    }

    private static ISymbol? FindUsingAt(
        SyntaxNode ancestor,
        ReturnStatementSyntax returnStatement,
        ISymbol receiver,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (ancestor is UsingStatementSyntax usingStatement)
        {
            return usingStatement.Statement.Span.Contains(returnStatement.Span)
                   && UsingSymbol(usingStatement, model, cancellationToken) is { } usingSymbol
                   && SymbolEqualityComparer.Default.Equals(usingSymbol, receiver)
                ? usingSymbol
                : null;
        }

        return ancestor is BlockSyntax block
            ? FindUsingDeclaration(block, returnStatement, receiver, model, cancellationToken)
            : null;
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

    private static ISymbol? FindUsingDeclaration(
        BlockSyntax block,
        ReturnStatementSyntax returnStatement,
        ISymbol receiver,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var statement in block.Statements)
        {
            if (statement.Span.Contains(returnStatement.Span))
            {
                return null;
            }

            if (statement is not LocalDeclarationStatementSyntax localDeclaration
                || !localDeclaration.UsingKeyword.IsKind(SyntaxKind.UsingKeyword))
            {
                continue;
            }

            foreach (var variable in localDeclaration.Declaration.Variables)
            {
                if (model.GetDeclaredSymbol(variable, cancellationToken) is { } declared
                    && SymbolEqualityComparer.Default.Equals(declared, receiver))
                {
                    return declared;
                }
            }
        }

        return null;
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
