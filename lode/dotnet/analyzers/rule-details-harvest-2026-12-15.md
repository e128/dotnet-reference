# Rule Details: Harvest Batch E128366 to E128378
*Updated: 2026-12-21T03:26:58Z*

This batch ships thirteen rules from two reads: a repository quality review of
benchmark and code review fixes, and a consumer rule-set review. The port-review
source is a private consumer suite, so this file records the shape and the
owner, not a package name. The package version is 3.32.0.

## Reliability

- **E128366, Redirected process stream is never read.** Reports `Process.Start()`
  when the enclosing member sets `StartInfo.RedirectStandardOutput` or
  `RedirectStandardError` to `true` and never reads the stream. A read is
  `StandardOutput`, `StandardError`, `BeginOutputReadLine`, or
  `BeginErrorReadLine`. No fixer.
- **E128367, Cancelled process wait leaves the child running.** Reports
  `WaitForExitAsync(token)` when the member never calls `Kill` on the same
  receiver. The receiver is a local, field, or parameter. No fixer.
- **E128368, Unfiltered cancellation catch swallows caller cancellation.** Reports a
  `catch` for `OperationCanceledException` or a derived type with no `when`
  filter inside a loop when the body uses `break`, `continue`, or `return`.
  Outside a loop it also reports a catch in a member with a `CancellationToken`
  parameter when the body neither rethrows nor checks a caller token. A
  preceding filtered cancellation catch clears the report. A rethrow stays
  silent. No fixer.
- **E128369, Async lambda passed to a synchronous overload.** Reports an async
  lambda passed to a void or `Task` delegate when the callee type declares a
  matching `NameAsync` method with a Task-returning delegate. The fix rewrites
  an expression statement to `await NameAsync(...)` when
  `FixSyntax.CanAwaitAt` passes. It declines a larger expression and a sibling
  that returns no task.
- **E128376, Symbol identity compared by display string.** Reports
  `ToDisplayString()` on an `ITypeSymbol` receiver when the text feeds `==`,
  `!=`, `string.Equals`, `StartsWith`, `HashSet<string>.Contains`, or a
  `switch`. The rule follows one local hop. No fixer.
- **E128378, KeepNoTrivia removal drops directive lines.** Reports
  `RemoveNode` or `RemoveNodes` with `SyntaxRemoveOptions.KeepNoTrivia` on a
  statement or member declaration. The fix swaps in
  `KeepUnbalancedDirectives`.

## Performance

- **E128371, ToArray copy before a span overload.** Reports `ToArray()` on a
  byte array, `ReadOnlySpan<byte>`, or `ReadOnlyMemory<byte>` passed to
  `SHA256.HashData`, `SHA512.HashData`,
  `CryptographicOperations.FixedTimeEquals`, `Convert.ToBase64String`,
  `Convert.ToHexString`, or `Encoding.GetString` when a span overload exists.
  Severity Info. No fixer.
- **E128372, Certificate RawData allocates a copy.** Reports
  `X509Certificate2.RawData` when `RawDataMemory` exists. Severity Info. The
  fix writes `RawDataMemory.Span` and declines when the result would not
  compile.
- **E128373, gRPC metadata key is not lowercase.** Reports
  `Metadata.Entry(string, string)` with an uppercase ASCII literal key.
  Severity Info. The fix lowercases the literal.
- **E128377, Type resolution runs for every node.** Reports
  `GetTypeByMetadataName`, `GetTypesByMetadataName`, or a same-tree helper
  inside a per-node analysis context. A compilation-start context stays silent.
  No fixer.

## Style, Testing, and Unsafe

- **E128374, Variable is named underscore.** Reports a local, `foreach`,
  `using`, `for`, `catch`, or declaration-pattern variable named `_` that binds
  to a local symbol. A discard binds to no symbol. No fixer.
- **E128375, Test data source is named by a string.** Reports
  `[TestCaseSource("...")]` and `[ValueSource("...")]` for the NUnit attribute
  with a literal first argument. No fixer.
- **E128370, Pointer from a fixed statement escapes its scope.** Reports a
  `fixed` pointer that leaves the block through a return, a span construction
  in a return, or an assignment to a field or an outer local. No fixer.

## Widenings

- **E128156** reads `ClientWebSocketOptions.RemoteCertificateValidationCallback`
  and `WinHttpHandler.ServerCertificateValidationCallback` beside the existing
  three callback targets.
- **E128269** reports a `Diagnostic.Create` location built from
  `DeclaringSyntaxReferences`, because that call rejects a location from a tree
  outside the compilation. `ContainsSyntaxTree` counts as a guard.

## Batch Lessons

- A display string is not an identity. E128376 turns the existing convention
  into a gate.
- A metadata lookup inside a per-node action repeats for every node. E128377
  makes the compilation-start hoist explicit.
- A fix that replaces a node from an earlier root returns the original
  document. Capture a span and find the node again, or replace the token.
- A decline path that the analyzer cannot reach is not a test gap. Record it in
  the fixer decline allowlist with the reason.

## Related

- [rule-details.md](rule-details.md): the main per-rule detection index
- [../analyzer-candidates/catalog.md](../analyzer-candidates/catalog.md): the
  settled rule table
- [authoring.md](authoring.md): registration and test contracts
- [code-fix-failure-modes.md](code-fix-failure-modes.md): the fixer defect list
