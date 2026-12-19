# Web Article Sweep 2026-12-19
*Updated: 2026-12-19T17:39:42Z*

Read of fifteen articles about .NET performance, security, and reliability.
Every article has a date from 2025-01-28 to 2026-11-24.
The sweep does not repeat the twenty sources in the 2026-12-18 sweep.
Each shape was checked against the shipped rules and the installed rule sets.
The sweep found eight shapes. All eight are implemented in source:
E128415 to E128420, the E128015 fix correction, and the E128255 widening.
The package version is 3.39.0.

## Sources

| #  | Article | Author | Date | Focus |
|----|---------|--------|------|-------|
| 1  | [Performance Improvements in .NET 11](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-11/) | Stephen Toub | 2026-09-15 | Performance |
| 2  | [.NET 10 Networking Improvements](https://devblogs.microsoft.com/dotnet/dotnet-10-networking-improvements/) | .NET Team | 2025-12-08 | Performance |
| 3  | [.NET 9 Networking Improvements](https://devblogs.microsoft.com/dotnet/dotnet-9-networking-improvements/) | .NET Team | 2025-02-06 | Performance |
| 4  | [Improving C# Memory Safety](https://devblogs.microsoft.com/dotnet/improving-csharp-memory-safety/) | Richard Lander | 2026-05-21 | Security |
| 5  | [Process API Improvements in .NET 11](https://devblogs.microsoft.com/dotnet/process-api-improvements-in-dotnet-11/) | Adam Sitnik | 2026-05-13 | Reliability |
| 6  | [Preparing for the .NET 10 GC (DATAS)](https://devblogs.microsoft.com/dotnet/preparing-for-dotnet-10-gc/) | Maoni | 2025-10-08 | Performance |
| 7  | [High-Performance Distributed Caching with .NET and Postgres on Azure](https://devblogs.microsoft.com/dotnet/high-performance-distributed-caching-dotnet-postgres-azure/) | Jared Meade | 2026-04-28 | Performance |
| 8  | [Invariant culture string interpolation with InterpolatedStringHandler](https://andrewlock.net/invariant-culture-string-interpolation-with-interpolatedstringhandler/) | Andrew Lock | 2026-11-24 | Correctness |
| 9  | [Understanding Lazy thread safety modes](https://andrewlock.net/understanding-lazy-thread-safety-modes/) | Andrew Lock | 2026-11-03 | Reliability |
| 10 | [Avoiding ToString allocations with StringBuilder.MoveChunks](https://andrewlock.net/exploring-the-dotnet-11-preview-3-avoiding-tostring-allocations-with-stringbuilder-movechunks/) | Andrew Lock | 2026-06-23 | Performance |
| 11 | [Automatic CSRF protection based on Fetch Metadata headers](https://andrewlock.net/exploring-the-dotnet-11-preview-6-automatic-csrf-protection-based-on-fetch-metadata-http-headers/) | Andrew Lock | 2026-08-04 | Security |
| 12 | [Removing byte array allocations using ReadOnlySpan](https://andrewlock.net/removingbyte-array-allocations-in-dotnet-framework-using-readonlyspan-t/) | Andrew Lock | 2026-04-21 | Performance |
| 13 | [Serializing unions and closed class hierarchies with System.Text.Json](https://andrewlock.net/exploring-the-dotnet-11-preview-7-the-pain-of-serializing-unions-and-closed-class-hierarchies-with-system-text-json/) | Andrew Lock | 2026-09-01 | Correctness |
| 14 | [Finalizers are trickier than you might think Part 2](https://sergeyteplyakov.github.io/Blog/2025/03/27/Finalizers_are_tricker_than_you_might_think_p2.html) | Sergey Teplyakov | 2025-03-27 | Reliability |
| 15 | [The Dangers of Async Void](https://sergeyteplyakov.github.io/Blog/csharp/2025/01/28/The_Dangers_Of_Async_Void.html) | Sergey Teplyakov | 2025-01-28 | Reliability |

## Method

1. List every source level shape that an article measures or recommends.
2. Compare each shape with the shipped rules in the analyzer README.
3. Compare each shape with [catalog.md](catalog.md) and [skipped-decisions.md](skipped-decisions.md).
4. Score each open shape on the register rubric.
5. The rubric is frequency 0 to 2, coverage gap 0 to 1, expressibility 0 to 1, and value 0 to 1.
6. Search this repository for local hits for each candidate pattern.

The web search service returned a payment error in this session.
The sweep read article feeds and the WordPress API for the .NET blog instead.
A direct fetch verified each source date and link.

## Implemented Shapes

| # | Pattern | Score | Result | Source |
|---|---------|-------|--------|--------|
| 1 | Snapshot a StringBuilder with `ToString` and then `Clear` | 4/5 | E128415 with a fix | 10 |
| 2 | E128015 fix drops the format provider argument | 4/5 | E128015 fix correction | 8 |
| 3 | IP address validated with `TryParse` and a discarded result | 4/5 | E128416 with a fix | 2 |
| 4 | Hand written common prefix loop over two spans or strings | 4/5 | E128417 with a fix | 1 |
| 5 | Hand written range or whitespace search loop | 4/5 | E128418 with a fix | 1 |
| 6 | Per element `Math` call loop for a TensorPrimitives member | 3/5 | E128255 widening with a fix | 1 |
| 7 | Closed hierarchy serialized without `InferClosedTypePolymorphism` | 3/5 | E128419 with a fix | 13 |
| 8 | `HybridCache.GetOrCreateAsync` with no options argument | 3/5 | E128420, no fix | 7 |

## Implementation Notes

- **1. StringBuilder snapshot and clear.** Detection: a local snapshot built as `new StringBuilder(source.ToString())`. A later `source.Clear()` call clears the same source, and no statement between them uses the source. Fix: rewrite the declaration to `StringBuilder.MoveChunks(source)` and remove the clear. The fix applies only when the compilation declares `MoveChunks`. The Roslyn `SourceText.From(StringBuilder)` path motivated the API. Zero local hits in `src/` and `tests/` before the change.
- **2. E128015 provider loss.** The analyzer reports `string.Format(provider, format, args)` at the provider overload. The code fix builds `string.Create(provider, $"...")` when the provider overload binds, so the provider argument survives the rewrite. Two local call sites use `string.Format(CultureInfo.InvariantCulture, ...)` in `MutableCollectionExposureAnalyzer`. The fix covers a constant format string and declines an unmatched brace through the existing interpolation builder.
- **3. IP address validation.** Detection: `IPAddress.TryParse(text, out _)` or `IPAddress.TryParseUtf8(bytes, out _)` with a discarded result in a boolean context. Fix: rewrite to `IPAddress.IsValid(text)` or `IPAddress.IsValidUtf8(bytes)`. The fix applies only when the compilation declares the matching `IsValid` member. Note: the net10 test reference assemblies lack `TryParseUtf8`, so the tests cover the `TryParse` form. Zero local hits. The `IpAddressIsValid` fixer guard is allowlisted as defensive because the analyzer registers only where `IsValid` exists.
- **4. Common prefix loop.** Detection: a `while` loop with exactly three conjuncts. The conjuncts bound an index by both input lengths and compare both elements at that index. The body holds one increment over a string, array, `Span<T>`, or `ReadOnlySpan<T>`. Fix: rewrite to `MemoryExtensions.CommonPrefixLength(left, right)` and add the `System` using when missing. Gate the fix on the declared method. Zero local hits. The `CommonPrefixLengthLoop` fixer guard is allowlisted as defensive because the net10 references declare `CommonPrefixLength`.
- **5. Range and whitespace search loop.** Detection: an indexed `for` loop followed by `return -1`. Its single `if` returns the index when the element is non whitespace or falls in a character range such as a digit range. Fix: rewrite to `IndexOfAnyInRange(low, high)` or `IndexOfAnyExceptWhiteSpace()` over the receiver, with `.AsSpan()` for a string or array. The fix applies only when the compilation declares the matching search method. Zero local hits.
- **6. TensorPrimitives unary widening.** Detection: a per element loop that assigns `Math.Sin`, `MathF.Asin`, `Math.Round`, or a sibling unary `Math` or `MathF` call into a destination span. The fix widens E128255 to the matching `TensorPrimitives` member and reuses the array only guard from E128255. `Math.Round` maps one argument to the two argument `Round`, two arguments to `Round(source, digits, MidpointRounding.ToEven, destination)`, and three arguments to the explicit mode call. The .NET 11 article benchmarks `Asin`, `BitIncrement`, and `Round`.
- **7. Closed hierarchy JSON inference.** Detection: a generic `JsonSerializer.Serialize`, `Deserialize`, `SerializeAsync`, or `DeserializeAsync` call. The type argument is a `closed` type, and the options do not set `InferClosedTypePolymorphism` to `true`. Derived members then drop from the payload with no error. Fix: when the call has no options argument, insert `options: new JsonSerializerOptions { InferClosedTypePolymorphism = true }`. When the options argument is an object creation, add the assignment or flip a `false` literal to `true`. A variable options argument keeps the report and offers no fix. The fix applies only when the compilation declares the property.
- **8. HybridCache without options.** Detection: a `HybridCache.GetOrCreateAsync` call with no argument bound to a parameter whose type is `HybridCacheEntryOptions` or whose name is `options`. The entry then uses the cache default expiration policy. No fix applies, because the expiration value is a caller decision. Source 7 sets `LocalCacheExpiration` and `Expiration` explicitly. Zero local hits outside a stub in one test.

## Owned And Declined Shapes

| Shape | Owner or reason | Disposition |
|-------|-----------------|-------------|
| `Task.WhenAny(task, Task.Delay(timeout))` timeout race | CA2027 in the .NET 11 SDK analyzers | Owned by the installed set |
| `Lazy<T>` field with `LazyThreadSafetyMode.None` | E128194 with a code fix | Owned |
| `async void` method and hidden `async void` lambda | E128007, E128309, and E128310 | Owned |
| Static readonly array field | E128061 | Owned |
| Hand rolled process capture with `ReadToEnd` before wait | E128223 | Owned by source 5 |
| MVC action with no antiforgery validation | E128242 | Owned |
| Fetch Metadata CSRF opt out on a minimal API endpoint | The app owns the auth policy | Declined, score 2 |
| Finalizer class with a raw `IntPtr` handle field | SafeHandle migration is a large rewrite and `KeepAlive` detection has false positives | Declined, score 2 |
| Unsafe obligation and safety documentation model | Proposal for a future C# version with no shipped API | Declined |
| GC tuning for DATAS | Configuration and environment switches with no source shape | Declined |
| `Slice(start, span.Length - start)` | Trivial rewrite with negligible value | Declined, score 2 |
| Manual Base64 line break insertion | Detection needs a string insert loop proof | Declined, score 2 |
| `AsnReader` replaced by `ValueAsnReader` | Ref struct rewrite changes method signatures | Declined |
| Hand rolled left join over `GroupJoin` | Declined on 2026-11-13 in the skipped decisions | Declined, recheck on .NET 11 adoption |
| Manual server sent events writer loop | `SseFormatter.WriteAsync` rewrite changes the write contract | Declined, score 2 |
| Sealed server certificate validation callback | E128266 owns the certificate bypass shape | Owned |

## Related

- [index.md](index.md): open register
- [catalog.md](catalog.md): settled rule table
- [web-article-sweep-2026-12-18.md](web-article-sweep-2026-12-18.md): prior sweep with shipped rules
- [skipped-decisions.md](skipped-decisions.md): declined shapes and reasons
