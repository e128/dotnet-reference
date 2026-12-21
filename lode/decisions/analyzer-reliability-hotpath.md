# Analyzer Decisions: Reliability Hotpath
*Updated: 2026-12-21T13:08:15Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## CacheFileWrittenInPlaceAnalyzer
- Requires a serialization call in the member and a read-back of the path in the enclosing type. A write-only export and a temp path are not shared cache state.
- Follows only syntax from the current semantic model tree. RS1030 bans `Compilation.GetSemanticModel`, so a partial declaration in another tree is skipped.
- The code fix writes a random temp file and commits with `File.Move(..., overwrite: true)`, not an app-specific helper. It declines when that overload is absent.
- Guards `File.Delete` in `finally` with a `catch (IOException)`. E128057 requires protected cleanup in a `finally` block.
- The fix declines a catch, a read call in the member, a stream used after serialize, and a path with a call. Each shape needs dataflow that the local rewrite cannot prove.

## UnfilteredCancellationLoopExitAnalyzer
- The loop branch keeps the exit check. The out-of-loop branch runs only when the enclosing member chain has a `CancellationToken` parameter.
- A preceding cancellation catch with a non-negated caller token filter explains the later catch as timeout-only. A negated filter does not clear the report.
- Treats any throw statement or caller `ThrowIfCancellationRequested` call in the catch body as propagation. Lambdas and local functions in the body are ignored.

## FindNodeTieBreakAnalyzer
- Reports only when the result feeds an invocation pattern, cast, `as` expression, or a local that does. A `FindNode` call that expects a statement or an attribute stays silent.
- Matches `RegisterNodeFix<InvocationExpressionSyntax>` because that helper forwards to `FindNode` without a tie break by default.
- A non-constant `getInnermostNodeForTie` value still reports. The code fix declines it because replacing it with `true` changes a runtime decision.

## UnlinkedTimeoutTokenAnalyzer
- A source is a timeout source when its constructor takes an argument or the same local calls `CancelAfter`. A plain source with no timeout stays silent.
- Checks the awaited token through a direct `.Token` access, one local token alias, and a linked source over the timeout token. A linked source that includes the caller token suppresses the report.
- Reports only in a member with a `CancellationToken` parameter. A helper method that takes no token can still be an inner timeout wrapper, so the rule does not report it.

## AsyncFastPathTokenAnalyzer
- Limits the rule to async methods returning an acquired resource type. The result type is `WaitHandle` or a name ending in `Lease`, `Handle`, `Permit`, `Slot`, or `Reservation`.
- Requires a token reference after the first return. A method that never observes the token stays silent.
- The code fix accepts returns that create a new object, await, or sit inside a lock. A cached return keeps its contract and gets no fix.

## FaultedSingleFlightEntryAnalyzer
- Requires a rethrowing catch. A catch that swallows the exception owns a different failure contract.
- Requires a `ConcurrentDictionary` field whose value type holds a task or a task source. A plain dictionary or a fresh source stays silent.
- A catch that already calls `TryRemove` or assigns a replacement entry stays silent. A comment or method name with `memo` marks intentional fault memoization.
- The code fix accepts a repeatable key in catch scope. An invocation key and a key local declared inside the `try` block stay unresolved.

Related: [Decision Records](summary.md) explains how to use this page.
