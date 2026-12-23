# Rule-Local Helpers
*Updated: 2026-12-22T23:59:00Z*

A rule-local helper is an `internal static` class that serves one rule and its code fix. It lives beside the rule, not in the shared catalog. Read this page before you write a helper for one of these rules. A second rule that needs the helper moves its row to [Shared Analyzer Helpers](shared-helpers.md).

`HelperCatalogTests.EveryHelperClassIsCatalogued` reads every `internal static` class in the three analyzer assemblies. Each class must appear in the shared catalog, in [Code Fixer Decisions: Shared Helpers](../../decisions/code-fixers-helpers.md), or in the table below. Each row here names an owner rule that a descriptor declares.

| Helper | Owner | Contract |
| --- | --- | --- |
| `ArgumentTokenizer` | E128091 | Splits a `ProcessStartInfo.Arguments` string into argument expressions for the `ArgumentList` rewrite. |
| `CacheFileAtomicWriteSupport` | E128422 | Guards for the atomic-write fix: the move API, a simple path, the containing member, and the statement list. |
| `CacheFileAtomicWriteText` | E128422 | Builds the temporary-file write block that the atomic-write fix inserts. |
| `CacheFilePathAnalysis` | E128422 | Resolves the cache file path and decides whether the type reads the path back. |
| `CorePackageTrain` | E128326 | Decides which central package versions ship from the .NET release train. |
| `DevelopmentGuard` | E128285 | Detects a development-only guard around a node, such as `IsDevelopment()`. |
| `FileSystemPathHelpers` | E128001 | Path-method and CLI path-option queries for the file system path rule. |
| `IoMethodCatalog` | E128001 | Maps a `System.IO` method or constructor to the parameters that take a path. |
| `GeneratedRegexHelpers` | E128011 | Pattern parsing for the generated-regex rules and their two fixes. |
| `GeneratedRegexBacktrackingHelpers` | E128011 | The backtracking shapes: three unbounded dots, an optional last atom, and an overlapping alternation. |
| `GetOrAddFactoryCapture` | E128408 | Matches a `GetOrAdd` factory and lists its captured references for the state-overload fix. |
| `LargeStructSize` | E128217 | Measures a struct size for the by-value parameter rule. |
| `ListLoopGuard` | E128084 | True when a loop body can resize the list through another reference. |
| `ProcessLaunchScope` | E128223 | Resolves a process, its start info, and its streams to one root symbol. |
| `RequiredJsonConstructorParameters` | E128412 | Detection queries for the required JSON constructor parameter rule. |
| `SingleFlightEntryAnalysis` | E128427 | Finds the single-flight cache entry that a faulted task would keep. |
| `SingleFlightEntryCatchAnalysis` | E128427 | Decides whether a catch removes the entry and whether the key repeats. |
| `SpanOperationNames` | E128135 | Maps a span operation to the `TensorPrimitives` member name for the message and the fix. |
| `TypeVerdictCache` | E128071 | Holds the per-compilation FIPS type verdict cache outside the analyzer type, which RS1008 forbids. |
| `UnlinkedTimeoutTokenAnalysis` | E128424 | Decides whether a timeout token source needs a report. |
| `UnnecessaryAsyncStateMachineShape` | E128325 | Matches an async member whose only await ends the body. The rule and its fix share the match. |

## Related

- [Shared Analyzer Helpers](shared-helpers.md): helpers that two or more rules call
- [Analyzer Authoring](authoring.md): rule registration and code fix shape
