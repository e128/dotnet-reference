# Telemetry Hotpath Perf Fix Candidates
*Updated: 2026-12-21T13:08:15Z*

This read captures the code fix patterns from the `telemetry-hotpath-perf` plan on
2026-12-20. The perf phases covered clash verdict caching, image host isolation,
embedding batch tuning, img-squeeze bounds, and YouTube overlap with metadata
caching. Hardening candidates live in
[telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md).
The friction candidate lives in
[telemetry-hotpath-friction-fixes-2026-12-20.md](telemetry-hotpath-friction-fixes-2026-12-20.md).

## Verdict

| # | Shape | Score | Disposition |
| - | ----- | ----- | ----------- |
| 1 | Configuration-bound option property type lacks a configuration converter | 4/5 | implemented as E128421 |
| 2 | Timeout CancellationTokenSource is not linked to the caller token | 3/5 | implemented as E128424 |
| 3 | Unfiltered cancellation catch outside a loop returns a fallback | 4/5 | implemented as E128368 |
| 4 | Benchmark body constructs a target with side-effecting setup | 3/5 | implemented as E128425 |
| 5 | Benchmark shares mutable fixture state across operations without reset | 2/5 | new, cataloged |
| 6 | Independent network awaits run serially when no result dependency exists | 2/5 | new, cataloged |

Each score is frequency (0-2), coverage gap (0-1), expressibility (0-1), and value (0-1).
Candidates 1 to 6 come from the plan's code phases. Owned shapes from the same plan
stay out of this file: VSTHRD003 (task chaining through a parameter), VSTHRD011
(`Lazy<Task>`), E128222 (download filename containment), E128080 (byte-size naming),
E128363 and MA0051 (method length), S1541 (complexity), E128106 (index bound),
E128050 (benchmark duration parameter), E128395 (int overflow before long widening),
SS037 (direct `HttpClient` construction), CA2025 (task over a using-scoped disposable
awaited through a local), E128164 (hardcoded URL in the benchmark metadata seed),
E128066 (linear lookup inside a loop), E128040 (framework concurrency limits),
E128330 and E128368 (cancellation catch shapes), E128408 (`ConcurrentDictionary`
factory capture), E128092 (sync file IO in async code), and E128056 (exists check
TOCTOU).

## Candidate 1: Configuration-Bound Option Property Type Lacks A Converter

**Score**: 4/5. Frequency 1, coverage gap 1, expressibility 1, value 1.

`ConfigurationBinder` fills an options property through `TypeDescriptor.GetConverter`.
A type without a converter, such as `ByteSize`, silently keeps its default and ignores
the config key. Phase 4 kept `IndexingOptions.MaxEmbedSubBatchBytes` as an `int` with
the E128080 pragma because `ByteSize` has no configuration type converter. It maps the
value to `IndexOptions.MaxEmbedSubBatchSize` with `ByteSize.FromBytes`.
`ConversionOptions.MinOutputBytes` uses the same `int` form. `ImageLocalizerOptions`
still declares `ByteSize MaxImageBytes` on options bound from `Extraction:ImageLocalizer`,
so a config value for that key would not bind.

**Before**:
```csharp
public ByteSize MaxEmbedSubBatchBytes { get; set; }
```

**After**:
```csharp
public int MaxEmbedSubBatchBytes { get; set; } = DefaultMaxEmbedSubBatchByteCount;
```
Map the value to `ByteSize.FromBytes(...)` at the boundary.

**Why not covered**: E128033 checks init-only accessors on bound options. The validation
rules check validators. No installed rule checks whether the property type is convertible
by the configuration binder.

**Implementation sketch**: Find `AddOptions<T>().Bind(...)`, `BindConfiguration`, and
`Configure<T>(IConfiguration)` calls. Inspect public settable properties of `T`. Allow
primitives, `string`, enums, `DateTime`, `TimeSpan`, `Guid`, `Uri`, collections, and
types marked with `TypeConverterAttribute`. Report the rest when the declared type is
not a BCL type.

**Evidence**: `src/Harvest/Indexing/IndexingOptions.cs`, `src/Harvest/Indexing/IndexOptions.cs`,
`src/Harvest/Extraction/Cleaning/ImageLocalizerOptions.cs`, and `src/Harvest/Conversion/ConversionOptions.cs`.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Phase 4).

## Candidate 2: Timeout CancellationTokenSource Not Linked To Caller Token

**Score**: 3/5. Frequency 0, coverage gap 1, expressibility 1, value 1.

A method that takes a `CancellationToken` and creates a local timeout source must link
the caller token. A `new CancellationTokenSource(timeout)` token passed to an awaited
call ignores caller cancellation unless `CreateLinkedTokenSource(cancellationToken, timeout.Token)`
joins the two. Phase 5 added the linked token in `ImageOptimizer.ReencodeAsync`.
`ImageOptimizer.RunCwebpAsync`, `FfmpegAudioConverter`, `TesseractOcrService`,
`FileIngestionOrchestrator`, `YouTubeTranscriptService`, `PugFetcher`, `UrlSecurity`,
`SemanticQueryCache`, and `ComfyUIServerSupervisor` already use the same shape. No wrong
site exists in the repository, so frequency is 0.

**Before**:
```csharp
using var timeoutCts = new CancellationTokenSource(_reencodeTimeout);
await image.SaveAsync(tempPath, SelectEncoder(extension), timeoutCts.Token);
```

**After**:
```csharp
using var timeoutCts = new CancellationTokenSource(_reencodeTimeout);
using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
await image.SaveAsync(tempPath, SelectEncoder(extension), linkedCts.Token);
```

**Why not covered**: No installed rule traces a timeout source token into an awaited call
and compares it with the enclosing cancellation token. E128368 covers cancellation catch
filters inside loops only.

**Implementation sketch**: In a method with a `CancellationToken` parameter, find a local
`CancellationTokenSource` created from a delay or stopped with `CancelAfter`. If its
`.Token` reaches an awaited invocation and the method has no `CreateLinkedTokenSource`
call over both the local and caller tokens, report the source creation.

**Evidence**: `src/Harvest/Media/ImageOptimizer.cs` `ReencodeAsync` in the Phase 5 commit,
plus the nine existing linked sites listed above.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Phase 5).

## Candidate 3: Unfiltered Cancellation Catch Outside A Loop Returns A Fallback

**Score**: 4/5. Frequency 1, coverage gap 1, expressibility 1, value 1.

E128368 reports an unfiltered `catch (OperationCanceledException)` only inside a loop.
Outside a loop, a method that takes a `CancellationToken` and catches cancellation without
a `when (cancellationToken.IsCancellationRequested)` rethrow turns caller cancellation into
a timeout or fallback result. `ImageOptimizer.ReencodeAsync` carries the filtered rethrow
before its timeout catch. `PlaywrightSearchDriver.ExecuteAsync` returns a `Timeout` failure
for any cancellation, and `DashboardImagesService.ClassifyAndCacheCoreAsync` returns on any
cancellation.

**Before**:
```csharp
catch (OperationCanceledException)
{
    return new CruiseSearchResult.Failure(CruiseFailureKind.Timeout, "Operation timed out");
}
```

**After**:
```csharp
catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
{
    throw;
}
catch (OperationCanceledException)
{
    return new CruiseSearchResult.Failure(CruiseFailureKind.Timeout, "Operation timed out");
}
```

**Why not covered**: E128368 owns the unfiltered catch shape, but it scopes the check to
`IsInsideLoop`. The method-level shape falls outside that gate.

**Implementation sketch**: Widen E128368 past loop scope. Report a catch with no filter when
the caught type derives from `OperationCanceledException`, the containing method has a
`CancellationToken` parameter, and the catch body neither rethrows nor calls
`ThrowIfCancellationRequested` on the caller token. Keep the existing loop check unchanged.

**Evidence**: `src/TravelSearch/Cruise/PlaywrightSearchDriver.cs:33`,
`src/WatchEngine.Core/Dashboard/DashboardImagesService.cs:647`, and the correct form in
`src/Harvest/Media/ImageOptimizer.cs` `ReencodeAsync` and `RunCwebpAsync`.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Phase 5).

## Candidate 4: Benchmark Body Constructs A Target With Side-Effecting Setup

**Score**: 3/5. Frequency 0, coverage gap 1, expressibility 1, value 1.

`ImageSqueezeBenchmarks.OptimizeAsync` created `new ImageOptimizer()` on every operation
until Phase 5 hoisted one instance into `[GlobalSetup]`. The constructor runs
`ResolveCwebpPath`, which probes PATH through a child process. The benchmark therefore
measured the probe on every call and hid the re-encode cost. A benchmark body that
constructs a type whose constructor performs process or file setup measures that setup as
part of the target.

**Before**:
```csharp
var result = await new ImageOptimizer().OptimizeAsync(file, dryRun: true, CancellationToken);
return (int)result.Outcome;
```

**After**:
```csharp
[GlobalSetup]
public void GlobalSetup() => _optimizer = new ImageOptimizer();

[Benchmark]
public async Task<int> OptimizeAsync()
{
    var result = await _optimizer.OptimizeAsync(file, dryRun: true, CancellationToken);
    return (int)result.Outcome;
}
```

**Why not covered**: No installed rule checks benchmark fixture setup. E128050 owns
benchmark parameter naming only.

**Implementation sketch**: In a method marked `[Benchmark]`, find `new T(...)` for a type
declared in the compilation. Resolve the constructor declaration and report when its body
calls `Process.Start`, a process helper, or file or directory I/O. Skip BCL types and types
with a trivial constructor.

**Evidence**: `benchmarks/Benchmarks/ImageSqueezeBenchmarks.cs` in the Phase 5 commit and
`src/Harvest/Media/ImageOptimizer.cs` `ResolveCwebpPath`.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Phase 5).

## Cataloged Without Detail

**Candidate 5** scores 2/5: frequency 0, coverage gap 1, expressibility 0, value 1.
`EmbedConcurrencyBenchmarks` reused one database across operations, so the embedding cache
skipped every call after the first operation. The fix initializes the schema in
`[GlobalSetup]` and clears data rows before each operation. Static detection cannot tell a
benchmark that mutates shared fixture state from one that measures the mutation on purpose.
Recheck if a second benchmark repeats the fault.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Phase 1 and Phase 4).

**Candidate 6** scores 2/5: frequency 0, coverage gap 1, expressibility 0, value 1.
`YouTubeTranscriptService.FetchAsync` awaited the WEB upload-date call before starting
the caption request, so a cold fetch cost three serial latency periods. The fix starts
the caption task before the upload-date await and overlaps both requests, cutting the
benchmark to two latency periods. A static analyzer can find two awaits in one method
whose results are independent, but ordering, shared connection limits, and server rate
limits make independence noisy to prove. Recheck if a second fix site appears.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Phase 6).

## Related

- [index.md](index.md): open candidate rows
- [telemetry-hotpath-hardening-fixes-2026-12-20.md](telemetry-hotpath-hardening-fixes-2026-12-20.md): Hardening candidates 7 to 10, 12, 13, and 14
- [telemetry-hotpath-friction-fixes-2026-12-20.md](telemetry-hotpath-friction-fixes-2026-12-20.md): analyzer friction candidate 11
- [catalog.md](catalog.md): shipped rules
- [skipped-decisions.md](skipped-decisions.md): declined shapes
