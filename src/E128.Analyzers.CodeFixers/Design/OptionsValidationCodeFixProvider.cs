using System;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Design;

/// <summary>
///     Code fix for E128179: appends <c lang="csharp">ValidateDataAnnotations</c> and
///     <c lang="csharp">ValidateOnStart</c> to an options builder chain for an options type that
///     carries validation attributes. The analyzer keeps reporting the shapes the fixer declines.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(OptionsValidationCodeFixProvider))]
[Shared]
public sealed class OptionsValidationCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Add ValidateDataAnnotations and ValidateOnStart";

    private const string DataAnnotationsExtensionsMetadataName = "Microsoft.Extensions.DependencyInjection.OptionsBuilderDataAnnotationsExtensions";
    private const string HostingExtensionsMetadataName = "Microsoft.Extensions.DependencyInjection.OptionsBuilderExtensions";
    private const string OptionsBuilderMetadataName = "Microsoft.Extensions.Options.OptionsBuilder`1";

    private const string ValidateDataAnnotationsMethodName = "ValidateDataAnnotations";
    private const string ValidateOnStartMethodName = "ValidateOnStart";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [OptionsValidationMissingAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (!diagnostic.Properties.TryGetValue(OptionsValidationMissingAnalyzer.HasValidationAttributesPropertyName, out var fixable)
            || !string.Equals(fixable, "true", StringComparison.Ordinal))
        {
            return;
        }

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
            is not InvocationExpressionSyntax registration)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || !TryResolveExtensionTypes(
                semanticModel.Compilation,
                out var hostingExtensions,
                out var optionsBuilderType))
        {
            return;
        }

        var outermost = FindOutermostChainCall(registration);
        if (outermost is null
            || !ProducesOptionsBuilder(outermost, optionsBuilderType, semanticModel, context.CancellationToken))
        {
            return;
        }

        var candidate = BuildCandidate(outermost);
        if (!BindsToValidateOnStart(semanticModel, outermost.SpanStart, candidate, hostingExtensions))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(OptionsValidationCodeFixProvider),
            ct => ReplaceAsync(context.Document, outermost, candidate, ct));
    }

    private static InvocationExpressionSyntax? FindOutermostChainCall(InvocationExpressionSyntax registration)
    {
        var current = registration;
        while (current.Parent is MemberAccessExpressionSyntax access
               && ReferenceEquals(access.Expression, current)
               && access.Parent is InvocationExpressionSyntax parentInvocation)
        {
            current = parentInvocation;
        }

        return current;
    }

    private static bool TryResolveExtensionTypes(
        Compilation compilation,
        [NotNullWhen(true)] out INamedTypeSymbol? hostingExtensions,
        [NotNullWhen(true)] out INamedTypeSymbol? optionsBuilderType)
    {
        hostingExtensions = null;
        optionsBuilderType = null;

        var dataAnnotations = compilation.GetTypeByMetadataName(DataAnnotationsExtensionsMetadataName);
        var hosting = compilation.GetTypeByMetadataName(HostingExtensionsMetadataName);
        var optionsBuilder = compilation.GetTypeByMetadataName(OptionsBuilderMetadataName);

        if (dataAnnotations is null
            || hosting is null
            || optionsBuilder is null
            || !DeclaresGenericExtensionMethod(dataAnnotations, ValidateDataAnnotationsMethodName)
            || !DeclaresGenericExtensionMethod(hosting, ValidateOnStartMethodName))
        {
            return false;
        }

        hostingExtensions = hosting;
        optionsBuilderType = optionsBuilder;
        return true;
    }

    private static bool DeclaresGenericExtensionMethod(INamedTypeSymbol type, string methodName)
    {
        return type.GetMembers(methodName)
            .OfType<IMethodSymbol>()
            .Any(static method => method.TypeArguments.Length is 1);
    }

    private static bool ProducesOptionsBuilder(
        InvocationExpressionSyntax outermost,
        INamedTypeSymbol optionsBuilderType,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return semanticModel.GetTypeInfo(outermost, cancellationToken).Type
               is INamedTypeSymbol { TypeArguments.Length: 1 } builderType
               && SymbolEqualityComparer.Default.Equals(builderType.OriginalDefinition, optionsBuilderType);
    }

    private static InvocationExpressionSyntax BuildCandidate(InvocationExpressionSyntax outermost)
    {
        var receiver = outermost.WithTrailingTrivia(TrimTrailingWhitespace(outermost.GetTrailingTrivia()));

        var candidate = AppendCall(AppendCall(receiver, ValidateDataAnnotationsMethodName), ValidateOnStartMethodName);

        return candidate.WithAdditionalAnnotations(Formatter.Annotation);
    }

    private static InvocationExpressionSyntax AppendCall(ExpressionSyntax receiver, string methodName)
    {
        return SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                receiver,
                SyntaxFactory.IdentifierName(methodName)),
            SyntaxFactory.ArgumentList());
    }

    private static SyntaxTriviaList TrimTrailingWhitespace(SyntaxTriviaList trivia)
    {
        var trimmed = trivia
            .Reverse()
            .SkipWhile(static candidate => candidate.IsKind(SyntaxKind.WhitespaceTrivia))
            .Reverse();

        return SyntaxFactory.TriviaList(trimmed);
    }

    private static bool BindsToValidateOnStart(
        SemanticModel semanticModel,
        int position,
        ExpressionSyntax candidate,
        INamedTypeSymbol hostingExtensions)
    {
        return semanticModel.GetSpeculativeSymbolInfo(position, candidate, SpeculativeBindingOption.BindAsExpression)
               .Symbol is IMethodSymbol method
               && string.Equals(method.Name, ValidateOnStartMethodName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, hostingExtensions);
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        InvocationExpressionSyntax outermost,
        InvocationExpressionSyntax candidate,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        return root is null
            ? document
            : document.WithSyntaxRoot(root.ReplaceNode(outermost, candidate));
    }
}
