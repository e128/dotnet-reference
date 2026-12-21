using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

internal sealed class UnlinkedTimeoutSource
{
    internal UnlinkedTimeoutSource(ILocalSymbol local, BaseObjectCreationExpressionSyntax creation)
    {
        Local = local;
        Creation = creation;
    }

    internal ILocalSymbol Local { get; }

    internal BaseObjectCreationExpressionSyntax Creation { get; }
}
