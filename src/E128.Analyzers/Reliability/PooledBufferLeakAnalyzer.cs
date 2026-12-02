using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128270: A local assigned from ArrayPool&lt;T&gt;.Rent must reach Return, or leave the method
///     in an explicit ownership transfer. A buffer that never returns stays checked out for the
///     lifetime of the pool.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PooledBufferLeakAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128270";

    private const string ArrayPoolMetadataName = "System.Buffers.ArrayPool`1";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Rented pooled buffer is never returned",
        "'{0}' is rented from a pool and never returned in this method",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A rented array stays checked out until Return. Return it from a finally block, or pass ownership " +
        "to a method that returns it. A leaked buffer is never reused by the pool.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static startContext =>
        {
            _ = MetadataTypes.TryRegisterForTypes(
                startContext,
                ArrayPoolMetadataName,
                AnalyzeInvocation,
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> poolTypes)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "Rent", StringComparison.Ordinal)
            || invocation.ArgumentList.Arguments.Count is not 1)
        {
            return;
        }

        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.ContainsOriginalDefinition(poolTypes, method.ContainingType)
            || FindBufferSymbol(invocation, model, cancellationToken) is not { } buffer)
        {
            return;
        }

        var scope = FindScope(invocation);
        if (scope is null || IsReturnedOrTransferred(buffer, scope, poolTypes, model, cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), buffer.Name));
    }

    private static ILocalSymbol? FindBufferSymbol(
        InvocationExpressionSyntax rent,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var target = rent.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } =>
                model.GetDeclaredSymbol(declarator, cancellationToken),
            AssignmentExpressionSyntax assignment when assignment.Right == rent =>
                model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
            _ => null
        };

        return target as ILocalSymbol;
    }

    private static SyntaxNode? FindScope(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is MemberDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)
            {
                return ancestor;
            }
        }

        return null;
    }

    private static bool IsReturnedOrTransferred(
        ILocalSymbol buffer,
        SyntaxNode scope,
        ImmutableArray<INamedTypeSymbol> poolTypes,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in scope.DescendantNodesAndSelf())
        {
            if (node is InvocationExpressionSyntax invocation
                && IsPoolReturn(invocation, poolTypes, model, cancellationToken)
                && invocation.ArgumentList.Arguments.Count > 0
                && SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(invocation.ArgumentList.Arguments[0].Expression, cancellationToken).Symbol,
                    buffer))
            {
                return true;
            }

            if (node is ReturnStatementSyntax { Expression: { } returnedValue }
                && RefersTo(returnedValue, buffer, model, cancellationToken))
            {
                return true;
            }

            if (node is ArrowExpressionClauseSyntax { Expression: var transferredValue }
                && RefersTo(transferredValue, buffer, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPoolReturn(
        InvocationExpressionSyntax invocation,
        ImmutableArray<INamedTypeSymbol> poolTypes,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return invocation.Expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "Return", StringComparison.Ordinal)
               && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && MetadataTypes.ContainsOriginalDefinition(poolTypes, method.ContainingType);
    }

    private static bool RefersTo(
        ExpressionSyntax expression,
        ILocalSymbol buffer,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var current = expression;
        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return SymbolEqualityComparer.Default.Equals(
            model.GetSymbolInfo(current, cancellationToken).Symbol,
            buffer);
    }
}
