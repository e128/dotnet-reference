using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128270: wraps the statements after a pool <c lang="csharp">Rent</c> in a try
///     block and returns the buffer in finally. The zeroing call is emitted only when the consumer
///     compilation carries <c lang="csharp">CryptographicOperations</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PooledBufferReturnCodeFixProvider))]
[Shared]
public sealed class PooledBufferReturnCodeFixProvider : E128CodeFixProviderBase
{
    private const string RentName = "Rent";

    private const string ZeroMemoryTypeMetadataName = "System.Security.Cryptography.CryptographicOperations";

    private const string MemoryMarshalTypeMetadataName = "System.Runtime.InteropServices.MemoryMarshal";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [PooledBufferLeakAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax rent
            || rent.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, RentName, StringComparison.Ordinal)
            || !IsSimpleReceiver(access.Expression)
            || rent.FirstAncestorOrSelf<StatementSyntax>() is not { } acquisition
            || !TryFinallyWrapHelper.TryGetWrapRegion(acquisition, out var block, out var index)
            || GetBufferName(rent) is not { } bufferName)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return;
        }

        if (!TryResolveZeroStatement(semanticModel, rent, bufferName, context.CancellationToken, out var zeroStatement))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Return the rented buffer",
            nameof(PooledBufferReturnCodeFixProvider),
            ct => FixAsync(context.Document, block, index, access.Expression.ToString(), bufferName, zeroStatement, ct));
    }

    private static bool TryResolveZeroStatement(
        SemanticModel semanticModel,
        InvocationExpressionSyntax rent,
        string bufferName,
        CancellationToken cancellationToken,
        out string? zeroStatement)
    {
        zeroStatement = null;

        return semanticModel.Compilation.GetTypeByMetadataName(ZeroMemoryTypeMetadataName) is null
               || TryBuildZeroStatement(semanticModel, rent, bufferName, cancellationToken, out zeroStatement);
    }

    private static bool TryBuildZeroStatement(
        SemanticModel semanticModel,
        InvocationExpressionSyntax rent,
        string bufferName,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out string? zeroStatement)
    {
        zeroStatement = null;

        if (semanticModel.GetTypeInfo(rent, cancellationToken).Type is not IArrayTypeSymbol { Rank: 1 } array)
        {
            return false;
        }

        if (array.ElementType.SpecialType is SpecialType.System_Byte)
        {
            zeroStatement = $"CryptographicOperations.ZeroMemory({bufferName});";
            return true;
        }

        if (!array.ElementType.IsUnmanagedType
            || semanticModel.Compilation.GetTypeByMetadataName(MemoryMarshalTypeMetadataName) is null)
        {
            return false;
        }

        zeroStatement = $"CryptographicOperations.ZeroMemory({MemoryMarshalTypeMetadataName}.AsBytes(System.MemoryExtensions.AsSpan({bufferName})));";
        return true;
    }

    private static bool IsSimpleReceiver(ExpressionSyntax receiver)
    {
        return receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax or ThisExpressionSyntax or BaseExpressionSyntax;
    }

    private static string? GetBufferName(InvocationExpressionSyntax rent)
    {
        return rent.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => declarator.Identifier.ValueText,
            AssignmentExpressionSyntax assignment when assignment.Right == rent => assignment.Left.ToString(),
            _ => null
        };
    }

    private static async Task<Document> FixAsync(
        Document document,
        BlockSyntax block,
        int index,
        string poolText,
        string bufferName,
        string? zeroStatement,
        CancellationToken cancellationToken)
    {
        var finallyStatements = new List<StatementSyntax>();

        if (zeroStatement is not null)
        {
            finallyStatements.Add(SyntaxFactory.ParseStatement(zeroStatement));
        }

        finallyStatements.Add(SyntaxFactory.ParseStatement($"{poolText}.Return({bufferName});"));

        var newDocument = await TryFinallyWrapHelper
            .WrapAfterAsync(document, block, index, finallyStatements, cancellationToken)
            .ConfigureAwait(false);

        if (zeroStatement is null)
        {
            return newDocument;
        }

        var root = await newDocument.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        return root is null
            ? newDocument
            : newDocument.WithSyntaxRoot(UsingDirectives.AddIfMissing(root, "System.Security.Cryptography"));
    }
}
