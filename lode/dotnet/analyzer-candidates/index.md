# Analyzer Candidate Queue
*Updated: 2026-12-23T16:24:15Z*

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

## Working the Register

1. Check the queue, shipped catalog, and declined decisions before you add a row.
2. Keep one row per pattern. Update it when you find another example.
3. Record what reports, what stays silent, who owns adjacent shapes, and whether a fix preserves behavior.
4. Keep detail in the row or link to focused evidence. Do not add dated research reports.
5. Remove a completed or declined row and its queue-only details. Retain the outcome in the correct reference.
6. Run `scripts/sweep-sources.sh check` when source rows change.

### Captured: Treat a file read after the operation under test as a state assertion, not a redundant disk round-trip (1/3): score pending
> **Key**: `treat-a-file-read-after-the-operation-under-test-as-a-state-a`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Treat a file read after the operation under test as a state assertion, not a redundant disk round-trip
> **Why**: E128064 flagged rereads that detect mutation of occupied and invalid files. A fixture wrapper hid the write instead of resolving the false positive.
> **Source**: `review 2026-12-21T20:04:58Z`, occurrence 1 of 3

### Captured: Match InternalsVisibleTo assembly casing to the project AssemblyName (1/3): score pending
> **Key**: `match-internalsvisibleto-assembly-casing-to-the-project-assem`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `src/Pug.HtmlToMarkdown/Pug.HtmlToMarkdown.csproj`
> **Pattern**: Match InternalsVisibleTo assembly casing to the project AssemblyName
> **Why**: Harvest has AssemblyName harvest while the Pug.HtmlToMarkdown grant read Harvest; Roslyn accepts the case-insensitive match today but exact-name tools may not.
> **Source**: `review 2026-12-23T16:24:14Z`, occurrence 1 of 3

### Captured: Drop an empty PropertyGroup from a new project file (1/3): score pending
> **Key**: `drop-an-empty-propertygroup-from-a-new-project-file`
> **Class**: `style`, **Lang**: `cs`, **File**: `src/Pug.HtmlToMarkdown/Pug.HtmlToMarkdown.csproj`
> **Pattern**: Drop an empty PropertyGroup from a new project file
> **Why**: Pug.HtmlToMarkdown.csproj carried an empty PropertyGroup that does nothing.
> **Source**: `review 2026-12-23T16:24:15Z`, occurrence 1 of 3
