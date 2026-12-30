# Rule Details: Hotpath Candidates 2026-12-21
*Updated: 2026-12-30T18:47:34Z*

Detection shapes for five rules added from the 2026-12-20 telemetry hotpath
candidates and the shared-span code fix candidate. The source reads live in
[telemetry-hotpath-perf-fixes-2026-12-20.md](../analyzer-candidates/telemetry-hotpath-perf-fixes-2026-12-20.md)
and
[telemetry-hotpath-hardening-fixes-2026-12-20.md](../analyzer-candidates/telemetry-hotpath-hardening-fixes-2026-12-20.md).
The earlier three rules from the same batch live in
[rule-details-hotpath-candidates-2026-12-20.md](rule-details-hotpath-candidates-2026-12-20.md).

## Reliability

- **E128423, `FindNode` omits the innermost tie break for an invocation.**
  Reports a `SyntaxNode.FindNode` call without a constant `true`
  `getInnermostNodeForTie` argument when the result feeds an
  `InvocationExpressionSyntax` pattern, `as` expression, or cast. The rule
  matches negated and parenthesized type patterns by symbol. It also follows
  a local declaration that feeds one of those forms. The rule reports a
  `RegisterNodeFix<InvocationExpressionSyntax>` call without the tie-break
  argument. The code fix appends `getInnermostNodeForTie: true` or replaces a
  `false` literal. It declines a non-constant flag expression.
- **E128424, Timeout `CancellationTokenSource` is not linked to the caller
  token.** Reports a local `CancellationTokenSource` created with an argument or
  stopped with `CancelAfter`, inside a member with a `CancellationToken`
  parameter. The source token must reach an awaited call through a direct
  `.Token` access, a local token alias, or a linked source over the source
  token. The rule stays silent when a `CreateLinkedTokenSource` call includes
  both the source token and a caller token. No code fix.
- **E128426, Async fast path ignores a canceled token.** Reports an `async`
  method with a `CancellationToken` parameter and a `Task<T>` or `ValueTask<T>`
  return type for an acquired resource. A first return expression must precede
  every token reference in the method. The result type is `WaitHandle` or a
  type name ending in `Lease`, `Handle`, `Permit`, `Slot`, or `Reservation`.
  The method must reference the token after the first return. The code fix
  inserts `ThrowIfCancellationRequested` as the first statement. It declines
  when a return expression is not a new object, an `await`, or inside a lock.
- **E128427, Faulted single-flight entry stays in the map.** Reports a
  `TrySetException` call in a rethrowing `catch` block when its source comes
  from a `ConcurrentDictionary` field whose value type is a task, a source, or
  a type with a task or source member. The rule reads the map and key from the
  `GetOrAdd` call, indexer access, or local assignment. It stays silent when the
  catch removes or replaces the entry, does not rethrow, or carries a comment or
  method name that declares failure memoization. The code fix inserts
  `_ = map.TryRemove(key, out _);` before the statement that completes the
  entry. It declines an invocation key, a key local declared inside the `try`
  block, and a call outside a statement list.

## Performance

- **E128425, Benchmark body constructs a target with side-effecting setup.**
  Reports a `new T(...)` expression in a method with a resolved
  `BenchmarkDotNet.Attributes.BenchmarkAttribute`. The type must be declared in
  source. The constructor or a same-type helper it calls within three levels
  must call `Process.Start` or a file I/O member on a `File`, `Directory`,
  `FileInfo`, `DirectoryInfo`, `FileStream`, `StreamReader`, or `StreamWriter`.
  No code fix. The rule does not register when the benchmark attribute type is
  absent.

## Tests

- E128423: `FindNodeTieBreakAnalyzerTests` and `FindNodeTieBreakCodeFixTests`.
- E128424: `UnlinkedTimeoutTokenAnalyzerTests`.
- E128425: `BenchmarkConstructorSetupAnalyzerTests`.
- E128426: `AsyncFastPathTokenAnalyzerTests` and
  `AsyncFastPathTokenCodeFixTests`.
- E128427: `FaultedSingleFlightEntryAnalyzerTests` and
  `FaultedSingleFlightEntryCodeFixTests`.

## Related

- [index.md](../analyzer-candidates/index.md): open candidate rows
- [catalog.md](../analyzer-candidates/catalog.md): shipped rules
- [Analyzer Authoring](authoring.md): rule registration and code fix rules
- [Code Fix Failure Modes](code-fix-failure-modes.md): decline and safety rules
