using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128431: adds <c lang="csharp">JsonSerializerDefaults.Web</c> to the source
///     context when that change removes every option mismatch. A context with another mismatched
///     option declines the fix.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(JsonContextHttpOptionsCodeFixProvider))]
[Shared]
public sealed class JsonContextHttpOptionsCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Add JsonSerializerDefaults.Web to the source context";

    private const string ContextAttributeName = "JsonSourceGenerationOptions";

    private const string WebDefaultsExpression = "JsonSerializerDefaults.Web";

    private const string JsonNamespace = "System.Text.Json";

    private const string SerializationNamespace = "System.Text.Json.Serialization";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [JsonContextHttpOptionsAnalyzer.DiagnosticId];

    /// <inheritdoc />
    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node is not MemberAccessExpressionSyntax memberAccess)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || semanticModel.GetSymbolInfo(memberAccess, context.CancellationToken).Symbol is not IPropertySymbol
            {
                ContainingType: { } contextType
            }
            || !JsonContextHttpOptionsAnalyzer.TryGetContextState(
                contextType,
                semanticModel.Compilation,
                out var state)
            || state is null
            || !state.FixableByAddingWebDefaults)
        {
            return;
        }

        var changed = await ApplyAsync(
                context.Document.Project.Solution,
                contextType,
                state,
                context.CancellationToken)
            .ConfigureAwait(false);
        if (changed is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(JsonContextHttpOptionsCodeFixProvider),
            _ => Task.FromResult(changed));
    }

    private static async Task<Solution?> ApplyAsync(
        Solution solution,
        INamedTypeSymbol contextType,
        JsonContextHttpOptionsAnalyzer.ContextState state,
        CancellationToken cancellationToken)
    {
        if (state.OptionsAttribute?.ApplicationSyntaxReference is { } attributeReference)
        {
            return await ApplyToAttributeAsync(solution, attributeReference, state.Defaults, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var declarationReference in contextType.DeclaringSyntaxReferences)
        {
            var updated = await ApplyToDeclarationAsync(solution, declarationReference, cancellationToken)
                .ConfigureAwait(false);
            if (updated is not null)
            {
                return updated;
            }
        }

        return null;
    }

    private static async Task<Solution?> ApplyToAttributeAsync(
        Solution solution,
        SyntaxReference attributeReference,
        JsonContextHttpOptionsAnalyzer.ContextDefaults defaults,
        CancellationToken cancellationToken)
    {
        var document = solution.GetDocument(attributeReference.SyntaxTree);
        if (document is null)
        {
            return null;
        }

        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return null;
        }

        var attributeNode = root.FindNode(attributeReference.Span);
        if ((attributeNode as AttributeSyntax ?? attributeNode.FirstAncestorOrSelf<AttributeSyntax>()) is not { } attribute)
        {
            return null;
        }

        var newAttribute = AddWebDefaultsArgument(attribute, defaults);
        if (newAttribute is null)
        {
            return null;
        }

        var newRoot = UsingDirectives.AddIfMissing(root.ReplaceNode(attribute, newAttribute), JsonNamespace);
        return solution.WithDocumentSyntaxRoot(document.Id, newRoot);
    }

    private static async Task<Solution?> ApplyToDeclarationAsync(
        Solution solution,
        SyntaxReference declarationReference,
        CancellationToken cancellationToken)
    {
        var document = solution.GetDocument(declarationReference.SyntaxTree);
        if (document is null)
        {
            return null;
        }

        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null
            || root.FindNode(declarationReference.Span, getInnermostNodeForTie: true) is not TypeDeclarationSyntax declaration)
        {
            return null;
        }

        var newDeclaration = AddWebDefaultsAttribute(declaration);
        var newRoot = UsingDirectives.AddIfMissing(root.ReplaceNode(declaration, newDeclaration), SerializationNamespace);
        newRoot = UsingDirectives.AddIfMissing(newRoot, JsonNamespace);
        return solution.WithDocumentSyntaxRoot(document.Id, newRoot);
    }

    private static AttributeSyntax? AddWebDefaultsArgument(
        AttributeSyntax attribute,
        JsonContextHttpOptionsAnalyzer.ContextDefaults defaults)
    {
        var expression = SyntaxFactory.ParseExpression(WebDefaultsExpression);
        if (defaults is JsonContextHttpOptionsAnalyzer.ContextDefaults.General)
        {
            if (attribute.ArgumentList is null)
            {
                return null;
            }

            var positional = FindFirstPositionalArgument(attribute.ArgumentList.Arguments);
            if (positional is null)
            {
                return null;
            }

            var replaced = positional.WithExpression(expression.WithTriviaFrom(positional.Expression));
            return attribute.WithArgumentList(attribute.ArgumentList.WithArguments(
                attribute.ArgumentList.Arguments.Replace(positional, replaced)));
        }

        if (defaults is not JsonContextHttpOptionsAnalyzer.ContextDefaults.None)
        {
            return null;
        }

        var newArgument = SyntaxFactory.AttributeArgument(expression);
        if (attribute.ArgumentList is null)
        {
            return attribute.WithArgumentList(SyntaxFactory.AttributeArgumentList(
                SyntaxFactory.SingletonSeparatedList(newArgument)));
        }

        var arguments = attribute.ArgumentList.Arguments;
        if (arguments.Count is 0)
        {
            return attribute.WithArgumentList(attribute.ArgumentList.WithArguments(
                SyntaxFactory.SingletonSeparatedList(newArgument)));
        }

        var nodes = new List<SyntaxNodeOrToken>(arguments.Count * 2 + 1) { newArgument };
        foreach (var argument in arguments)
        {
            nodes.Add(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space));
            nodes.Add(argument);
        }

        return attribute.WithArgumentList(attribute.ArgumentList.WithArguments(
            SyntaxFactory.SeparatedList<AttributeArgumentSyntax>(nodes)));
    }

    private static AttributeArgumentSyntax? FindFirstPositionalArgument(SeparatedSyntaxList<AttributeArgumentSyntax> arguments)
    {
        foreach (var argument in arguments)
        {
            if (argument.NameColon is null && argument.NameEquals is null)
            {
                return argument;
            }
        }

        return null;
    }

    private static TypeDeclarationSyntax AddWebDefaultsAttribute(TypeDeclarationSyntax declaration)
    {
        var argument = SyntaxFactory.AttributeArgument(SyntaxFactory.ParseExpression(WebDefaultsExpression));
        var attribute = SyntaxFactory.Attribute(
            SyntaxFactory.IdentifierName(ContextAttributeName),
            SyntaxFactory.AttributeArgumentList(SyntaxFactory.SingletonSeparatedList(argument)));
        var attributeList = SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(attribute))
            .WithLeadingTrivia(declaration.GetLeadingTrivia())
            .WithTrailingTrivia(
                SyntaxFactory.LineFeed,
                SyntaxFactory.Whitespace(FixSyntax.MemberIndentation(declaration)));

        if (declaration.AttributeLists.Count is 0)
        {
            return declaration
                .WithLeadingTrivia(SyntaxFactory.TriviaList())
                .WithAttributeLists(SyntaxFactory.SingletonList(attributeList));
        }

        var first = declaration.AttributeLists[0].WithLeadingTrivia(SyntaxFactory.TriviaList());
        return declaration.WithAttributeLists(
            declaration.AttributeLists.Replace(declaration.AttributeLists[0], first).Insert(0, attributeList));
    }
}
