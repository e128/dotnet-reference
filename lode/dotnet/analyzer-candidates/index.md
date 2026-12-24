# Analyzer Candidate Queue
*Updated: 2026-12-24T11:12:54Z*

This queue holds candidates to consider, active plans, and deferred candidates with a reason to revisit them.
The [reviewed sources ledger](reviewed-sources.md) tracks pages, not findings.
The [settled catalog](catalog.md) tracks shipped rules. The [declined decisions](skipped-decisions.md) explain rejections.
Keep unscored observations in the [capture ledger](capture-ledger.md).

## Queue Status

| Status   | Meaning                                            |
|----------|----------------------------------------------------|
| new      | Ready to consider                                  |
| planned  | An active plan owns the candidate                  |
| deferred | The notes name the evidence needed to reconsider it |

Score frequency (0-2), coverage gap (0-1), expressibility (0-1), and value (0-1).
A score of 3 or more merits consideration but does not override a reason to defer.

## Candidates for Consideration

| Pattern | Source | Score | Status | Notes |
|---------|--------|-------|--------|-------|
| Keyed `HttpClient` registered with `ServiceLifetime.Transient` | [Keyed DI guidance](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory-keyed-di) | 3/5 | new | Report explicit transient `AddAsKeyed` on a named client or the defaults builder. Skip default scope and tests for registration order. No fix: lifetime changes instance sharing. |
| Extension indexer on an array or `string` | [Extension indexers proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/extension-indexers.md) | 3/5 | new | C# 15 element access ignores these indexers. The compiler does not report the declaration. No fix: renaming or removal changes the API. |
| `IEnumerable<T>` extension indexer backed by `ElementAt` | [C# 15 smaller features](https://blog.nimblepros.com/blogs/csharp-15-smaller-features) | 3/5 | new | Warn on a bound indexer in an indexed loop over a known deferred sequence. Skip collections with indexed access. No fix: materialization changes evaluation. |
| `PipeReader.AsStream()` passed to `JsonSerializer.DeserializeAsync` | [JSON in .NET 10](https://quannguyen.substack.com/p/json-in-net-10-contracts-first-performance) | 3/5 | new | Require the matching .NET 10 reader overload. Hold the fix until tests verify reader ownership, completion, and cancellation. |
| Linear `LinkedList<T>.Remove(value)` on an unbounded waiter list | [Telemetry hardening](telemetry-hotpath-hardening-fixes-2026-12-20.md) | 3/5 | new | Report `Remove(value)` on a field-backed list whose `AddLast` result the caller discards. A fix needs to save and use the node handle. |
| Negated cancellation catch filter conflicts with RCS1236 | [Telemetry analyzer friction](telemetry-hotpath-friction-fixes-2026-12-20.md) | 3/5 | new | E128100 forbids the negated filter. RCS1236 rejects the body guard. Check the shared `ThrowIfCallerCanceled` helper as a fix candidate. |
| InternalsVisibleTo assembly name casing differs from the project AssemblyName | pugworks Phase 3 review 2026-12-23 (csproj IVT casing) | 3/5 | deferred | Report an `InternalsVisibleTo` assembly name whose casing differs from the friend project `AssemblyName`. The declaring compilation usually does not reference the friend assembly, and the csproj attribute is generated code, so the rule needs a project map additional file or a friend-compilation metadata check. A fixer can rewrite a source attribute only, not the csproj or another project. Reopen when the data source is chosen. Exact-name tools can miss the mismatch. |
| Frozen collection conversion drops the source comparer | https://csharp-coder.com/2026/06/c-frozen-collections-high-performance.html | 3/5 | new | Report ToFrozenDictionary() or ToFrozenSet() without a comparer argument when the receiver is a Dictionary, ConcurrentDictionary, or HashSet built with a non-default comparer. Skip receivers with the default comparer or an unknown comparer. E128132 owns culture-aware comparers in collection constructors, E128026 owns the intermediate HashSet in a freeze, and E128027 owns static readonly conversion. Fixer: pass the source Comparer property as the comparer argument, which preserves lookup behavior. Decline when the receiver has no readable Comparer property. |
| Regex.Matches allocation where Count or EnumerateMatches avoids it | https://mertozen.com/en/blog/dotnette-regex-generatedregex-nonbacktracking-timeout-span | 3/5 | new | Report regex.Matches(input) when the caller reads only the match count or the Index and Length members. Report regex.Matches(input).Count and a foreach over Matches that reads only Index or Length. Skip a result that escapes, is stored, is indexed, or is read through Value, Groups, or Result. E128265 owns a dynamic pattern without a timeout, and E128123 and MA0110 own a constant pattern. Fixer: rewrite regex.Matches(input).Count to regex.Count(input), which enumerates the same matches with the same timeout. Decline the foreach form until a fixer can prove that no group or value member is read. |
| Encoding.UTF8 round-trip around JsonSerializer | https://deanamite.dev/json-serialization-performance | 3/5 | new | Report Encoding.UTF8.GetBytes(JsonSerializer.Serialize(...)) and JsonSerializer.Deserialize<T>(Encoding.UTF8.GetString(bytes)) with an explicit UTF-8 encoding. Skip other encodings and custom converter chains that change bytes. E128131 owns GetString passed to Parse, E128209 owns GetBytes length in a loop, and E128141 owns a literal GetBytes. Fixer: replace the serialize round-trip with JsonSerializer.SerializeToUtf8Bytes, which emits the same UTF-8 bytes. Decline the deserialize direction until a test covers invalid UTF-8, because the string decode substitutes invalid bytes while the UTF-8 overload rejects them. |
| ChannelWriter.TryWrite result is discarded | https://velikececi.com/en/blog/2026-11-19-dotnet-channels-backpressure | 3/5 | new | Report a TryWrite call on a ChannelWriter whose bool result is unused. A bounded full channel then drops the item with no branch and no signal. Skip a result that is tested, returned, or stored, and skip an unbounded channel where TryWrite returns true unless closed. E128216 owns CreateUnbounded and the capacity guard rule owns zero capacity. No fix: the caller chooses reject with 503, await WriteAsync, or retry with a timeout. |
| Minimal API handler reads the form without antiforgery metadata | https://startdebugging.net/2026/09/how-to-disable-antiforgery-validation-for-a-single-minimal-api-endpoint-in-aspnetcore-11 | 3/5 | new | Report a minimal API handler that calls Request.ReadFormAsync or reads Request.Form without antiforgery metadata. In .NET 11 the automatic Fetch Metadata middleware infers no requirement, so the endpoint accepts cross-site posts. Skip an endpoint with RequireAntiforgeryToken metadata, DisableAntiforgery, a form-bound parameter, or a non-browser trust path. E128242 owns MVC actions only. No fix: adding the metadata makes an invalid verdict throw unless the handler checks IAntiforgeryValidationFeature. |
| Minimal API group DisableAntiforgery overrides an endpoint antiforgery opt-in | https://startdebugging.net/2026/09/how-to-disable-antiforgery-validation-for-a-single-minimal-api-endpoint-in-aspnetcore-11 | 3/5 | new | Report RequireAntiforgeryTokenAttribute or RequireAntiforgeryToken(true) metadata on an endpoint mapped inside a group that calls DisableAntiforgery. The group call registers through Finally and wins, so the endpoint accepts cross-site requests despite the opt-in. Skip a group opt-out with no endpoint opt-in and skip the global DisableCsrfProtection key. E128242 owns MVC actions. No fix: the developer chooses whether the group or the endpoint owns the policy. |
| Switch statement over a union or closed hierarchy omits a case type | https://jonathas.net/csharp-15-union-types.html | 3/5 | new | Report a switch statement, not a switch expression, over a union or closed hierarchy that has no arm for a case type and no default that throws. CS8509 covers only switch expressions, so the missing case compiles and falls through. Skip a switch expression, an open base type, and a switch that ends in a null, discard, or var arm. E128220 owns the discard arm in a union switch expression and E128088 owns an enum switch. No fix: the arm body belongs to the developer. |
| GroupBy followed by ToDictionary materializes each group | https://csharp-coder.com/2026/07/c-collections-performance-list-vs.html | 3/5 | deferred | Report only `GroupBy(key).ToDictionary(g => g.Key, g => g.ToList())` or the `ToArray` form with an unchanged element type and no ordering or projection. Skip a result that escapes or relies on Dictionary missing-key behavior. E128342 owns redundant ToList and E128085 owns SelectMany.ToList. Measured the simple form at 41 percent more allocation and about 1.5 times slower than ToLookup. The two consumer sites use Select, OrderBy, and ToList, where ToLookup changes ordering and value type, and they are copies of one method. Reopen with a production site of the simple form, or with a benchmark and a safe rewrite for the ordering form. No fix. |
| Union switch expression covers every case with no null arm | https://jonathas.net/csharp-15-union-types.html | 3/5 | new | Report a switch expression over a union or closed hierarchy with no null arm and no throwing default expression. A default union has a null Value, so the switch throws SwitchExpressionException at runtime with no compiler warning. CS8509 covers only missing case types, and E128220 covers a discard or var arm. Skip a switch that already has a null arm and skip an open base type. No fix: the null arm body is a design choice. Widening E128220 is the likely home. |
| Union with multiple object-shaped cases needs a JSON classifier | https://jonathas.net/csharp-15-union-types.html | 3/5 | new | Report a union used with System.Text.Json that has two or more reference-type case types and no JsonUnion TypeClassifier attribute. Serialization writes the active case with no type marker, so deserialization of two object shapes is ambiguous and throws. Skip a union with one reference-type case, value-only cases, and a union that no serializer call uses in the compilation. No fix: the classifier or an explicit discriminator is an API contract choice. |
| GetAlternateLookup on a comparer that is not built in | https://csharp-coder.com/2026/06/c-frozen-collections-high-performance.html | 3/5 | new | Report GetAlternateLookup<T>() when the collection comparer is a custom IEqualityComparer or comes from an expression that is not a built-in ordinal comparer. Those comparers throw InvalidOperationException at call time. Skip a comparer that is default, Ordinal, or OrdinalIgnoreCase. E128132 owns culture-aware collection comparers and the alternate lookup performance rule owns the string-to-span conversion. No fix: TryGetAlternateLookup changes the control flow to a bool check. |
| IValueTaskSource state changes after SetResult | https://devinside.cloud/async-in-dotnet-10-and-11-from-the-inside | 3/5 | new | Report a write to an instance field after a SetResult or TrySetResult call on the same IValueTaskSource in one method body. A consumer continuation can run inline before the write, so a reuse flag mutated after completion races and can hang. Skip a write that happens before completion and skip a local or parameter target. CA2012 owns the consumer side and E128159 owns TaskCompletionSource options. No fix: the reset and return sequence belongs in GetResult and finally. |
| ArgumentException parameter suffix leaks into CLI diagnostics | pugworks cli-chain-tools Hardening 2026-12-23 (U-19) | 3/5 | new | Report a catch block for ArgumentException that prints Message to a CLI error stream without stripping the parameter suffix. Skip loggers, debug output, and callers that already strip the suffix. MA0015 and CA2208 own construction and parameter name validity. No fix: the stripping helper and message wording belong to the CLI. |

## Deferred Candidates

In this table, `Site` means a production call site that confirms the cost or defect.

| Pattern | Source | Score | Status | Notes |
|---------|--------|-------|--------|-------|
| Random-key `OrderBy` used as a shuffle | [.NET 10 performance](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10) | 3/5 | deferred | Site. Check `Enumerable.Shuffle` availability. A rewrite changes the distribution and seeded behavior. |
| Per-element random loop builds an array or string | [.NET 10 performance](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10) | 3/5 | deferred | Site. Verify `GetItems` binding, generator semantics, and evaluation order. |
| Loop-invariant interpolation in an enumerable predicate | [C# performance investigation](https://guillaume.techene.net/en/2025/03/finding-and-optimizing-code-performance-in-csharp) | 3/5 | deferred | Site. Hoist only if formatting is stable and nonthrowing. Skip expression trees and side effects. |
| Hex string from `Concat` over byte `ToString("x2")` | [Memory optimizations](https://mijailovic.net/2025/04/10/memory-optimizations) | 3/5 | deferred | Site. Match case, input type, and enumeration behavior before offering `Convert.ToHexStringLower` or `Convert.ToHexString`. |
| JSON payload read as a string before deserialization | [Memory optimizations](https://mijailovic.net/2025/04/10/memory-optimizations) | 3/5 | deferred | Site. Check file encoding, HTTP options, and exceptions before switching to streams. E128227 owns the `HttpContent` read. |
| `lock` wraps only a concurrent collection call | [Synchronization guidance](https://jit.team/multithreaded-work-synchronization-in-c-net-part-2) | 3/5 | deferred | Site and proof that the lock does not coordinate other paths. No automatic lock removal. |
| `PasswordSignInAsync` passes `lockoutOnFailure: false` | [ASP.NET Identity decision](web-research-decisions.md) | 3/5 | deferred | Revisit when an ASP.NET Identity consumer appears. No fix: changing lockout changes policy. |
| `Tensor<T>` arithmetic reassignment inside a loop | [.NET 10 performance](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10) | 3/5 | deferred | Site. Verify that compound assignment does not change observable aliasing. |
| Pinned `GCHandle` without a typed handle | [.NET 10 performance](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10) | 3/5 | deferred | Site. Check handle lifetime and address calculation. Skip escaping handles and `Target` reads. E128189 owns a missing `Free`. |
| Manual `ConcurrentDictionary` retry loop | [Synchronization guidance](https://jit.team/multithreaded-work-synchronization-in-c-net-part-2) | 3/5 | deferred | Site. Check comparer behavior, retries, and side effects before offering `AddOrUpdate` or `GetOrAdd`. |
| `MemoryPool<byte>` owner disposed without zeroing | [Memory management](https://developersvoice.com/blog/dotnet/c-sharp-high-performance-memory-management) | 3/5 | deferred | Site. Consider widening E128110 for a known owner. Any fix must clear the entire buffer before return, including on exceptions. |
| Parallel body mutates a non-concurrent collection | [Synchronization guidance](https://jit.team/multithreaded-work-synchronization-in-c-net-part-2) | 3/5 | deferred | Site. Report captured mutable collections. Skip thread-local collections and synchronized writes. No fix. |
| Unbounded `BlockingCollection<T>` | [Memory management](https://developersvoice.com/blog/dotnet/c-sharp-high-performance-memory-management) | 3/5 | deferred | Site. Consider widening E128216. No fix: capacity belongs to the caller. |
| `ReadOnlySequence<T>` copied with `ToArray()` | [Memory management](https://developersvoice.com/blog/dotnet/c-sharp-high-performance-memory-management) | 3/5 | deferred | Site with an avoidable copy. No fix when the consumer needs a contiguous buffer. |
| `Task.WhenAny` drain loop over a mutable list | [Task drain-loop measurements](https://dev.to/ssukhpinder/the-whenany-drain-loop-can-finally-retire-144c) | 3/5 | deferred | Site. Check `Task.WhenEach` availability and preserve fault handling and observation order. E128066 reports list removal. |
| `Dictionary.TryGetValue` then indexer write | [Dictionary update measurements](https://dev.to/ssukhpinder/i-hashed-every-word-twice-to-count-it-once-1mg9) | 3/5 | deferred | Site. Check key evaluation and exceptions before using `GetValueRefOrAddDefault`. Missing-key insertion must not move before a throwing expression. |
| ASP.NET Core middleware order violation | [ASP.NET Core middleware order](https://learn.microsoft.com/aspnet/core/fundamentals/middleware) | 3/5 | deferred | Site. Check only documented ordering constraints. ASP0001 owns authorization before routing. No automatic reorder without pipeline evidence. |
| Authorization policy checks `scope` or `scp` with `RequireClaim` | [ASP.NET Core authorization guidance](https://dev.to/chethanramaswamy/aspnet-core-authentication-authorization-explained-what-to-use-when-and-how-to-ship-it-safely-fo2) | 3/5 | deferred | Confirm the issuer emits space-delimited values. No fix: the issuer defines claim layout. |
| `IFormFile` metadata is the only upload validation | [ASP.NET Core upload guidance](https://learn.microsoft.com/aspnet/core/mvc/models/file-uploads) | 3/5 | deferred | Site that accepts uploads on metadata alone. Skip validation that checks content. No fix: the application defines validation policy. |
| `IFormFile.FileName` used as a storage path segment | [ASP.NET Core upload guidance](https://learn.microsoft.com/aspnet/core/mvc/models/file-uploads) | 3/5 | deferred | Site and an ownership check against CA3003 and S2083. No fix: storage names are part of the application contract. |
| Extension member shadowed by an instance member of the receiver | [Extension members](https://ladeak.net/posts/extension-members-14) | 3/5 | deferred | Confirm a production collision and distinguish intentional compatibility polyfills. The queue tracks array and string indexers separately. |
| Benchmark shares mutable fixture state across operations without reset | [Telemetry performance](telemetry-hotpath-perf-fixes-2026-12-20.md) | 2/5 | deferred | Find a static signal that distinguishes a leaked cache from intentional state. E128425 covers a different benchmark setup shape. |
| Independent network awaits run serially | [Telemetry performance](telemetry-hotpath-perf-fixes-2026-12-20.md) | 2/5 | deferred | Find a shape that proves both ordering and rate limits permit concurrent calls. |
| Cache decorator persists a fallback verdict after a judge failure | [Telemetry hardening](telemetry-hotpath-hardening-fixes-2026-12-20.md) | 2/5 | deferred | Find a static signal that distinguishes a transient failure from an intentional verdict. |
| Shared resilience rejection charged to per-host failure state | [Telemetry hardening](telemetry-hotpath-hardening-fixes-2026-12-20.md) | 2/5 | deferred | Find a local configuration pattern that proves the strategy is shared. |
| Custom async gate accepts a non-positive capacity or threshold | [Telemetry hardening](telemetry-hotpath-hardening-fixes-2026-12-20.md) | 2/5 | deferred | Revisit at a second call site. E128040 covers framework limits. |
| Cookie-authenticated endpoint opts out of .NET 11 antiforgery | https://mertozen.com/en/blog/dotnet-11-aspnet-core-guvenligi-otomatik-csrf-fetch-metadata-dbsc | 3/5 | deferred | Reopen with a production endpoint that uses DisableAntiforgery() or IgnoreAntiforgeryToken under cookie authentication. In .NET 11, DisableAntiforgery() turns off both token validation and the Fetch Metadata middleware. A JSON endpoint receives no enforcement even when the middleware records a verdict. E128242 owns MVC actions with no antiforgery validation and treats ApiController as silent. E128241 owns wildcard CORS with credentials. No fix: trust policy belongs to the endpoint. |
| Frozen collection built inside a loop | https://csharp-coder.com/2026/06/c-frozen-collections-high-performance.html | 3/5 | deferred | Report ToFrozenDictionary or ToFrozenSet called inside a loop body, which rebuilds the frozen structure each iteration. Measured build cost was 2.4 to 2.8 ms for 10,000 strings versus 0.32 to 0.37 ms for Dictionary. E128027 owns static readonly conversion and E128026 owns the intermediate HashSet. Reopen with a production loop site and proof that the source does not change per iteration. No fix: hoisting depends on loop invariance. |
| Channel writer is not completed on every producer exit path | https://velikececi.com/en/blog/2026-11-19-dotnet-channels-backpressure | 3/5 | deferred | Report a local Channel whose writer is written and whose method returns or throws without Complete or TryComplete. A consumer awaiting ReadAllAsync then hangs with no exception. Skip a channel whose writer escapes or is completed in a finally block. E128216 owns CreateUnbounded. Reopen with a production site and ownership proof. No fix: ownership may cross methods. |

## Working the Register

1. Check the queue, shipped catalog, and declined decisions with `scripts/candidate-register.sh search <terms>` before you add a row.
2. Keep one row per pattern. Update it when you find another example.
3. Record what reports, what stays silent, who owns adjacent shapes, and whether a fix preserves behavior.
4. Keep detail in the row or link to focused evidence. Do not add dated research reports.
5. Remove a completed or declined row and its queue-only details. Retain the outcome in the correct reference.
6. Run `scripts/sweep-sources.sh check` when source rows change.
7. Add a row with `scripts/candidate-register.sh add --section open --pattern ... --source ... --score ... --notes ...`. It rejects a duplicate pattern and stamps the file. Use `--section ledger` for an unscored capture.

### Captured: Treat a file read after the operation under test as a state assertion, not a redundant disk round-trip (1/3): score pending
> **Key**: `treat-a-file-read-after-the-operation-under-test-as-a-state-a`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Treat a file read after the operation under test as a state assertion, not a redundant disk round-trip
> **Why**: E128064 flagged rereads that detect mutation of occupied and invalid files. A fixture wrapper hid the write instead of resolving the false positive.
> **Source**: `review 2026-12-21T20:04:58Z`, occurrence 1 of 3

### Captured: Drop an empty PropertyGroup from a new project file (1/3): score pending
> **Key**: `drop-an-empty-propertygroup-from-a-new-project-file`
> **Class**: `style`, **Lang**: `cs`, **File**: `src/Pug.HtmlToMarkdown/Pug.HtmlToMarkdown.csproj`
> **Pattern**: Drop an empty PropertyGroup from a new project file
> **Why**: Pug.HtmlToMarkdown.csproj carried an empty PropertyGroup that does nothing.
> **Source**: `review 2026-12-23T16:24:15Z`, occurrence 1 of 3

### Captured: Retarget literal source paths in tests in the same commit as the move (1/3): score pending
> **Key**: `retarget-literal-source-paths-in-tests-in-the-same-commit-as-`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `tests/Harvest.Tests/Audit/RefactorSnapshotTests.cs`
> **Pattern**: Retarget literal source paths in tests in the same commit as the move
> **Why**: RefactorSnapshotTests built src/Harvest/Conversion/CondeNastRuleSet.cs after Phase 2 moved the file to src/Pug.HtmlToMarkdown, so the full suite failed on FileNotFound until Refine retargeted the path.
> **Source**: `run 2026-12-23T17:54:37Z`, occurrence 1 of 3

### Captured: Resolve shared test fixtures from the solution root instead of the caller project directory (1/3): score pending
> **Key**: `resolve-shared-test-fixtures-from-the-solution-root-instead-o`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `tests/Pug.Rendering.Testing/TestCollateral.cs`
> **Pattern**: Resolve shared test fixtures from the solution root instead of the caller project directory
> **Why**: After the move to Pug.Rendering.Testing the parent-directory rule missed tests/Harvest.Tests/TestCollateral and every call fell back to the output copy.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Use TestCollateral.GetDirectory instead of hand-built project paths and silent returns in tests (1/3): score pending
> **Key**: `use-testcollateral-getdirectory-instead-of-hand-built-project`
> **Class**: `design`, **Lang**: `cs`, **File**: `tests/Pug.HtmlToMarkdown.Tests/Conversion/Converters/MhtmlDocumentConverterTests.cs`
> **Pattern**: Use TestCollateral.GetDirectory instead of hand-built project paths and silent returns in tests
> **Why**: The test coupled to Harvest.Tests by path arithmetic and returned early when the fixture was missing.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Extract a shared pipeline finish path onto the base converter (1/3): score pending
> **Key**: `extract-a-shared-pipeline-finish-path-onto-the-base-converter`
> **Class**: `design`, **Lang**: `cs`, **File**: `src/Pug.HtmlToMarkdown/HtmlDocumentConverter.cs`
> **Pattern**: Extract a shared pipeline finish path onto the base converter
> **Why**: HtmlDocumentConverter and MhtmlDocumentConverter repeated the readable gate, write, size outcome, and result construction.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Do not keep a downstream-only helper on a shared library base class (1/3): score pending
> **Key**: `do-not-keep-a-downstream-only-helper-on-a-shared-library-base`
> **Class**: `design`, **Lang**: `cs`, **File**: `src/Pug.HtmlToMarkdown/BaseDocumentConverter.cs`
> **Pattern**: Do not keep a downstream-only helper on a shared library base class
> **Why**: RemoveFolderIfEmpty is called only by Harvest converters, while the base lives in the library.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Do not name a library activity source after one consumer app (1/3): score pending
> **Key**: `do-not-name-a-library-activity-source-after-one-consumer-app`
> **Class**: `design`, **Lang**: `cs`, **File**: `src/Pug.HtmlToMarkdown/HtmlConversionPipeline.cs`
> **Pattern**: Do not name a library activity source after one consumer app
> **Why**: The pipeline emits spans under HarvestActivitySource, so the library tracing identity names Harvest.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Keep library tests with the library project (1/3): score pending
> **Key**: `keep-library-tests-with-the-library-project`
> **Class**: `design`, **Lang**: `cs`, **File**: `tests/Harvest.Tests/RuleSetInterpreterTests.cs`
> **Pattern**: Keep library tests with the library project
> **Why**: RuleSetInterpreterTests and SanitizerGovernanceTests still test moved library types under Harvest.Tests.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Use TempDir instead of a second temp-dir helper (1/3): score pending
> **Key**: `use-tempdir-instead-of-a-second-temp-dir-helper`
> **Class**: `design`, **Lang**: `cs`, **File**: `tests/Pug.HtmlToMarkdown.Tests/Conversion/ConverterFixtures.cs`
> **Pattern**: Use TempDir instead of a second temp-dir helper
> **Why**: ConverterFixtures duplicates temp-dir create and delete from TempDir with different cleanup semantics.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Avoid redundant anti-vacuity assertions (1/3): score pending
> **Key**: `avoid-redundant-anti-vacuity-assertions`
> **Class**: `style`, **Lang**: `cs`, **File**: `tests/Architecture.Tests/ProjectBoundaryTests.cs`
> **Pattern**: Avoid redundant anti-vacuity assertions
> **Why**: The boundary test asserts NotEmpty and an anchor list that already fails on an empty list.
> **Source**: `review 2026-12-23T18:21:53Z`, occurrence 1 of 3

### Captured: Write converted text through one base helper for pipeline and extraction converters (1/3): score pending
> **Key**: `write-converted-text-through-one-base-helper-for-pipeline-and`
> **Class**: `design`, **Lang**: `cs`, **File**: `src/Harvest/Conversion/Converters/ExtractionDocumentConverter.cs`
> **Pattern**: Write converted text through one base helper for pipeline and extraction converters
> **Why**: ExtractionDocumentConverter repeated the minimum-size outcome, atomic write, and result construction now owned by CompletePipelineAsync.
> **Source**: `review 2026-12-23T18:31:24Z`, occurrence 1 of 3
