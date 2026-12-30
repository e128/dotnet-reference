using System;
using System.Collections.Generic;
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

    private const string ArrayPoolMetadataName = "System.Buffers.ArrayPool`1";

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
            || !FixSyntax.IsSimpleReceiver(access.Expression)
            || rent.FirstAncestorOrSelf<StatementSyntax>() is not { } acquisition
            || !TryFinallyWrapHelper.TryGetWrapRegion(acquisition, out var block, out var index)
            || GetBufferName(rent) is not { } bufferName)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (!TryPrepareCleanup(semanticModel, rent, access.Expression, block, bufferName, context.CancellationToken, out var zeroStatement))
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

    private static bool TryPrepareCleanup(
        SemanticModel? semanticModel,
        InvocationExpressionSyntax rent,
        ExpressionSyntax pool,
        BlockSyntax block,
        string bufferName,
        CancellationToken cancellationToken,
        out string? zeroStatement)
    {
        zeroStatement = null;

        return semanticModel is not null
               && IsStablePool(semanticModel, pool, block, cancellationToken)
               && KeepsLocalOwnership(semanticModel, rent, block, cancellationToken)
               && (semanticModel.Compilation.GetTypeByMetadataName(ZeroMemoryTypeMetadataName) is null
                   || TryBuildZeroStatement(semanticModel, rent, bufferName, cancellationToken, out zeroStatement));
    }

    private static bool IsStablePool(
        SemanticModel model,
        ExpressionSyntax pool,
        BlockSyntax block,
        CancellationToken cancellationToken)
    {
        var symbol = model.GetSymbolInfo(pool, cancellationToken).Symbol;
        if (symbol is IPropertySymbol { IsStatic: true } property
            && string.Equals(property.Name, "Shared", StringComparison.Ordinal))
        {
            return SymbolEqualityComparer.Default.Equals(
                property.ContainingType.OriginalDefinition,
                model.Compilation.GetTypeByMetadataName(ArrayPoolMetadataName));
        }

        if (symbol is not (ILocalSymbol { RefKind: RefKind.None } or IParameterSymbol { RefKind: RefKind.None }))
        {
            return false;
        }

        var flow = model.AnalyzeDataFlow(block);
        return flow is { Succeeded: true }
               && !flow.WrittenInside.Contains(symbol, SymbolEqualityComparer.Default)
               && !flow.Captured.Contains(symbol, SymbolEqualityComparer.Default);
    }

    internal static bool TryBuildZeroStatement(
        SemanticModel semanticModel,
        ExpressionSyntax buffer,
        string bufferName,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out string? zeroStatement)
    {
        zeroStatement = null;

        if (semanticModel.GetTypeInfo(buffer, cancellationToken).Type is not IArrayTypeSymbol { Rank: 1 } array)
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

    private static bool KeepsLocalOwnership(
        SemanticModel semanticModel,
        InvocationExpressionSyntax rent,
        BlockSyntax block,
        CancellationToken cancellationToken)
    {
        var target = rent.Parent switch
        {
            EqualsValueClauseSyntax
            {
                Parent: VariableDeclaratorSyntax
                {
                    Parent: VariableDeclarationSyntax { Variables.Count: 1, Parent: LocalDeclarationStatementSyntax }
                } declarator
            } => semanticModel.GetDeclaredSymbol(declarator, cancellationToken),
            AssignmentExpressionSyntax { Parent: ExpressionStatementSyntax } assignment
                when assignment.Right == rent && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) =>
                semanticModel.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
            _ => null
        };

        var scope = block.FirstAncestorOrSelf<SyntaxNode>(static node =>
            node is MemberDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);
        if (target is not ILocalSymbol { RefKind: RefKind.None } buffer || scope is null)
        {
            return false;
        }

        return UsesStayInsideCleanup(scope, buffer, rent, block, semanticModel, cancellationToken);
    }

    private static bool UsesStayInsideCleanup(
        SyntaxNode scope,
        ILocalSymbol buffer,
        InvocationExpressionSyntax rent,
        BlockSyntax block,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var assignment = rent.Parent as AssignmentExpressionSyntax;
        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (identifier == assignment?.Left
                || !string.Equals(identifier.Identifier.ValueText, buffer.Name, StringComparison.Ordinal)
                || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier, cancellationToken).Symbol, buffer))
            {
                continue;
            }

            if (!block.Span.Contains(identifier.Span)
                || identifier.SpanStart < rent.Span.End
                || SyntaxBoundary.IsInsideNestedFunction(identifier, scope)
                || !IsLocalUse(identifier))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLocalUse(IdentifierNameSyntax identifier)
    {
        return identifier.Parent switch
        {
            ElementAccessExpressionSyntax access when access.Expression == identifier =>
                access.Parent is AssignmentExpressionSyntax assignment && assignment.Left == access,
            MemberAccessExpressionSyntax access => access.Expression == identifier
                && string.Equals(access.Name.Identifier.ValueText, "Length", StringComparison.Ordinal),
            _ => false
        };
    }

    private static string? GetBufferName(InvocationExpressionSyntax rent)
    {
        return rent.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => declarator.Identifier.Text,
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
