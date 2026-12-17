using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StackAllocBitConverterRoundTripAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128406";

    private const string BitConverterMetadataName = "System.BitConverter";

    private const string BinaryPrimitivesMetadataName = "System.Buffers.Binary.BinaryPrimitives";

    private const string SpanMetadataName = "System.Span`1";

    private const string ReadOnlySpanMetadataName = "System.ReadOnlySpan`1";

    private static readonly ImmutableHashSet<string> BitConverterReadMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ToDouble",
        "ToInt16",
        "ToInt32",
        "ToInt64",
        "ToSingle",
        "ToUInt16",
        "ToUInt32",
        "ToUInt64");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Stackalloc byte buffer written and read back",
        "Stack buffer '{0}' is written with BitConverter and read back; avoid the stack round trip with shifts or BinaryPrimitives",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A stackalloc scratch buffer written in pieces and read back as wider values blocks inlining and tiering. " +
        "The JIT can keep the value in a register when the code uses shifts or BinaryPrimitives directly.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var bitConverter = start.Compilation.GetTypeByMetadataName(BitConverterMetadataName);
            var binaryPrimitives = start.Compilation.GetTypeByMetadataName(BinaryPrimitivesMetadataName);
            var spanType = start.Compilation.GetTypeByMetadataName(SpanMetadataName);
            var readOnlySpanType = start.Compilation.GetTypeByMetadataName(ReadOnlySpanMetadataName);
            if (bitConverter is null && binaryPrimitives is null
                || spanType is null || readOnlySpanType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeDeclaration(
                    nodeContext,
                    bitConverter,
                    binaryPrimitives,
                    spanType,
                    readOnlySpanType),
                SyntaxKind.LocalDeclarationStatement);
        });
    }

    private static void AnalyzeDeclaration(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? bitConverter,
        INamedTypeSymbol? binaryPrimitives,
        INamedTypeSymbol spanType,
        INamedTypeSymbol readOnlySpanType)
    {
        var statement = (LocalDeclarationStatementSyntax)context.Node;
        if (statement.Declaration.Variables.Count is not 1
            || statement.Declaration.Variables[0] is not { Initializer.Value: StackAllocArrayCreationExpressionSyntax stackAlloc } declarator
            || context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken) is not ILocalSymbol local
            || !IsByteSpan(local.Type, spanType, readOnlySpanType))
        {
            return;
        }

        if (!HasWriteAndRead(
                statement,
                local,
                context.SemanticModel,
                bitConverter,
                binaryPrimitives,
                context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, stackAlloc.GetLocation(), local.Name));
    }

    private static bool IsByteSpan(ITypeSymbol type, INamedTypeSymbol spanType, INamedTypeSymbol readOnlySpanType)
    {
        return type is INamedTypeSymbol named
               && named.TypeArguments.Length is 1
               && named.TypeArguments[0].SpecialType is SpecialType.System_Byte
               && (SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, spanType)
                   || SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, readOnlySpanType));
    }

    private static bool HasWriteAndRead(
        LocalDeclarationStatementSyntax statement,
        ILocalSymbol local,
        SemanticModel model,
        INamedTypeSymbol? bitConverter,
        INamedTypeSymbol? binaryPrimitives,
        CancellationToken cancellationToken)
    {
        var scope = FindScope(statement, cancellationToken);
        var hasWrite = false;
        var hasRead = false;

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (!InvocationTargetsLocal(invocation, local, model, cancellationToken)
                || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
            {
                continue;
            }

            if (IsWrite(method, bitConverter, binaryPrimitives))
            {
                hasWrite = true;
            }
            else if (IsRead(method, bitConverter, binaryPrimitives))
            {
                hasRead = true;
            }
        }

        return hasWrite && hasRead;
    }

    private static SyntaxNode FindScope(LocalDeclarationStatementSyntax statement, CancellationToken cancellationToken)
    {
        return statement.FirstAncestorOrSelf<SyntaxNode>(static node =>
                   node is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)
               ?? statement.SyntaxTree.GetRoot(cancellationToken);
    }

    private static bool InvocationTargetsLocal(
        InvocationExpressionSyntax invocation,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return invocation.ArgumentList.Arguments.Count > 0
               && ReferencesLocal(invocation.ArgumentList.Arguments[0].Expression, local, model, cancellationToken);
    }

    private static bool IsWrite(
        IMethodSymbol method,
        INamedTypeSymbol? bitConverter,
        INamedTypeSymbol? binaryPrimitives)
    {
        if (bitConverter is not null
            && SymbolEqualityComparer.Default.Equals(method.ContainingType, bitConverter)
            && string.Equals(method.Name, "TryWriteBytes", StringComparison.Ordinal))
        {
            return true;
        }

        return binaryPrimitives is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, binaryPrimitives)
               && method.Name.StartsWith("Write", StringComparison.Ordinal);
    }

    private static bool IsRead(
        IMethodSymbol method,
        INamedTypeSymbol? bitConverter,
        INamedTypeSymbol? binaryPrimitives)
    {
        if (bitConverter is not null
            && SymbolEqualityComparer.Default.Equals(method.ContainingType, bitConverter)
            && BitConverterReadMethods.Contains(method.Name))
        {
            return true;
        }

        return binaryPrimitives is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, binaryPrimitives)
               && method.Name.StartsWith("Read", StringComparison.Ordinal);
    }

    private static bool ReferencesLocal(
        ExpressionSyntax expression,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    local))
            {
                return true;
            }
        }

        return false;
    }
}
