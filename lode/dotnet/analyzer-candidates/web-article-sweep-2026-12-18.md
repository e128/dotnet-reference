# Web Article Sweep 2026-12-18
*Updated: 2026-12-18T18:16:05Z*

Read of twenty articles about high-performance C#, .NET security, and .NET
reliability. The sweep extracts every source-level shape and compares it with the
shipped E128 rules and the installed rule sets.

## Sources

| #  | Article | Author | Date | Focus |
|----|---------|--------|------|-------|
| 1  | [Performance Improvements in .NET 10](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10/) | Stephen Toub | 2025-09-10 | Performance |
| 2  | [Optimizing memory usage with modern .NET features](https://mijailovic.net/2025/04/10/memory-optimizations/) | Nemanja Mijailovic | 2025-04-10 | Performance |
| 3  | [High-performance string formatting in .NET](https://mijailovic.net/2025/05/14/high-performance-strings/) | Nemanja Mijailovic | 2025-05-14 | Performance |
| 4  | [Finding and optimizing code performance issues in C#](https://guillaume.techene.net/en/2025/03/finding-and-optimizing-code-performance-in-csharp/) | Guillaume Téchené | 2025-03-14 | Performance |
| 5  | [Memory Management Masterclass in .NET](https://developersvoice.com/blog/dotnet/c-sharp-high-performance-memory-management/) | developersvoice | 2025-11-12 | Performance |
| 6  | [Logging in .NET](https://gingter.org/2025/11/21/best-practices-logging-dotnet/) | Sebastian Gingter | 2025-11-21 | Reliability | <!-- prose-lint-exempt: article URL -->
| 7  | [System.Text.Json vs Newtonsoft.Json in .NET 10](https://jkrussell.dev/blog/system-text-json-vs-newtonsoft-json-benchmark/) | John Russell | 2025-09-16 | Performance |
| 8  | [Creating a pooled dependency injection lifetime](https://andrewlock.net/creating-a-pooled-dependency-injection-lifetime/) | Andrew Lock | 2025-04-29 | Reliability |
| 9  | [Going beyond singleton, scoped, and transient lifetimes](https://andrewlock.net/going-beyond-singleton-scoped-and-transient-lifetimes/) | Andrew Lock | 2025-04-22 | Reliability |
| 10 | [Multithreaded Work Synchronization in C#/.NET Part 2](https://jit.team/multithreaded-work-synchronization-in-c-net-part-2/) | Jit Team | 2025-02-17 | Performance |
| 11 | [A Critical Look at Cancellation Management in .NET Applications](https://dev.to/ben-witt/a-critical-look-at-cancellation-management-in-net-applications-1kfg) | Ben Witt | 2025-01-29 | Reliability |
| 12 | [Timers, Finalizers and Memory Leaks](https://sergeyteplyakov.github.io/Blog/production_investigations/2025/01/06/Timers_Finalizers_And_Memory_Leaks.html) | Sergey Teplyakov | 2025-01-06 | Reliability |
| 13 | [Finalizers are trickier than you might think Part 1](https://sergeyteplyakov.github.io/Blog/production_investigations/2025/02/26/Finalizers_are_tricker_than_you_might_think_p1.html) | Sergey Teplyakov | 2025-02-26 | Reliability |
| 14 | [OWASP DotNet Security Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/DotNet_Security_Cheat_Sheet.html) | OWASP | Current | Security |
| 15 | [How to Secure Your C# Applications](https://dev.to/shahed1bd/how-to-secure-your-c-applications-best-practices-code-examples-mc2) | shahed1bd | 2025-09-25 | Security | <!-- prose-lint-exempt: article URL -->
| 16 | [Building a Resilient .NET API with Polly](https://gsantana.dev/en-us/blog/resilient-dotnet-api-polly/) | gsantana | 2025-12-20 | Reliability |
| 17 | [Reducing GC Pressure in .NET with ArrayPool and Span](https://matthewedmondson.com/blog/reducing-gc-pressure-in-dotnet-with-arraypool-and-span/) | Matt Edmondson | 2025-09-15 | Performance |
| 18 | [Circuit Breaker Policy Fine-tuning](https://devblogs.microsoft.com/dotnet/circuit-breaker-policy-finetuning-best-practice/) | Xin Lyu | 2025-05-27 | Reliability | <!-- prose-lint-exempt: article URL -->
| 19 | [String Interpolation and Performance in C#](https://the-runtime.dev/articles/string-interpolation-performance/) | the-runtime.dev | 2025-06-16 | Performance |
| 20 | [async2](https://uspenskiy.tech/blog/002-async2/) | Stepan Uspenskiy | 2025-07-21 | Reliability |

## Method

1. List every source-level shape that an article measures or recommends.
2. Compare each shape with the shipped rules in `src/E128.Analyzers/README.md`,
   with [catalog.md](catalog.md), and with the installed packages.
3. The installed set includes CA, IDE, Meziantou, Roslynator, Sonar, SharpSource,
   CancelCop, HttpClient.Resilience.Analyzers, PerformanceSharp, SecuritySharp,
   Meridian, and ZeroAlloc.
4. Score each open shape on the register rubric: frequency 0 to 2, coverage gap
   0 to 1, expressibility 0 to 1, and value 0 to 1.
5. Put the open rows in [index.md](index.md). Keep the details below.

The sweep found 22 open candidates. Fourteen carry a code fix shape. Four are
widenings of shipped rules.

## Open Candidates

| #  | Pattern | Score | Code fix | Source |
|----|---------|-------|----------|--------|
| 1  | Random-key `OrderBy` used as a shuffle | 4/5 | Rewrite to `Shuffle()` | 1 |
| 2  | Per-element random loop builds an array or string | 3/5 | Rewrite to `GetItems` | 1 |
| 3  | Loop-invariant interpolation in an enumerable predicate | 4/5 | Hoist before the call | 4 |
| 4  | Collection initializer has no capacity for a known count | 4/5 | Add the capacity argument | 2 |
| 5  | Hex string from `Concat` over `ToString("x2")` | 3/5 | Rewrite to `Convert.ToHexString*` | 2 |
| 6  | JSON payload read as a string before deserialize | 4/5 | Stream or HTTP JSON API | 2, 7 |
| 7  | `JsonElement` parsed through a document or serializer | 3/5 | Rewrite to `JsonElement.Parse` | 1 |
| 8  | `lock` wraps only a concurrent collection call | 4/5 | Remove the lock | 10 |
| 9  | `PasswordSignInAsync` passes `lockoutOnFailure: false` | 4/5 | Change to `true` | 14 |
| 10 | `TensorPrimitives` loop for a .NET 10 primitive | 4/5 | Widen E128135 and E128255 | 1 |
| 11 | `Tensor<T>` arithmetic reassignment inside a loop | 3/5 | Use the compound operator | 1 |
| 12 | Pinned `GCHandle` without a typed handle | 3/5 | Rewrite to `PinnedGCHandle<T>` | 1 |
| 13 | Manual `ConcurrentDictionary` retry loop | 3/5 | Use `AddOrUpdate` or `GetOrAdd` | 10 |
| 14 | `MemoryPool<byte>` owner disposed without zeroing | 3/5 | Widen E128110 and insert zero | 5 |
| 15 | Parallel body mutates a non-concurrent collection | 4/5 | No fix | 10 |
| 16 | Chaos strategy added with no guard | 4/5 | No fix | 16 |
| 17 | Custom type in interpolation lacks `ISpanFormattable` | 3/5 | No fix | 3, 19 |
| 18 | Unbounded `BlockingCollection<T>` | 3/5 | No fix | 5 |
| 19 | `ReadOnlySequence<T>` copied with `ToArray()` | 3/5 | No fix | 5 |
| 20 | Retry `ShouldHandle` covers a non-transient outcome | 3/5 | No fix | 16 |
| 21 | `HttpClient.Timeout` is at or below the pipeline timeout | 3/5 | No fix | 16 |
| 22 | `HttpClient.GetStringAsync` has no size bound | 3/5 | No fix | 7 |

## Candidate Notes

- **1. Random key sort as shuffle.** Detection: `OrderBy` or `OrderByDescending`
  with a key selector that calls `Random.Next*`, `Random.Shared.Next*`, or
  `Guid.NewGuid` and reads no element member. Fix: rewrite
  `items.OrderBy(_ => Random.Shared.Next())` to `items.Shuffle()`. Gate the rule
  on the declared `Enumerable.Shuffle`. A seeded `Random` keeps the report and
  declines the fix.
- **2. Per-element random fill.** Detection: a loop that writes one element per
  iteration from a random call with a constant choices length, such as
  `chars[i] = alphabet[rng.Next(alphabet.Length)]`. Fix: rewrite to
  `rng.GetItems(chars, alphabet)` or
  `RandomNumberGenerator.GetItems<char>(alphabet, n)`. Gate on the declaration.
- **3. Loop-invariant interpolation in a predicate.** Detection: an interpolated
  string or concatenation in a lambda that an `Enumerable` method receives, where
  no hole reads the lambda parameter. Example:
  `FirstOrDefault(t => $"key.{name}".Equals(t.Key, cmp))`. Fix: hoist the string
  into a local before the call. Decline an expression tree and a hole with a side
  effect.
- **4. Collection initializer capacity.** Detection: a `List<T>`,
  `Dictionary<K, V>`, `HashSet<T>`, `Queue<T>`, or `Stack<T>` initializer with at
  least four elements and the default constructor. Fix: insert the element count
  as the constructor argument, for example
  `new Dictionary<string, int>(8) { ["a"] = 1, ["b"] = 2 }`. Exclude a collection
  expression, a custom collection type, and an existing capacity or comparer.
- **5. Hex string from LINQ or concat.** Detection: `string.Concat` over a
  `Select` of `ToString("x2")` or `ToString("X2")` on bytes. The lowercase form
  maps to `Convert.ToHexStringLower`. The uppercase form maps to
  `Convert.ToHexString`. Avoid the empty-separator `string.Join` form, because
  PSH1215 owns that syntax and its fix leaves the hex conversion. Fix: rewrite to
  the matching `Convert.ToHexString*` call.
- **6. JSON payload read as a string.** Detection: a `JsonSerializer.Deserialize`
  call on `File.ReadAllText(path)`, `await File.ReadAllTextAsync(path)`, or
  `await httpClient.GetStringAsync(url)`. The rule stays out of
  `HttpContent.ReadAsStringAsync`, because E128227 reports that read. Fix: use a
  stream overload for the file form and `GetFromJsonAsync<T>` for the HTTP form.
- **7. JsonElement via document or serializer.** Detection:
  `JsonSerializer.Deserialize<JsonElement>(json)` or
  `using var doc = JsonDocument.Parse(json); return doc.RootElement.Clone();`
  with no behavior-changing options. Fix: rewrite to `JsonElement.Parse(json)`.
  Gate on the declared method. E128041 and CA2026 own the escaped `RootElement`
  defect.
- **8. Lock around a concurrent collection.** Detection: a `lock` statement whose
  body calls only members of a `System.Collections.Concurrent` collection. Fix:
  remove the `lock` statement and keep its body. Decline when the body touches
  another shared field or when several calls depend on combined atomicity.
- **9. Identity password lockout disabled.** Detection: a `PasswordSignInAsync`
  or `CheckPasswordSignInAsync` call on `SignInManager<T>` with a literal `false`
  for `lockoutOnFailure`. Fix: change the literal to `true`. A variable argument
  keeps the report and declines the fix.
- **10. TensorPrimitives widening.** Detection: widen E128135 and E128255 to
  `Clamp`, `SoftMax`, `Average`, `StdDev`, `DivRem`, `LeadingZeroCount`,
  `ConvertTruncating`, `Decrement`, `Increment`, `Remainder`, `Divide`, `IsNaN`,
  and `IsPow2`. Fix: reuse the existing fix pattern and gate on the declaration.
- **11. Tensor arithmetic in a loop.** Detection: `t = t + u` or `t = t * u`
  inside a loop where `t` is a `Tensor<T>`. Fix: rewrite to `t += u` or
  `t *= u`. The compound operator mutates in place and removes the temporary.
- **12. Pinned GCHandle.** Detection: a local from
  `GCHandle.Alloc(obj, GCHandleType.Pinned)` with `AddrOfPinnedObject()` and
  `Free()` in the same method. Fix: rewrite to
  `using var handle = new PinnedGCHandle<T>(obj)`. Arrays and strings use
  `GCHandleExtensions.GetAddressOfArrayData` or `GetAddressOfStringData`. Other
  types use `GetAddressOfObjectData`. Decline an escaping handle and a `Target`
  read. E128189 owns a missing `Free`.
- **13. Manual ConcurrentDictionary retry loop.** Detection: a `while (true)`
  loop that calls `TryGetValue` with `TryUpdate` or `TryAdd` on one
  `ConcurrentDictionary`. Fix: rewrite to `AddOrUpdate` or `GetOrAdd` when the
  update has no side effect. Decline when the lambda captures a per-call
  argument, because E128408 owns that shape.
- **14. MemoryPool owner zeroing.** Detection: widen E128110 to an
  `IMemoryOwner<byte>` from `MemoryPool<byte>` that is disposed without a
  `CryptographicOperations.ZeroMemory` pass over `owner.Memory.Span`. Fix: insert
  the zero call before an explicit `Dispose()`. For a `using` scope, convert to
  `try` and `finally`, then zero before the implicit dispose. Decline a non-byte
  owner and an unknown source.
- **15. Parallel body collection mutation.** Detection: a lambda for
  `Parallel.For`, `Parallel.ForEach`, `Parallel.ForEachAsync`, `Parallel.Invoke`,
  or `AsParallel` calls a mutator on a captured `List<T>`, `Dictionary<K, V>`,
  `HashSet<T>`, `Queue<T>`, or `Stack<T>`. Ignore a `lock` body and a local
  collection. No fix, because a concurrent collection changes contracts. E128233
  and E128234 own other parallel shapes.
- **16. Unguarded chaos strategy.** Detection: `AddChaosLatency`,
  `AddChaosOutcome`, or `AddChaosInjection` outside a conditional, environment, or
  configuration guard. No fix, because the guard policy belongs to the app.
- **17. Missing ISpanFormattable.** Detection: a type that overrides
  `ToString()`, lacks `ISpanFormattable` and `IUtf8SpanFormattable`, and appears
  as an interpolation hole. No fix, because `TryFormat` needs type-specific code.
  The reference implementation is in Source 3.
- **18. Unbounded BlockingCollection.** Detection: widen E128216 to
  `new BlockingCollection<T>()` and to the inner-collection constructor with no
  capacity. No fix, because capacity is a caller decision.
- **19. ReadOnlySequence copied to array.** Detection: `sequence.ToArray()` on a
  `ReadOnlySequence<T>`, including `encoding.GetString(sequence.ToArray())`. No
  fix at first, because the rewrite needs a segmented path or `SequenceReader<T>`.
- **20. Retry predicate covers non-transient outcomes.** Detection: a
  `RetryStrategyOptions` or `HttpRetryStrategyOptions` `ShouldHandle` predicate
  that handles `Exception`, `BrokenCircuitException`, `OperationCanceledException`,
  or result status 400, 401, 403, 404, or 501. No fix, because the policy depends
  on the endpoint. HCR041 and HCR043 own unsafe-method retry.
- **21. HttpClient timeout at or below pipeline timeout.** Detection: one
  `AddHttpClient` chain with explicit constants for `HttpClient.Timeout` and
  `TotalRequestTimeout.Timeout`, or a custom `AddTimeout`, where the client
  timeout is not greater. No fix, because either value needs a latency budget.
- **22. HttpClient GetStringAsync size bound.** Detection: widen E128227 to
  `HttpClient.GetStringAsync` and `HttpClient.GetByteArrayAsync`. E128227 owns
  the `HttpContent.ReadAsStringAsync` and `ReadAsByteArrayAsync` forms. No fix at
  first, because the bound needs a response-level rewrite.

## Owned And Declined Shapes

| Shape | Owner | Disposition |
|-------|-------|-------------|
| `string.Format` to interpolation | E128015 | Owned, fix exists |
| Case-converted comparison | CA1862, E128132 | Owned |
| `BitConverter` hex chain | CA1872, PSH1224 | Owned, LINQ form stays open as candidate 5 |
| Small stackalloc buffer | E128341, E128109 | Owned |
| StringBuilder pool and capacity | E128081, E128215 | Owned |
| Large temporary array and LOH | E128345 | Owned |
| ArrayPool zero, leak, and use after return | E128110, E128270, E128111, E128070 | Owned |
| ArrayPool return outside `finally` | E128110 | Owned, the fix declines |
| Read-only MemoryStream wrap | E128224 | Owned |
| Span fill, copy, and TensorPrimitives loops | E128140, E128135, E128255 | Owned, candidate 10 widens two |
| Split and ToCharArray | E128231, E128170, E128212 | Owned |
| SearchValues, u8, and UTF-8 parse | E128102, E128124, E128141, E128131 | Owned |
| Frozen lookup and alternate lookup | E128027, E128133 | Owned |
| Logging guard, template, and sensitive data | E128122, E128166, E128256, E128387, E128396, CA1848, CA2017, CA2253, CA2254, CA1873 | Owned |
| ConcurrentDictionary lookup and factory | E128408, E128208, E128331, PSH1305 | Owned |
| Timer, TimeProvider, and Delay token | E128337, E128211 | Owned |
| CancellationTokenSource disposal and unused token | CC014, CC016, CC033, CA2000, E128286 | Owned |
| Cancellation catch, forwarding, and blocking | E128039, E128051, E128100, E128330, E128008, E128302, E128312, E128386, CA2016, MA0040 | Owned |
| Finalizer and dispose contract | E128357, E128291, E128388 to E128392 | Owned |
| Boxed object cast | PSH1015 | Owned, general boxing declined |
| Collection copy in a property getter | PSH1017 | Owned |
| JsonSerializerOptions per call | CA1869, E128196, PSH1416 | Owned |
| RootElement escape | E128041, CA2026 | Owned |
| Regex answer and timeout rules | CA1874, CA1875, E128123, E128264 to E128268, E128013, E128014 | Owned |
| Stopwatch and wall-clock time | E128398, PSH1408 | Owned |
| Argument throw helpers | PSH1409 | Owned |
| Duplicate resilience handler | HCR040 | Owned |
| Unsafe HTTP retry and hedging | HCR041, HCR042, HCR043 | Owned |
| Per-request resilience pipeline | HCR082 | Owned |
| Empty-separator `string.Join` | PSH1215 | Owned |
| `GetHashCode` after case conversion | MA0021, CA1862 | Partially owned, declined |
| DI lifetime defects | E128154, E128031, E128034, E128103 | Owned |
| Security policy values | none | Declined, policy depends on the app |
| Direct `KeyDerivation.Pbkdf2` use | E128145, SES1003 | Declined, strong PBKDF2 is valid |
| MVC `Html.Raw` | SES1701 for Blazor | Declined, Razor analysis is unreliable |
| ConcurrentQueue count or clear in a hot path | none | Declined, no static hot-path boundary |
| Regex canonical simplification | E128264 to E128268 | Declined, the ReDoS rules own the risk |
| `JsonNode` instead of read-only `JsonDocument` | none | Declined, broad dataflow and different behavior |
| Non-generic `ILogger` injection | none | Declined, weak defect signal |
| Self-rooting Task.Delay timer | none | Declined, no reliable static shape |
| Pooled DI sample types | none | Declined, the types are sample-specific |

## Related

- [index.md](index.md): open register
- [catalog.md](catalog.md): settled rule table
- [skipped-decisions.md](skipped-decisions.md): declined shapes and reasons
- [rule-details-performance-hot-path.md](../analyzers/rule-details-performance-hot-path.md): performance rule shapes
- [pooled-buffer-rules.md](../analyzers/pooled-buffer-rules.md): E128109, E128110, E128111, E128270
