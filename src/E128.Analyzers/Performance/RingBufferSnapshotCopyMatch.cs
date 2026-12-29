using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     The syntax and names the E128458 fixer needs to replace a ring-buffer snapshot loop.
/// </summary>
internal sealed class RingBufferSnapshotCopyMatch
{
    internal RingBufferSnapshotCopyMatch(
        ForStatementSyntax loop,
        string source,
        string target,
        string size,
        string bound,
        string index,
        RingBufferSnapshotCopyBindings bindings)
    {
        Loop = loop;
        Source = source;
        Target = target;
        Size = size;
        Bound = bound;
        Index = index;
        Bindings = bindings;
    }

    internal ForStatementSyntax Loop { get; }

    internal string Source { get; }

    internal string Target { get; }

    internal string Size { get; }

    internal string Bound { get; }

    internal string Index { get; }

    internal RingBufferSnapshotCopyBindings Bindings { get; }
}
