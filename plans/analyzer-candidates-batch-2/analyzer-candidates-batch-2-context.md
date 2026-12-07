# Analyzer Candidates Batch 2 Context

*Created: 2026-12-06T22:43:00Z*

## Disposition

| #  | Row                                        | Disposition                   | Artifact              |
| -- | ------------------------------------------ | ----------------------------- | --------------------- |
| 1  | E128076 snapshot `QuerySelectorAll` loop   | Narrow to live collections    | E128076               |
| 2  | S6585 ISO-8601 literal                     | Documented skip               | `skipped-decisions.md` |
| 3  | Guard predicate returns true from catch    | New rule                      | E128292               |
| 4  | Run-time type activation                   | New rule                      | E128293               |
| 5  | E128218 enum scaffold                      | Code fix                      | E128218               |
| 6  | Unparenthesized await receiver             | Shared fix helper and test    | `FixSyntax`           |
| 7  | Redundant `ToList` over `QuerySelectorAll` | New rule or documented skip   | E128298               |
| 8  | `TextRemovalRule` threshold default        | consumer source fix           | consumer              |
| 9  | `SetAction` discards the exit code         | New rule                      | E128297               |
| 10 | DI type has a non-public constructor       | Architecture test             | `Architecture.Tests`  |
| 11 | CA1508 and E128221 union read              | Documented skip               | `skipped-decisions.md` |
| 12 | E128280 flags `Assert.ThrowsAsync`         | Narrow                        | E128280               |
| 13 | gRPC detailed errors                       | New rule                      | E128294               |
| 14 | gRPC credentials over plaintext            | New rule                      | E128295               |
| 15 | Literal or reused IV or nonce              | New rule                      | E128296               |
| 16 | PQC private-key import sinks               | Widen                         | E128165               |

## Evidence

- E128076 source:
  `src/E128.Analyzers/Reliability/QuerySelectorAllMaterializationAnalyzer.cs`.
  It checks only the method name and the AngleSharp namespace. AngleSharp
  1.11.0 returns a `StaticNodeList` for `QuerySelectorAll` and a live
  `HtmlCollection` for `GetElementsByTagName` and `Document.All`.
- E128280 source:
  `src/E128.Analyzers/Reliability/TaskResultDiscardedByDelegateAnalyzer.cs`.
  It fires on a non-async lambda converted to `Func<Task>`. consumer has 117
  sound sites.
- E128165 source:
  `src/E128.Analyzers/Security/HardcodedSecretAnalyzer.cs`. It analyzes
  literals by name, not call sinks.
- E128218 source:
  `src/E128.Analyzers/Design/ImplicitStateMachineAnalyzer*.cs`. The diagnostic
  is compilation-end and carries no properties today.
- System.CommandLine 3.0.0 exposes `SetAction(Func<ParseResult,
  CancellationToken, Task>)` and the `Task<int>` overload. consumer
  `CommitsCommand` discards a `Task<int>` with `_ = await`.
- consumer `TextRemovalRule` declares `int MaxTextLength = 300`. It has 259
  construction sites.
- `tests/Architecture.Tests` references `E128.Reference.Web`. No test builds a
  provider with `ValidateOnBuild`.

## Shared Helpers

| Helper                        | Contract                                                                 | Consumers            |
| ----------------------------- | ------------------------------------------------------------------------ | -------------------- |
| `TaskDelegateConversions`     | Resolve the converted delegate and expose the non-generic Task and generic Task queries. | E128280, E128297     |
| `AngleSharpCollections`       | Classify a resolved AngleSharp collection call as live or static.        | E128076, E128298     |
| `ConstantSources`             | Classify an expression as literal, constant, base64 literal, constant byte array, or static storage with a constant initializer. | E128165, E128296     |
| `GrpcTypes`                   | Resolve `GrpcServiceOptions`, `GrpcChannel`, and `GrpcChannelOptions` once. | E128294, E128295     |
| `FixSyntax.WrapAwaitReceiver` | Wrap an await in parentheses when the replaced node is a receiver or operand. | Four existing fixers |
| `AddReferenceWebServices`     | One registration list for the Web app and the test.                      | `Program`, DI test   |

## Narrow Shapes

- E128076 fires only for `AngleSharp.Dom.IHtmlCollection` and
  `IHtmlAllCollection` returns. An `INodeList` return stays silent.
- E128280 exempts a lambda passed to `Xunit.Assert.ThrowsAsync` or
  `ThrowsAnyAsync`. A user helper with the same name still reports.
- E128294 reports a literal `true` only.
- E128295 exempts loopback addresses and reports a constant `http://` address
  with `Credentials` set.
- E128296 reports a literal, a base64 literal, a zero-initialized array, or a
  static field with a constant initializer. A random or parameter source stays
  silent.
- E128297 reports a non-generic Task delegate that discards a `Task<T>` or
  `ValueTask<T>` result. The `Task<int>` overload stays silent.
- E128293 reports a non-constant name or bytes in the same method. A literal
  or `typeof` stays silent.

## Results

- E128292 to E128298 ship in E128.Analyzers 3.18.0, promoted to
  `AnalyzerReleases.Shipped.md`.
- E128076, E128165, and E128280 carry changed-rule tests and README notes.
- The full suite passes: 7165 tests, 7163 passed, 2 skipped.
- `scripts/check.sh` passes.
- consumer: 17 files changed on branch `fix/text-removal-threshold`. The
  Harvest build and 90 sanitizer tests pass. The worktree sits at
  `~/repos/e128/consumer-threshold`.
- The consumer probe of the new and changed rules is not run yet. Run it before
  the release tag, and add any false-positive remedy to this file.

## Acceptance Criteria

- All 16 rows are resolved in `index.md`, `catalog.md`, or
  `skipped-decisions.md`.
- E128292 to E128298 have descriptors, tests, README rows, and release rows.
- E128076, E128165, and E128280 have changed-rule tests and notes.
- The E128218 fix has an accept test and a decline test.
- The DI test builds the real registration with `ValidateOnBuild`.
- The await-receiver source-shape test fails on a call outside the helper.
- The consumer threshold change and probe are recorded.
- `scripts/check.sh` passes.

## Related

- [Plan](analyzer-candidates-batch-2-plan.md)
- [Tasks](analyzer-candidates-batch-2-tasks.md)
- [Register](../../lode/dotnet/analyzer-candidates/index.md)
- [Catalog](../../lode/dotnet/analyzer-candidates/catalog.md)
- [Skipped decisions](../../lode/dotnet/analyzer-candidates/skipped-decisions.md)
