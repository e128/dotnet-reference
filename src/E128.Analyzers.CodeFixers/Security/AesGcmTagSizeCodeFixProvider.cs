using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128149: raises a short AES-GCM tag to the 16-byte policy minimum. The
///     constructor form replaces the <c lang="csharp">tagSizeInBytes</c> argument and the Encrypt or
///     Decrypt form resizes a literal-sized tag buffer. A size that is not a literal registers
///     no action, because its definition site owns the value.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AesGcmTagSizeCodeFixProvider))]
[Shared]
public sealed class AesGcmTagSizeCodeFixProvider : E128CodeFixProviderBase
{
    private const int RequiredTagBytes = 16;

    private const string TagSizeParameterName = "tagSizeInBytes";

    private const string TagParameterName = "tag";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FipsAesGcmTagSizeAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return;
        }

        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node is ObjectCreationExpressionSyntax creation
            && semanticModel.GetOperation(creation, context.CancellationToken) is IObjectCreationOperation creationOperation
            && ShortConstructorTag(creationOperation, semanticModel, context.CancellationToken) is { } tagArgument)
        {
            CodeFixRegistration.Register(
                context,
                diagnostic,
                "Use a 16-byte tag size",
                nameof(AesGcmTagSizeCodeFixProvider),
                ct => ReplaceArgumentAsync(context.Document, tagArgument, ct));

            return;
        }

        if (node is InvocationExpressionSyntax invocation
            && semanticModel.GetOperation(invocation, context.CancellationToken) is IInvocationOperation invocationOperation
            && ShortTagBuffer(invocationOperation, semanticModel, context.CancellationToken) is { } bufferSize)
        {
            CodeFixRegistration.Register(
                context,
                diagnostic,
                "Use a 16-byte tag buffer",
                nameof(AesGcmTagSizeCodeFixProvider),
                ct => ReplaceBufferSizeAsync(context.Document, bufferSize, ct));
        }
    }

    /// <summary>
    ///     Returns the tag size argument when it is a numeric literal below the required byte count.
    /// </summary>
    private static ArgumentSyntax? ShortConstructorTag(
        IObjectCreationOperation creationOperation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (FipsSymbolHelpers.ArgumentNamed(creationOperation.Arguments, TagSizeParameterName)?.Syntax
                is not ArgumentSyntax argument
            || !argument.Expression.IsKind(SyntaxKind.NumericLiteralExpression)
            || semanticModel.GetConstantValue(argument.Expression, cancellationToken)
                is not { HasValue: true, Value: int tagBytes }
            || tagBytes >= RequiredTagBytes)
        {
            return null;
        }

        return argument;
    }

    /// <summary>
    ///     Returns the single size expression when the tag buffer argument is an array creation or a
    ///     stackalloc over <c lang="csharp">byte</c> with one numeric literal size below the required byte count.
    /// </summary>
    private static ExpressionSyntax? ShortTagBuffer(
        IInvocationOperation invocationOperation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (FipsSymbolHelpers.ArgumentNamed(invocationOperation.Arguments, TagParameterName)?.Syntax
                is not ArgumentSyntax argument)
        {
            return null;
        }

        var arrayType = argument.Expression switch
        {
            ArrayCreationExpressionSyntax array => array.Type,
            StackAllocArrayCreationExpressionSyntax stackAlloc => stackAlloc.Type,
            _ => null
        };

        if (arrayType is not ArrayTypeSyntax typedArrayType
            || !IsShortLiteralBuffer(typedArrayType, semanticModel, cancellationToken))
        {
            return null;
        }

        return typedArrayType.RankSpecifiers[0].Sizes[0];
    }

    private static bool IsShortLiteralBuffer(
        TypeSyntax? arrayType,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return arrayType is ArrayTypeSyntax typedArrayType
            && IsByteArray(typedArrayType)
            && typedArrayType.RankSpecifiers.Count is 1
            && typedArrayType.RankSpecifiers[0].Sizes.Count is 1
            && typedArrayType.RankSpecifiers[0].Sizes[0] is { } size
            && size.IsKind(SyntaxKind.NumericLiteralExpression)
            && semanticModel.GetConstantValue(size, cancellationToken) is { HasValue: true, Value: int sizeBytes }
            && sizeBytes < RequiredTagBytes;
    }

    private static bool IsByteArray(ArrayTypeSyntax arrayType)
    {
        return arrayType.ElementType is PredefinedTypeSyntax predefined
               && predefined.Keyword.IsKind(SyntaxKind.ByteKeyword);
    }

    private static async Task<Document> ReplaceArgumentAsync(
        Document document,
        ArgumentSyntax argument,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = argument.WithExpression(
            SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(RequiredTagBytes))
                .WithTriviaFrom(argument.Expression));

        var newRoot = root.ReplaceNode(argument, replacement.WithAdditionalAnnotations(Formatter.Annotation));

        return newRoot is null ? document : document.WithSyntaxRoot(newRoot);
    }

    private static async Task<Document> ReplaceBufferSizeAsync(
        Document document,
        ExpressionSyntax size,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(RequiredTagBytes))
            .WithTriviaFrom(size)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.ReplaceNode(size, replacement);

        return newRoot is null ? document : document.WithSyntaxRoot(newRoot);
    }
}
