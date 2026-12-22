# Analyzer Performance
*Updated: 2026-12-22T17:06:03Z*

Every analyzer in `src/E128.Analyzers` runs on each compilation and each edit. A
slow analyzer multiplies its cost by the number of nodes it registers for.
These rules keep the cost near linear in the size of the file.

## Token Prefilter at Compilation Start

Action registration costs memory even when no matching node exists. Before a
compilation-start callback resolves types and registers actions, scan the
compilation identifier tokens with `SyntaxTokenScan.ContainsAny`,
`SyntaxTokenScan.ContainsPrefix`, or `SyntaxTokenScan.ContainsSuffix`.

Use this gate only when every report requires a literal identifier token in the
source. A method name such as `CreateUnbounded` or a type name such as
`SslStream` qualifies. A type reachable only through `var` or an inferred
expression does not qualify.

```csharp
context.RegisterCompilationStartAction(static start =>
{
    if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["CreateUnbounded"], start.CancellationToken))
    {
        return;
    }

    start.RegisterSyntaxNodeAction(Analyze, SyntaxKind.InvocationExpression);
});
```

The scan walks every syntax tree once per gated analyzer. Keep the token list
small and exact, and prefer one shared gate over one token check per node.

## Cache Compilation-Local Lookups

`MetadataTypes.Find` caches `GetTypesByMetadataName` results per compilation.
`XunitTestHelper.IsTestCompilation` caches its answer per compilation. Both use
`ConditionalWeakTable<Compilation, ...>`, so an entry vanishes with the
compilation.

## Bind Late

`SemanticModel.GetSymbolInfo` is the expensive call. Roslyn caches the result per
node, but the first bind still costs a lookup plus allocation. Gate on syntax
shape first, then bind.

```csharp
var methodName = invocation.Expression switch
{
    MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
    IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
    _ => null
};

if (methodName is not ("Create" or "CreateRange"))
{
    return;
}

// Shape checks passed. Bind once, then verify the containing type.
if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
        is not IMethodSymbol method
    || !SymbolEqualityComparer.Default.Equals(method.ContainingType, immutableArrayType))
{
    return;
}
```

A syntax gate must reject only calls that the symbol check also rejects. Add the
semantic check back after the gates so the diagnostic set does not change.

## Resolve Types Once Per Compilation

Call `GetTypeByMetadataName` in `RegisterCompilationStartAction`, then compare
with `SymbolEqualityComparer.Default`. Do not compare `ToDisplayString` output in
a per-node path.

```csharp
context.RegisterCompilationStartAction(start =>
{
    var taskType = start.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
    if (taskType is null)
    {
        return;
    }

    start.RegisterSyntaxNodeAction(node => Analyze(node, taskType), SyntaxKind.InvocationExpression);
});
```

## Walk Each Scope Once

A detector that scans the enclosing method, block, or lambda for each candidate
node turns linear work into quadratic work. Scan once, store the result, and
reuse it through a `ConcurrentDictionary` created at compilation start.

```csharp
var scans = new ConcurrentDictionary<MethodDeclarationSyntax, (bool HasAwait, string? SyncIoCall)>();
var (hasAwait, syncIoCall) = scans.GetOrAdd(method, m =>
    MethodContainsAwait(m)
        ? (true, null)
        : (false, FindSyncIoCall(m, model, cancellationToken)));
```

`ConcurrentDictionary` rejects a null value. Use a tuple with a `Found` flag, or
a non-null wrapper, when the cached result can be absent.

## Use Spans, Not Ancestry Walks

`Span.Contains(other.Span)` answers "is this node inside that subtree" in
constant time. `DescendantNodes().Contains(node)` costs the size of the subtree
and multiplies across candidates.

Check `IsChildOf`/ancestor loops the same way, with a span test at each step.

## Use Symbols Instead of Rescans

`ILocalSymbol.DeclaringSyntaxReferences` reaches the declaration without a walk
over the enclosing block. Guard the reference's `SyntaxTree` against the
current tree before calling `GetSyntax`.

## Build One Index Per Scope

When a detection needs source order, build a position list once per scope,
sorted by document order, and query it with `BinarySearch`.

```csharp
var positions = new Dictionary<string, List<int>>(StringComparer.Ordinal);
// Fill from one DescendantNodes walk, which is in document order.
var index = positions[name].BinarySearch(writePosition);
if (index < 0)
{
    index = ~index;
}
```

## Cache Derived Views on Fact Objects

A collector that already walks a test method can hold derived data. Store the
argument subtrees and the returned literal set on the fact object, then let each
detector read the stored value. A lazy property keeps a method that never needs
the view free of the cost.

## Measure an Analyzer

The compiler reports per-analyzer time when the build asks for it.

```bash
dotnet msbuild src/E128.Analyzers/E128.Analyzers.csproj -t:Rebuild -p:ReportAnalyzer=true -v:d
```

The report lands in the verbose build output. It writes no separate file. It
holds a `Total analyzer execution time` line and a table of `Time (s) | % |
Analyzer` rows, indented per diagnostic analyzer.

Analyzers run concurrently, so the summed analyzer time can exceed the elapsed
build time. Use the numbers to find an outlier against the other analyzers.
Never treat one absolute number as a budget.

Two conditions produce a clean-looking report with no content:

- An up-to-date incremental build runs no compiler, so no report appears.
- `-v:d` is required. A quieter build prints nothing.

A structured log gives the same data in the Structured Log Viewer under
Analyzer Summary: add `-bl:artifacts/analyzer.binlog`.

To isolate one suspect, set `RunAnalyzersDuringBuild=false` and run the rule
alone through a unit test or a single project.

## Exemptions

- A syntax walk that exists only to answer one question at one node needs no
  cache. Add the cache when a loop calls it.
- An analyzer disabled by default still pays the parse cost. Keep its gates
  early even when the rule is off.

## Related

- [Analyzer Strategy](../analyzers.md)
- [New Analyzer Checklist](new-analyzer-checklist.md)
- [.NET Performance](../performance.md)
