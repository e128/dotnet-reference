# Session Fix Prevention Candidates
*Updated: 2026-12-01T02:28:38Z*

This read checks four Roslyn authoring mistakes from one fix session against the source.
It asks which mistake deserves an enforceable rule with a safe code fix.
The read was static. No build ran and no test ran. A defect marked "source evidence" is not reproduced.
Several fixes were in the working tree during the read, so this file names no site fix as shipped.
Candidate 2 later shipped as E128269. Its Outcome section records the probe and the final shape.

## Verdict

| # | Mistake | Score | Verdict |
| - | ------- | ----- | ------- |
| 1 | An unparenthesized await replaces a member access receiver | 3/5 | Hold: the helper and its tests own it |
| 2 | A semantic model reads declaration syntax from another tree | 4/5 | Shipped as E128269, with a code fix |
| 3 | Fix All inserts a member whose name came from one snapshot | 2/5 | Reject as a rule, fix the provider |
| 4 | `Convert.ToDecimal` runs on an arbitrary constant | 2/5 | Reject, regression test only |

Each score is frequency (0-2), coverage gap (0-1), expressibility (0-1), and value (0-1).
The dimension definitions live in the `analyzer-review-miner` agent definition.

## Candidate 2: Declaration Syntax Read Through A Foreign Semantic Model

**Score**: 4/5. Frequency 1, coverage gap 1, expressibility 1, value 1.

A symbol that is not a local can declare itself in another file. Its `DeclaringSyntaxReferences`
entry then holds a node from a different syntax tree. `SemanticModel` methods accept only a node
from the tree of the model. Roslyn throws `ArgumentException` for any other node. An analyzer that
throws reports AD0001 in the consumer build, and the analyzer stops for that compilation.

### Source Evidence

These sites read declaration syntax and pass it toward a model with no tree comparison.

| Site | Symbol kind | Shape |
| ---- | ----------- | ----- |
| `HttpClientCertificateBypassAnalyzer.GetSource` | `ISymbol` from a name | foreach, returns the node, the caller calls `GetConstantValue` and `GetSymbolInfo` |
| `ParallelForEachAsyncCapAnalyzer.ResolveOptionsExpression` | `ISymbol` from a name | single reference index, then a recursive `GetSymbolInfo` |
| `AlternateLookupAnalyzer.GetDeclarator` | `IFieldSymbol` | `FirstOrDefault()` then `GetSyntax`, then `GetSymbolInfo` in `IsOrdinalComparer` |
| `HandlerNoDecompressionAnalyzer.TypeAssignsFieldOrDecompression` | `INamedTypeSymbol` of a partial type | foreach over every part, then `context.SemanticModel.GetSymbolInfo` on each part |

The repository already carries the guard at these sites, which shows the convention:
`ComplexityCeilingAnalyzer.IsDeclaredInBody`, `PoolRentCapacityGuardAnalyzer.IsLocalAssignedFromMathMin`,
`ArrayPoolSqliteParameterSizeAnalyzer`, `TimingSafeComparisonAnalyzer`, and
`PathContainmentPrefixAnalyzer`. `RecursiveDeleteRootAnalyzer` guards a different way: its
`IsSinglePartDeclaration` check runs in `ClassifyParameter`, before the `GetSyntax` loop in
`ClassifyCallSites`.

A local symbol never needs the guard, because a local lives in the tree of its use. The local
sites (`GetBufferNotVisibleAnalyzer`, `LogPathLeakAnalyzer`, `ReflectionTargets`,
`StaticReadonlyReflectionWriteAnalyzer`) stay out of scope.

### Overlap

| Owner | Result |
| ----- | ------ |
| C# compiler | Reports nothing. The failure is a run-time exception in the analyzer. |
| Microsoft.CodeAnalysis.Analyzers 5.9.0 | The class inventory holds `DoNotUseCompilationGetSemanticModelAnalyzer`, `FixerWithFixAllAnalyzer`, and `CSharpSemanticModelGetDeclaredSymbolAlwaysReturnsNullAnalyzer`. None checks tree membership. |
| E128 rules | No rule inspects `DeclaringSyntaxReferences` or `SyntaxTree`. |

The Microsoft rule `DoNotUseCompilationGetSemanticModelAnalyzer` discourages the escape hatch
`compilation.GetSemanticModel(tree)` inside an analyzer action. The tree comparison is the
compliant guard.

The first check read class names from `ilspycmd`, not the rule metadata. A second check on
2026-12-01 loaded 13 analyzer assemblies and read 1,489 descriptors. The assemblies were
Microsoft.CodeAnalysis.Analyzers 5.9.0, Roslynator (CSharp, CodeAnalysis, Formatting) 5.0.1,
Meziantou 3.0.342, SonarAnalyzer 10.37, SharpSource 1.33.4, AsyncFixer 2.1.0,
IDisposableAnalyzers 4.0.8, VSTHRD 18.12.1, and the .NET 11 SDK CA rules. A search of each
title, description, and message for `DeclaringSyntaxReference`, `SyntaxReference`, `SyntaxTree`,
and `SemanticModel` matched only RS1030, RS1039, RS1040, and one IDisposableAnalyzers cache
option. None of them checks tree membership. No installed rule owns the shape.

### Smallest Rule

Report the `GetSyntax` call when all four conditions hold:

1. The receiver is an element of `DeclaringSyntaxReferences`, by foreach variable, index, `First`, or `FirstOrDefault`.
2. The symbol the references come from has a static type other than `ILocalSymbol`, `IParameterSymbol`, and `IRangeVariableSymbol`.
3. The method has a `SemanticModel` parameter, or a context parameter that exposes `SemanticModel`.
4. The containing type has no member access named `SyntaxTree`.

Condition 4 is coarse. It exists because the guard can sit in a caller, as in
`RecursiveDeleteRootAnalyzer`. A type-level test keeps that site silent. The cost is a false
negative in a type that uses `SyntaxTree` for an unrelated reason.

The rule misses a flow that crosses a type boundary. It reads the producing method, which is where
all four recorded sites read the syntax.

### Positive And Negative Snippets

Reports at `GetSyntax`:

```csharp
private static bool IsTrue(ISymbol symbol, SemanticModel model, CancellationToken token)
{
    foreach (var reference in symbol.DeclaringSyntaxReferences)
    {
        if (reference.GetSyntax(token) is VariableDeclaratorSyntax { Initializer.Value: { } value }
            && model.GetConstantValue(value, token).Value is true)
        {
            return true;
        }
    }

    return false;
}
```

Stays silent:

```csharp
foreach (var reference in symbol.DeclaringSyntaxReferences)
{
    if (reference.SyntaxTree != model.SyntaxTree)
    {
        continue;
    }

    var node = reference.GetSyntax(token);
}
```

```csharp
foreach (var reference in local.DeclaringSyntaxReferences)
{
    var node = reference.GetSyntax(token);
}
```

```csharp
private static SyntaxNode? Body(IMethodSymbol method, CancellationToken token)
{
    return method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(token);
}
```

The last snippet has no `SemanticModel` in scope, so no model call can receive the node.

### Safe Code Fix

Offer a fix only for the foreach shape. Insert this statement as the first statement of the
loop body, with braces:

```csharp
if (reference.SyntaxTree != model.SyntaxTree)
{
    continue;
}
```

The `model` expression is the single `SemanticModel` parameter, or `context.SemanticModel`. When
two candidates exist, register no fix. The fix never changes a path that already ran, because a
cross-tree reference threw before. It turns the crash into a false negative at that reference, the
same behavior as the five guarded sites. Register no fix for the index, `First`, and
`FirstOrDefault` shapes, because the right early exit differs by method.

### Implementation Plan

Write the proof tests first, then run the analyzer over the analyzer sources. Any hit outside the four
recorded sites blocks the ID until the heuristic narrows. A false positive that cannot narrow ships no
rule and leaves a decision record. The next free ID after E128268 is E128269.

### Outcome

The rule ships as E128269, `CrossTreeSemanticModelAnalyzer`, in the reliability category as a
warning. Its code fix is `CrossTreeSemanticModelCodeFixProvider`. The package version moves to 3.10.0.
The shipped rule differs from the smallest rule in three ways:

- A model parameter counts only when the member reads it, and a context parameter counts only when
  the member reads its `SemanticModel` or passes the context on.
- A `foreach` loop reports once, at the first `GetSyntax` call on the loop variable.
- The rule runs only in a compilation that holds `ISymbol`, `SyntaxReference`, and `SemanticModel`.

The probe gate ran the rule over `src/E128.Analyzers`, `src/E128.Analyzers.CodeFixers`, and
`src/E128.Analyzers.Union` as one compilation. The first run reported six sites. Five matched the
recorded shapes: `HttpClientCertificateBypassAnalyzer.GetSource`, `ParallelForEachAsyncCapAnalyzer`,
`AlternateLookupAnalyzer.GetDeclarator`, and two in `HandlerNoDecompressionAnalyzer`. The sixth,
`OptionsBindInitAnalyzer.ReportInitProperties`, takes a context but reads declaration syntax only for a
report location. That report was a false positive, so the model-use requirement narrowed the rule.
After the narrowing and the guards that landed in the working tree, the rule reports nothing on `src/`.
Build-time self-analysis cannot serve as the probe, because `Directory.Build.targets` excludes the
analyzer projects from the analyzer reference. The probe loaded the built analyzer in a scratch compilation.

Deferred shapes: a lambda parameter over the declaring references, a local assigned from an index, and
an `Async` variant of `GetSyntax`.

## Candidate 1: Await Replaces A Receiver Without Parentheses

**Score**: 3/5. Frequency 1, coverage gap 1, expressibility 1, value 0.

Four fixes built `SyntaxFactory.AwaitExpression(...)` and substituted it for an existing node:
`SyncOverAsyncCodeFixProvider`, `AsyncSiblingCodeFixHelper.ApplyFixAsync`,
`SyncLocalFunctionCallCodeFixProvider`, and the replace callback in
`TaskFromResultSyncIoCodeFixProvider`. When the replaced node was the receiver of a member access,
the printed text read `await t.Result.Length` where the author meant `(await t).Length`.

The working tree adds `AsyncSiblingCodeFixHelper.ParenthesizeAwaitIfReceiver` and calls it at all
four sites. The helper wraps the await only when the parent is a member access, element access,
invocation, conditional access, or postfix operator that holds the node as its operand.

### Why It Holds

- No fix can parenthesize without the parent. The parent exists only in the run-time tree, so a
  compile-time rule cannot tell `x = await t;` from `(await t).Length`. A blanket wrap makes
  `(await t);` as a statement, which does not compile.
- The only safe fix routes the call through the repository helper. That helper is internal, so the
  fix cannot ship in the package.
- The helper and its tests own the shape. A regression shows as a failing fixer test.
- The C# compiler reports the broken output text only when a receiver member is missing, such as
  `Length` on a `Task`. A member that exists on both types changes meaning silently.

Re-score when a fifth await-building site appears that skips the helper. Then add a repository
test that fails on a `SyntaxFactory.AwaitExpression` call outside the helper. Do not add a package rule.

## Candidate 3: Fix All With A Snapshot Name

**Score**: 2/5. Frequency 0, coverage gap 1, expressibility 0, value 1.

`SearchValuesHoistingCodeFixProvider` picks the field name with `FixSyntax.HasMemberNamed` against the
type as it stood before any fix. `E128CodeFixProviderBase.GetFixAllProvider` returns
`WellKnownFixAllProviders.BatchFixer`. Two diagnostics in one type therefore compute the same name.
A batch merge can then insert two fields with one name. This is source evidence only.

The two sibling providers that insert a field, `MultiStringEqualsOrChainCodeFixProvider` and
`IndexOfAnyToSearchValuesCodeFixProvider`, already return null from `GetFixAllProvider`.

A rule cannot decide this. The shape is a relation between a fixer, a name probe, and a base
class, not a local code shape. The fix is a provider change: return null, or number names across the
fix-all run. Add a Fix All test with two diagnostics in one type before and after the change.

## Candidate 4: Arbitrary Constant Through Convert.ToDecimal

**Score**: 2/5. Frequency 0, coverage gap 1, expressibility 1, value 0.

`DivisionGuardOrderAnalyzer.IsNumericZero` called `Convert.ToDecimal` on an `IConvertible` constant.
`Convert.ToDecimal` throws `OverflowException` for a `double` NaN, an infinity, or a value outside the
decimal range. The working tree replaces the call with a per-type zero check.

One site holds the shape. A package rule for `Convert.ToDecimal(constant.Value)` would serve no
other code. A regression test with a NaN divisor and an out-of-range divisor owns it.

## Related

- [index.md](index.md): the open register
- [catalog.md](catalog.md): shipped rules and the next free ID
- [skipped-decisions.md](skipped-decisions.md): declined shapes
- [../analyzers/new-analyzer-checklist.md](../analyzers/new-analyzer-checklist.md): registration and symbol matching
- [../analyzers/code-fix-patterns.md](../analyzers/code-fix-patterns.md): fix structure and fix-all providers
