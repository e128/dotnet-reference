using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128458: Reports a loop that copies a ring-buffer snapshot one element at a time from a
///     <c lang="csharp">List&lt;T&gt;</c> into a new array, walking backwards with a wrap to
///     <c lang="csharp">size - 1</c> and a cancellation check on every element. The snapshot is
///     one or two contiguous list segments plus an array reversal.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class RingBufferSnapshotCopyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128458";

    private const string ListMetadataName = "System.Collections.Generic.List`1";
    private const string CancellationTokenMetadataName = "System.Threading.CancellationToken";
    private const string MathMetadataName = "System.Math";
    private const string ArrayMetadataName = "System.Array";
    private const int StatementCount = 4;
    private const int CancellationStatementIndex = 0;
    private const int WrapStatementIndex = 1;
    private const int CopyStatementIndex = 2;
    private const int DecrementStatementIndex = 3;
    private const int ClampArgumentCount = 3;
    private const int MinArgumentIndex = 1;
    private const int SizeArgumentIndex = 2;
    private const int SingleArrayRank = 1;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Ring-buffer snapshot copies one element at a time",
        "This loop copies the ring buffer one element at a time. Use List<T>.CopyTo in one or two segments and Array.Reverse.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "The descending index loop wraps at zero and checks cancellation on every element. "
        + "The newest elements are one or two contiguous segments of the list, so List<T>.CopyTo and Array.Reverse copy them in bulk.");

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
            if (!TryResolveTypes(start.Compilation, out var types) || types is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeFor(nodeContext, types),
                SyntaxKind.ForStatement);
        });
    }

    private static void AnalyzeFor(SyntaxNodeAnalysisContext context, Types types)
    {
        var forStatement = (ForStatementSyntax)context.Node;
        if (TryMatch(forStatement, context.SemanticModel, types, context.CancellationToken) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, forStatement.GetLocation()));
    }

    internal static RingBufferSnapshotCopyMatch? TryMatch(
        ForStatementSyntax forStatement,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (!TryResolveTypes(model.Compilation, out var types) || types is null)
        {
            return null;
        }

        return TryMatch(forStatement, model, types, cancellationToken);
    }

    private static RingBufferSnapshotCopyMatch? TryMatch(
        ForStatementSyntax forStatement,
        SemanticModel model,
        Types types,
        CancellationToken cancellationToken)
    {
        return new Matcher(forStatement, model, types, cancellationToken).Match();
    }

    private static bool TryResolveTypes(Compilation compilation, out Types? types)
    {
        types = null;
        var listTypes = MetadataTypes.Find(compilation, ListMetadataName);
        var cancellationTokens = MetadataTypes.Find(compilation, CancellationTokenMetadataName);
        var mathTypes = MetadataTypes.Find(compilation, MathMetadataName);
        if (listTypes.IsEmpty
            || cancellationTokens.IsEmpty
            || mathTypes.IsEmpty
            || !MetadataTypes.HasMethod(compilation, ListMetadataName, "CopyTo")
            || !MetadataTypes.HasMethod(compilation, ArrayMetadataName, "Reverse"))
        {
            return false;
        }

        types = new Types(listTypes, cancellationTokens, mathTypes);
        return true;
    }

    private sealed class Types
    {
        internal Types(
            ImmutableArray<INamedTypeSymbol> listTypes,
            ImmutableArray<INamedTypeSymbol> cancellationTokens,
            ImmutableArray<INamedTypeSymbol> mathTypes)
        {
            ListTypes = listTypes;
            CancellationTokens = cancellationTokens;
            MathTypes = mathTypes;
        }

        internal ImmutableArray<INamedTypeSymbol> ListTypes { get; }

        internal ImmutableArray<INamedTypeSymbol> CancellationTokens { get; }

        internal ImmutableArray<INamedTypeSymbol> MathTypes { get; }
    }

}
