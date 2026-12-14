using System;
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
///     Code fix for E128340: changes a read-only params array to a params ReadOnlySpan.
///     The fix declines when a reference to the parameter would not compile against a span.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ParamsArrayReadOnlyCodeFixProvider))]
[Shared]
public sealed class ParamsArrayReadOnlyCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Use params ReadOnlySpan";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ParamsArrayReadOnlyAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node is not ParameterSyntax parameter
            || parameter.Type is not ArrayTypeSyntax
            || parameter.AttributeLists.Count is not 0)
        {
            return;
        }

        var semanticModel = await context.Document
            .GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);

        if (semanticModel is null
            || !KeepsCompilingAfterRewrite(semanticModel, parameter, context.CancellationToken))
        {
            return;
        }

        RegisterNodeFix<ParameterSyntax>(
            context,
            root,
            Title,
            nameof(ParamsArrayReadOnlyCodeFixProvider),
            static _ => true,
            (typed, cancellationToken) => RewriteAsync(context.Document, typed, cancellationToken),
            getInnermostNodeForTie: true);
    }

    /// <summary>
    ///     Every reference to the parameter must survive the type change. A receiver of an
    ///     extension method whose first parameter is not a span declines, because LINQ binds to
    ///     <c lang="csharp">IEnumerable&lt;T&gt;</c>. A member the span does not declare, and a
    ///     conversion the span cannot make, decline too.
    /// </summary>
    private static bool KeepsCompilingAfterRewrite(
        SemanticModel semanticModel,
        ParameterSyntax parameter,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetDeclaredSymbol(parameter, cancellationToken) is not IParameterSymbol parameterSymbol
            || parameterSymbol.Type is not IArrayTypeSymbol arrayType)
        {
            return false;
        }

        var spanType = semanticModel.Compilation
            .GetTypeByMetadataName("System.ReadOnlySpan`1")
            ?.Construct(arrayType.ElementType);

        if (spanType is null)
        {
            return false;
        }

        if (parameter.FirstAncestorOrSelf<MethodDeclarationSyntax>()?.Body is not { } body)
        {
            return false;
        }

        return body.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(identifier => IsParameterReference(semanticModel, identifier, parameterSymbol, cancellationToken))
            .All(identifier => StaysValidAfterRewrite(semanticModel, identifier, spanType, cancellationToken));
    }

    private static bool IsParameterReference(
        SemanticModel semanticModel,
        IdentifierNameSyntax identifier,
        IParameterSymbol parameterSymbol,
        CancellationToken cancellationToken)
    {
        return string.Equals(identifier.Identifier.ValueText, parameterSymbol.Name, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                   parameterSymbol);
    }

    private static bool StaysValidAfterRewrite(
        SemanticModel semanticModel,
        IdentifierNameSyntax identifier,
        INamedTypeSymbol spanType,
        CancellationToken cancellationToken)
    {
        if (identifier.Parent is MemberAccessExpressionSyntax memberAccess && memberAccess.Expression == identifier)
        {
            return IsSpanCompatibleMemberAccess(semanticModel, memberAccess, spanType, cancellationToken);
        }

        if (identifier.Parent is ArgumentSyntax)
        {
            return false;
        }

        if (identifier.Parent is CommonForEachStatementSyntax
            || (identifier.Parent is ElementAccessExpressionSyntax element && element.Expression == identifier))
        {
            return true;
        }

        var convertedType = semanticModel.GetTypeInfo(identifier, cancellationToken).ConvertedType;

        return convertedType is null
               || (semanticModel.Compilation is CSharpCompilation compilation
                   && compilation.ClassifyConversion(spanType, convertedType).IsImplicit);
    }

    private static bool IsSpanCompatibleMemberAccess(
        SemanticModel semanticModel,
        MemberAccessExpressionSyntax memberAccess,
        INamedTypeSymbol spanType,
        CancellationToken cancellationToken)
    {
        var symbol = semanticModel.GetSymbolInfo(memberAccess, cancellationToken).Symbol;

        if (symbol is IMethodSymbol { ReducedFrom: { } reduced })
        {
            return !reduced.Parameters.IsEmpty && IsSpanType(reduced.Parameters[0].Type);
        }

        return !spanType.GetMembers(memberAccess.Name.Identifier.ValueText).IsEmpty;
    }

    private static bool IsSpanType(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        var definition = named.OriginalDefinition;

        return (string.Equals(definition.MetadataName, "ReadOnlySpan`1", StringComparison.Ordinal)
                || string.Equals(definition.MetadataName, "Span`1", StringComparison.Ordinal))
               && string.Equals(
                   definition.ContainingNamespace.ToDisplayString(),
                   "System",
                   StringComparison.Ordinal);
    }

    private static async Task<Document> RewriteAsync(
        Document document,
        ParameterSyntax parameter,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || parameter.Type is not ArrayTypeSyntax array)
        {
            return document;
        }

        var replacementType = SyntaxFactory
            .ParseTypeName("ReadOnlySpan<" + array.ElementType.WithoutTrivia().ToFullString() + ">")
            .WithTriviaFrom(array)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.ReplaceNode(array, replacementType);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System");
        return document.WithSyntaxRoot(newRoot);
    }
}
