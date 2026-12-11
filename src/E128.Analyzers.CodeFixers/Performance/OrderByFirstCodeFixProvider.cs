using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(OrderByFirstCodeFixProvider))]
[Shared]
public sealed class OrderByFirstCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [OrderByFirstAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var outerInvocation = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
            .FirstAncestorOrSelf<InvocationExpressionSyntax>(candidate => candidate.Span == diagnostic.Location.SourceSpan);

        if (outerInvocation is null
            || TryBuildReplacement(outerInvocation) is not { } built)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null
            || !PreservesSelection(outerInvocation, built.Access, built.Replacement, rootAndModel.Value.SemanticModel, context.CancellationToken))
        {
            return;
        }

        var replacement = built.Replacement;

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Replace with MinBy/MaxBy",
            nameof(OrderByFirstCodeFixProvider),
            ct => ReplaceAsync(context.Document, root, outerInvocation, replacement, ct));
    }

    private static (MemberAccessExpressionSyntax Access, InvocationExpressionSyntax Replacement)? TryBuildReplacement(
        InvocationExpressionSyntax outerInvocation)
    {
        if (outerInvocation.Expression is not MemberAccessExpressionSyntax foundAccess
            || foundAccess.Expression is not InvocationExpressionSyntax innerInvocation
            || innerInvocation.Expression is not MemberAccessExpressionSyntax innerAccess)
        {
            return null;
        }

        var innerName = innerAccess.Name.Identifier.ValueText;
        var isDescending = string.Equals(innerName, "OrderByDescending", StringComparison.Ordinal);
        var replacementName = isDescending ? "MaxBy" : "MinBy";

        var newAccess = innerAccess
            .WithExpression(innerAccess.Expression)
            .WithName(innerAccess.Name.WithIdentifier(
                SyntaxFactory.Identifier(replacementName)));

        var replacement = SyntaxFactory
            .InvocationExpression(newAccess, innerInvocation.ArgumentList)
            .WithTriviaFrom(outerInvocation);
        return (foundAccess, replacement);
    }

    private static Task<Document> ReplaceAsync(
        Document document,
        SyntaxNode root,
        InvocationExpressionSyntax outerInvocation,
        InvocationExpressionSyntax replacement,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(outerInvocation, replacement)));
    }

    /// <summary>
    ///     First() throws on an empty sequence for every element type, while MinBy and MaxBy throw
    ///     only for a non-nullable value type. MinBy and MaxBy also skip a null key, while OrderBy
    ///     sorts a null key first. The fix declines a reference-type or nullable element for First,
    ///     and a reference-type or nullable key for every shape.
    /// </summary>
    private static bool PreservesSelection(
        InvocationExpressionSyntax outerInvocation,
        MemberAccessExpressionSyntax outerAccess,
        InvocationExpressionSyntax replacement,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (!HasMinByAndMaxBy(semanticModel.Compilation))
        {
            return false;
        }

        var elementType = semanticModel.GetTypeInfo(outerInvocation, cancellationToken).Type;
        var isFirst = string.Equals(outerAccess.Name.Identifier.ValueText, "First", StringComparison.Ordinal);
        if (isFirst && !IsNonNullableValueType(elementType))
        {
            return false;
        }

        if (outerAccess.Expression is not InvocationExpressionSyntax orderBy
            || orderBy.ArgumentList.Arguments.Count is not 1)
        {
            return false;
        }

        var selectorType = semanticModel.GetTypeInfo(orderBy.ArgumentList.Arguments[0].Expression, cancellationToken).ConvertedType as INamedTypeSymbol;
        if (selectorType?.DelegateInvokeMethod is not { } invoke
            || !IsNonNullableValueType(invoke.ReturnType))
        {
            return false;
        }

        return semanticModel.GetSpeculativeSymbolInfo(
            outerInvocation.SpanStart,
            replacement,
            SpeculativeBindingOption.BindAsExpression).Symbol is IMethodSymbol rewritten
            && IsEnumerableMinByOrMaxBy(rewritten);
    }

    private static bool IsNonNullableValueType(ITypeSymbol? type)
    {
        return type is { IsValueType: true }
            && type.OriginalDefinition.SpecialType is not SpecialType.System_Nullable_T;
    }

    private static bool HasMinByAndMaxBy(Compilation compilation)
    {
        var enumerable = compilation.GetTypeByMetadataName("System.Linq.Enumerable");
        return enumerable is not null
            && !enumerable.GetMembers("MinBy").IsEmpty
            && !enumerable.GetMembers("MaxBy").IsEmpty;
    }

    private static bool IsEnumerableMinByOrMaxBy(IMethodSymbol method)
    {
        var original = method.ReducedFrom ?? method;
        return (string.Equals(original.Name, "MinBy", StringComparison.Ordinal)
                || string.Equals(original.Name, "MaxBy", StringComparison.Ordinal))
            && string.Equals(
                original.ContainingType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                "global::System.Linq.Enumerable",
                StringComparison.Ordinal);
    }
}
