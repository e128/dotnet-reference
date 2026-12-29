using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     The token expression and the symbols the E128458 fixer checks before it drops the loop.
/// </summary>
internal sealed class RingBufferSnapshotCopyBindings
{
    internal RingBufferSnapshotCopyBindings(
        ExpressionSyntax? cancellationReceiver,
        ILocalSymbol? indexSymbol,
        ILocalSymbol? targetSymbol)
    {
        CancellationReceiver = cancellationReceiver;
        IndexSymbol = indexSymbol;
        TargetSymbol = targetSymbol;
    }

    internal ExpressionSyntax? CancellationReceiver { get; }

    internal ILocalSymbol? IndexSymbol { get; }

    internal ILocalSymbol? TargetSymbol { get; }
}
