using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128068: moves a statement-position <c lang="csharp">Sort()</c> on a
///     <c lang="csharp">List&lt;T&gt;</c> or an array out of the enclosing loop. The hoist
///     registers only for a local or parameter receiver that no lambda or local function
///     captures. A field receiver stays unfixed, because a call in the loop can mutate it. The
///     receiver and every sort argument must stay invariant across iterations, and the loop
///     body never mutates or escapes the receiver.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SortHoistCodeFixProvider))]
[Shared]
public sealed class SortHoistCodeFixProvider : E128CodeFixProviderBase
{
    private const string ListMetadataName = "System.Collections.Generic.List`1";
    private const string ArrayMetadataName = "System.Array";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [SortInLoopAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
        {
            return;
        }

        var shape = ResolveShape(invocation);
        if (shape is null)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var gates = ResolveSemanticGates(rootAndModel.Value, invocation, shape.Value.Statement, shape.Value.Body, context.CancellationToken);
        if (!gates)
        {
            return;
        }

        var newRoot = TryBuildReplacement(root, shape.Value.Statement, shape.Value.Loop, shape.Value.Body);
        if (newRoot is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Sort once before the loop",
            nameof(SortHoistCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static (ExpressionStatementSyntax Statement, StatementSyntax Loop, BlockSyntax Body)? ResolveShape(
        InvocationExpressionSyntax invocation)
    {
        if (UnwrapParens(invocation.Parent) is not ExpressionStatementSyntax statement
            || statement.Parent is not BlockSyntax body
            || body.Parent is not StatementSyntax loop
            || !ReferenceEquals(LoopContext.FindEnclosingLoopBody(statement), body))
        {
            return null;
        }

        return (statement, loop, body);
    }

    private static bool ResolveSemanticGates(
        (SyntaxNode Root, SemanticModel SemanticModel) rootAndModel,
        InvocationExpressionSyntax invocation,
        StatementSyntax sortStatement,
        BlockSyntax body,
        CancellationToken cancellationToken)
    {
        var semanticModel = rootAndModel.SemanticModel;
        var symbol = semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol;
        if (symbol is not IMethodSymbol method
            || !string.Equals(method.Name, "Sort", StringComparison.Ordinal)
            || !IsOnListOrArray(method, semanticModel.Compilation))
        {
            return false;
        }

        var scanTarget = GetScanTarget(invocation, method);
        if (scanTarget is null)
        {
            return false;
        }

        var receiverSymbol = semanticModel.GetSymbolInfo(scanTarget, cancellationToken).Symbol;
        if (receiverSymbol is not (ILocalSymbol or IParameterSymbol)
            || IsCapturedByNestedFunction(body, receiverSymbol, semanticModel, cancellationToken))
        {
            return false;
        }

        return IsInvariantSort(scanTarget, invocation, body, semanticModel, cancellationToken)
            && LoopBodyNeverMutatesReceiver(body, sortStatement, receiverSymbol, semanticModel, cancellationToken);
    }

    private static bool IsCapturedByNestedFunction(
        BlockSyntax body,
        ISymbol receiverSymbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var member = body.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
        if (member is null)
        {
            return true;
        }

        foreach (var identifier in member.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (SyntaxBoundary.IsInsideNestedFunction(identifier, member)
                && SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    receiverSymbol))
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax? GetScanTarget(InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        if (method.IsStatic)
        {
            return invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression;
        }

        return invocation.Expression is MemberAccessExpressionSyntax access ? access.Expression : null;
    }

    private static bool IsOnListOrArray(IMethodSymbol method, Compilation compilation)
    {
        var containingType = method.ContainingType?.OriginalDefinition;

        return TypeSymbols.Matches(containingType, compilation.GetTypeByMetadataName(ListMetadataName))
            || TypeSymbols.Matches(containingType, compilation.GetTypeByMetadataName(ArrayMetadataName));
    }

    private static bool IsInvariantSort(
        ExpressionSyntax receiver,
        InvocationExpressionSyntax invocation,
        BlockSyntax body,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (LoopContext.ReferencesLoopVariable(receiver, body, semanticModel, cancellationToken))
        {
            return false;
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (LoopContext.ReferencesLoopVariable(argument.Expression, body, semanticModel, cancellationToken))
            {
                return false;
            }
        }

        return true;
    }

    private static bool LoopBodyNeverMutatesReceiver(
        BlockSyntax body,
        StatementSyntax sortStatement,
        ISymbol receiverSymbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in body.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (IsWithinStatement(identifier, sortStatement))
            {
                continue;
            }

            var symbol = semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol;
            if (!SymbolEqualityComparer.Default.Equals(symbol, receiverSymbol))
            {
                continue;
            }

            if (!IsReceiverRead(identifier))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsWithinStatement(IdentifierNameSyntax identifier, StatementSyntax statement)
    {
        for (var node = (SyntaxNode)identifier; node is not null; node = node.Parent)
        {
            if (node == statement)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsReceiverRead(IdentifierNameSyntax identifier)
    {
        var current = WalkToChainTop(identifier);

        if (IsWritten(current) || IsInvokedOn(current) || IsPassedAsArgument(current))
        {
            return false;
        }

        return current != identifier
            || current.Parent is not (AssignmentExpressionSyntax or EqualsValueClauseSyntax);
    }

    private static ExpressionSyntax WalkToChainTop(ExpressionSyntax identifier)
    {
        var current = identifier;
        while (true)
        {
            var parent = current.Parent;
            if (parent is MemberAccessExpressionSyntax access && access.Expression == current)
            {
                current = access;
            }
            else if (parent is ParenthesizedExpressionSyntax parenthesized && parenthesized.Expression == current)
            {
                current = parenthesized;
            }
            else if (parent is ElementAccessExpressionSyntax elementAccess && elementAccess.Expression == current)
            {
                current = elementAccess;
            }
            else
            {
                return current;
            }
        }
    }

    private static bool IsWritten(ExpressionSyntax chain)
    {
        if (chain.Parent is AssignmentExpressionSyntax assignment && ReferenceEquals(assignment.Left, chain))
        {
            return true;
        }

        if (chain.Parent is not (PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax))
        {
            return false;
        }

        var unary = (ExpressionSyntax)chain.Parent;

        return unary.IsKind(SyntaxKind.PreIncrementExpression)
            || unary.IsKind(SyntaxKind.PreDecrementExpression)
            || unary.IsKind(SyntaxKind.PostIncrementExpression)
            || unary.IsKind(SyntaxKind.PostDecrementExpression);
    }

    private static bool IsInvokedOn(ExpressionSyntax chain)
    {
        return chain.Parent is InvocationExpressionSyntax { Expression: { } expression }
            && ReferenceEquals(expression, chain);
    }

    private static bool IsPassedAsArgument(ExpressionSyntax chain)
    {
        return chain.Parent is ArgumentSyntax;
    }

    private static SyntaxNode? TryBuildReplacement(
        SyntaxNode root,
        ExpressionStatementSyntax statement,
        StatementSyntax loop,
        BlockSyntax body)
    {
        if (loop.Parent is not BlockSyntax outerBlock)
        {
            return null;
        }

        if (!body.Statements.Any(s => s == statement))
        {
            return null;
        }

        var newBody = body.WithStatements(SyntaxFactory.List(body.Statements.Where(s => s != statement)));
        var newLoop = loop.ReplaceNode(body, newBody);
        var hoisted = statement.WithLeadingTrivia(FixSyntax.AnchorLeadingTrivia(loop))
            .WithAdditionalAnnotations(Formatter.Annotation);

        var statements = new List<StatementSyntax>(outerBlock.Statements.Count + 1);
        foreach (var existing in outerBlock.Statements)
        {
            if (existing == loop)
            {
                statements.Add(hoisted);
                statements.Add(newLoop);
            }
            else
            {
                statements.Add(existing);
            }
        }

        return root.ReplaceNode(outerBlock, outerBlock.WithStatements(SyntaxFactory.List(statements)));
    }

    private static SyntaxNode? UnwrapParens(SyntaxNode? node)
    {
        while (node is ParenthesizedExpressionSyntax parenthesized)
        {
            node = parenthesized.Expression;
        }

        return node;
    }
}
