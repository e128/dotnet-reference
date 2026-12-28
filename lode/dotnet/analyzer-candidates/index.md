# Analyzer Candidate Queue
*Updated: 2026-12-27T22:31:55Z*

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
| Path containment prefix appends separator to an untrimmed root | [Harness Image Gen review](harness-image-gen-2026-12-25.md) | 3/5 | new | Report StartsWith containment built as root + Path.DirectorySeparatorChar when root may end with a separator or be a filesystem root. Skip calls already using a shared containment helper. E128263 owns the missing-separator case. Fixer: normalize root with Path.EndsInDirectorySeparator or direct to Pug.Core.FilePathContainment.IsInside when referenced. |
| Post-kill exit grace wait cannot use an unlinked timeout token | [Harness Image Gen friction](harness-image-gen-2026-12-25.md) | 3/5 | new | E128424 requires linking a grace-wait timeout source to the already-cancelled caller token, so the wait cancels immediately; E128368 then forces a cancellation filter checking both tokens. Skip already-linked waits. No fixer: analyzer policy. |
| volatile write-once lazy reference field assigned with ??= | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report a volatile reference field whose only writes are ??=, a field initializer, or a constructor assignment, and whose reads only null-check or read the value. Normal reference publication already has release semantics and reads have acquire semantics, so volatile adds acquire barriers on ARM64 and blocks hoisting. Skip fields with compound assignment, increment, Interlocked value arithmetic, or volatile reads that synchronize other plain fields. Fixer: remove the volatile keyword. Decline when a volatile read guards a plain field write in the same method. |
| ThreadPool.RegisterWaitForSingleObject captures the caller ExecutionContext | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report RegisterWaitForSingleObject calls outside a static field initializer. The registration captures AsyncLocal state and pins the request graph for the wait lifetime. UnsafeRegisterWaitForSingleObject has the same signature without flow. Fixer: rename the call, declined when the callback body in this compilation reads an AsyncLocal member. Adjacent no-fix shape: new Timer(...) in a method body has no unsafe twin and needs SuppressFlow or an unsafe wait registration. |
| Type declares 16 or more AsyncLocal fields | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report a type with 16 or more AsyncLocal<T> fields. At 17 entries a flow switches ExecutionContext to a dictionary cloned on every write (about 4-5x). The field count is a proxy: AsyncLocal values from several types compose one flow, so counts per type can miss the cliff. No fix: grouping into one immutable object needs a new type and call-site changes. |
| Task from a non-async method stored in a local or field before return | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report a non-async method whose result of an async call, Task.FromResult, Task.CompletedTask, or ValueTask creation is assigned to a local or field and then returned. Under .NET 11 runtime-async the direct return is a zero-allocation fast path, and storing the Task materializes a heap Task. E128426 owns a fast path that ignores a cancelled token. Fixer: return the expression directly when the local has no other read and no intervening statement. Decline the field form: tracking pending state with a bool and try/finally is a redesign. |
| out parameter assigned inside a loop | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report an out parameter assigned in a loop body or on several paths before the final value is read by the caller. The caller-visible writes defeat register accumulation, and the JIT cannot prove they do not alias other accesses. Skip a parameter read inside the loop. Fixer for a single-return method: accumulate in a new local, rewrite the assignments to the local, and assign the parameter once before the return. Decline multi-return methods and ref parameters. |
| (int) Math.Log10 cast used as a digit count | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report (int)Math.Log10(x), (int)Math.Log(x, 10), and the MathF forms when x is uint or ulong. The double round trip loses precision at exact powers and costs a floating-point logarithm; uint.Log10 (.NET 11+) is exact and division-free. Skip signed operands (a cast wraps negatives) and any log used as a real value. Fixer: uint.Log10(x) when the compilation declares it, with the result kept in the target type. Math.Log2 casts map to uint.Log2 the same way. |
| StringBuilder hex loop appends byte ToString("x2") per byte | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report a foreach or for loop whose only body is sb.Append(b.ToString("x2")) or sb.Append(b.ToString("X2")) over a byte collection. Each call allocates a string; Convert.ToHexStringLower and ToHexString are SIMD-vectorized. Skip a loop that appends separators or other values. Fixer: replace the loop with sb.Append(Convert.ToHexStringLower(source.AsSpan())) and match the case. The deferred Concat-over-Select hex row owns the LINQ form; E128140 owns span element loops. |
| Vector lane sum reads every lane through the indexer | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report v[0] + v[1] + ... covering all lanes of a Vector128, Vector256, or Vector512 value. Variable and constant lane indexing spills the vector register to the stack; Vector128.Sum and the matching helpers fold lanes in registers. Fixer: replace the full closed lane sum with Vector128.Sum(v) (or the 256/512 form) for numeric element types whose Sum helper exists. Decline a subset of lanes, a product or max fold, and a lane loop (report only); the loop var semantics differ. |
| span.Slice(start, span.Length - end) two-argument computed slice | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report receiver.Slice(start, receiver.Length - end) on .NET 10 and 11, where the JIT leaves a redundant safety check that the two-step form eliminates: receiver.Slice(start).Slice(0, receiver.Length - start - end). Behavior is identical on every version; only the codegen differs. Fixer only when the receiver is a simple name (local or parameter), so the rewrite repeats no call. Decline a start expression that reads the receiver length again and decline when the length term names a different span. |
| ConfigureHttpJsonOptions adds a converter or encoder | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report a Converters.Add or SerializerOptions.Encoder assignment inside the ConfigureHttpJsonOptions lambda. Any custom converter or encoder, even JavaScriptEncoder.Default, disables the SerializeHandler fast path globally and silently. Skip converters registered only on a context or a single JsonSerializerOptions that no HTTP path uses. No fix: removing the converter or encoder changes the JSON contract; the developer chooses source generation or the custom pipeline. |
| Results.Text called with a literal 200 status code on a hot path | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report Results.Text(...) with an explicit statusCode argument of literal 200. Passing the status code resolves ILoggerFactory and creates a logger per request for the default outcome. Fixer (a): drop the statusCode argument. Fixer (b): hoist a constant-argument call in a handler to a private static readonly field on the containing type. Decline the hoist in top-level statements and for any non-constant argument. |
| HttpHeaders typed collection Count check allocates the wrapper | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report headers.AcceptEncoding.Count and headers.ContentEncoding.Count compared against 0 (and the matching request ContentEncoding form). The typed properties eagerly allocate wrapper collections. NonValidated.TryGetValues reads without allocation. Fixer: Count > 0 becomes headers.NonValidated.TryGetValues("Accept-Encoding", out _), Count == 0 becomes its negation, with the Content-Encoding name for the content form. Skip a check that also reads the typed values, and skip other header properties until their names are mapped. |
| Static compression TryCompress or TryDecompress called inside a loop | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report a static TryCompress or TryDecompress call on the .NET 11 span compression types (GZipEncoder, ZLibEncoder, DeflateEncoder, ZstandardEncoder and decoders) inside a loop body. Each static call allocates and destroys a full native compression context. Skip a call outside any loop. No fix: reusing an instance with Reset is per-thread state and the loop owner must hold it. E128267 owns decompression without an output bound. |
| Mutable array field re-read in a synchronous loop condition and indexer | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Widening of E128235, which owns readonly array fields and stays silent on mutable fields. Report a private array or List field read in a synchronous loop. The body must not assign the field, pass it by ref, or await. Copying the field to a local (var array = _arrayField;) lets the JIT hoist the load and elide bounds checks. Fixer: insert the local before the loop and rewrite the field reads inside the loop only. Decline a loop assignment, a store through this, and async methods. An async local stays live across the await. |
| Ascending constant index stores to the same array | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report consecutive statements array[low] = value; array[high] = value; with constant indices in ascending order and no intervening statement. Accessing the highest index first lets the JIT eliminate bounds checks for the lower indices. Fixer: reverse the statement group. Decline a right-hand side that touches the same array or calls a method. The fixer accepts only pure constant or name right-hand sides. |
| MemoryStream created from Encoding.UTF8.GetBytes for a Stream parameter | https://raw.githubusercontent.com/EgorBo/BlazingFastDotnet/main/SKILL.md | 3/5 | new | Report new MemoryStream(Encoding.UTF8.GetBytes(text)) when the stream is passed to an API that takes a Stream or stored as one. The GetBytes call allocates a byte array that StringStream (.NET 11+, System.IO) avoids by encoding into the caller buffer on demand. Fixer: replace the creation with new StringStream(text, Encoding.UTF8) when the compilation declares StringStream. Decline when the code reads MemoryStream members (ToArray, GetBuffer, Capacity) or mutates the stream position. E128271 owns new MemoryStream(bytes).ToArray(). |
| Single-char string StartsWith or EndsWith conflicts between CA1865/MA0089 and MA0001 | pugworks tools-batch-conversion Refine 2026-12-26 (LeafPropertyReader) | 3/5 | new | CA1865 and MA0089 demand the char overload for a one-character string literal; MA0001 and CA1307 demand a StringComparison overload that a char has no form of. Report only the site where both families are enabled; skip disabled rules. No fix: analyzers disagree, and the current workaround compares the first char with an index. |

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
| Regex path alternation lacks a left boundary anchor | pugworks opencode-codex-parity-syncs Hardening 2026-12-27 (tools/plan-gate/ScriptChecker.cs finding 22) | 3/5 | deferred | Report a constant Regex whose alternation branch matches a repo-root path literal such as rules/ plus a path character class with no leading caret, word boundary, or negative lookbehind, because a nested path such as src/foo/rules/bar.md then matches as an instruction edit. Skip an anchored branch and skip non-regex path checks. E128263 owns StartsWith path containment, E128265 owns a dynamic regex without a timeout, E128273 owns a multiline whitespace escape, and E128384 owns a replacement value. Deferred because no static signal separates an intended mid-string path match from a repo-root match without a per-repo root path list. No fixer: inserting a lookbehind changes matches where a path character precedes the token. |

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
### Captured: When a pixel signature is unavailable, treat the pair as not near rather than near (1/3): score pending
> **Key**: `when-a-pixel-signature-is-unavailable-treat-the-pair-as-not-n`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: When a pixel signature is unavailable, treat the pair as not near rather than near
> **Why**: A missing or undecodable signature means no pixel evidence; returning true on double-null can group corrupt files as duplicates
> **Source**: `review 2026-12-24T18:43:56Z`, occurrence 1 of 3
### Captured: When classification is disabled for duplicate gating, read cached metadata but never invoke the classifier (1/3): score pending
> **Key**: `when-classification-is-disabled-for-duplicate-gating-read-cac`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: When classification is disabled for duplicate gating, read cached metadata but never invoke the classifier
> **Why**: A classify-off path must preserve the no-classifier-call contract while still allowing cached metadata to satisfy a metadata gate
> **Source**: `review 2026-12-24T18:43:57Z`, occurrence 1 of 3
### Captured: A background classification catch must cover the same failure set as the classification path it wraps (1/3): score pending
> **Key**: `a-background-classification-catch-must-cover-the-same-failure`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: A background classification catch must cover the same failure set as the classification path it wraps
> **Why**: Widening the called path without widening the catch lets fire-and-forget tasks fault unobserved
> **Source**: `review 2026-12-24T18:43:57Z`, occurrence 1 of 3
### Captured: Reuse existing path containment helpers instead of copying guard logic (1/3): score pending
> **Key**: `reuse-existing-path-containment-helpers-instead-of-copying-gu`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `src/WatchEngine.Core/Synthesis/DrawThingsImageSynthesisClient.cs`
> **Pattern**: Reuse existing path containment helpers instead of copying guard logic
> **Why**: A copied guard missed filesystem root and trailing separators and skipped symlink resolution; call Pug.Core.FilePathContainment.IsInside
> **Source**: `review 2026-12-25T16:44:49Z`, occurrence 1 of 3
### Captured: Catch every documented Process.Kill entireProcessTree exception (1/3): score pending
> **Key**: `catch-every-documented-process-kill-entireprocesstree-excepti`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `src/WatchEngine.Core/Synthesis/DrawThingsImageSynthesisClient.cs`
> **Pattern**: Catch every documented Process.Kill entireProcessTree exception
> **Why**: Kill can throw AggregateException and NotSupportedException as well as Win32Exception and InvalidOperationException, so an incomplete catch escapes shutdown or cancellation
> **Source**: `review 2026-12-25T16:44:49Z`, occurrence 1 of 3
### Captured: Write backend output to a temp sibling before moving over the target (1/3): score pending
> **Key**: `write-backend-output-to-a-temp-sibling-before-moving-over-the`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `tools/image-gen/ImageGenService.cs`
> **Pattern**: Write backend output to a temp sibling before moving over the target
> **Why**: A failed or timed-out process can leave a partial file at the requested path; verify success and clean the temp file in finally
> **Source**: `review 2026-12-25T16:44:49Z`, occurrence 1 of 3
### Captured: Declare MCP tools destructive when they overwrite output files (1/3): score pending
> **Key**: `declare-mcp-tools-destructive-when-they-overwrite-output-file`
> **Class**: `design`, **Lang**: `cs`, **File**: `tools/image-gen/ImageGenMcpTools.cs`
> **Pattern**: Declare MCP tools destructive when they overwrite output files
> **Why**: Tool metadata must match the write or overwrite behavior so clients and users see destructive semantics
> **Source**: `review 2026-12-25T16:44:49Z`, occurrence 1 of 3
### Captured: Expand leading tilde in configured process executable paths (1/3): score pending
> **Key**: `expand-leading-tilde-in-configured-process-executable-paths`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `src/WatchEngine.Core/Synthesis/DrawThingsImageSynthesisClient.cs`
> **Pattern**: Expand leading tilde in configured process executable paths
> **Why**: A configured ~/ executable fails to start unless expanded before ProcessStartInfo
> **Source**: `review 2026-12-25T16:44:49Z`, occurrence 1 of 3
### Captured: Bound test process waits and keep helper scripts inside the temp directory (1/3): score pending
> **Key**: `bound-test-process-waits-and-keep-helper-scripts-inside-the-t`
> **Class**: `style`, **Lang**: `cs`, **File**: `tests/WatchEngine.Tests/Synthesis/DrawThingsImageSynthesisClientTests.cs`
> **Pattern**: Bound test process waits and keep helper scripts inside the temp directory
> **Why**: Busy-spin polling and shared helper paths burn CPU, race parallel runs, and leak files
> **Source**: `review 2026-12-25T16:44:49Z`, occurrence 1 of 3

### Captured: Anchor timestamp header stamps to the header line (1/3): score pending
> **Key**: `anchor-timestamp-header-stamps-to-the-header-line`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Anchor timestamp header stamps to the header line
> **Why**: A whole-file regex rewrites the header pattern inside plan and lode prose that documents the shape; tools/plan-gate/TaskMutations.cs, tools/plan-tools/RoadmapItemCommand.cs, scripts/internal/pug-plan-stamp.nu, and scripts/lode-ts.nu share it, and scripts/ts.nu now anchors to full header lines
> **Source**: `review 2026-12-27T15:47:15Z`, occurrence 1 of 3

### Captured: Plan gate script checker regex must anchor repo-root paths (1/3): score pending
> **Key**: `plan-gate-script-checker-regex-must-anchor-repo-root-paths`
> **Class**: `correctness`, **Lang**: `cs`, **File**: `(none)`
> **Pattern**: Plan gate script checker regex must anchor repo-root paths
> **Why**: An unanchored rules/ pattern matches nested paths such as src/.../rules/...
> **Source**: `review 2026-12-27T21:59:41Z`, occurrence 1 of 3
