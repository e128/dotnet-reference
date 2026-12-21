using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

internal sealed class CacheFilePathState
{
    internal CacheFilePathState(
        SemanticModel model,
        INamedTypeSymbol enclosingType,
        CancellationToken cancellationToken)
    {
        Model = model;
        EnclosingType = enclosingType;
        CancellationToken = cancellationToken;
    }

    internal SemanticModel Model { get; }

    internal INamedTypeSymbol EnclosingType { get; }

    internal CancellationToken CancellationToken { get; }

    internal List<ExpressionSyntax> Expressions { get; } = [];

    internal HashSet<ISymbol> VisitedSymbols { get; } = new(SymbolEqualityComparer.Default);

    internal HashSet<ISymbol> RootSymbols { get; } = new(SymbolEqualityComparer.Default);

    internal bool IsTempOrRandom { get; set; }

    internal bool IsLocalApplicationData { get; set; }

    internal string PathText { get; set; } = string.Empty;
}
