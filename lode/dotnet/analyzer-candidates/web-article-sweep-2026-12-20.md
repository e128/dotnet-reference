# Web Article Sweep 2026-12-20
*Updated: 2026-12-20T11:36:06Z*

Read of twenty-one articles about C# and .NET performance, reliability, and security.
Every article has a date in 2026 from 2026-02-14 to 2026-12-18.
The sweep does not repeat the sources in the 2026-12-18 and 2026-12-19 sweeps.
Each shape was checked against the shipped rules, the installed rule sets, and a net11.0 probe.
The sweep found six open candidates.

## Sources

| #  | Article | Author | Date | Focus |
|----|---------|--------|------|-------|
| 1  | [Discriminated unions in C# 15: the union keyword in .NET 11](https://blog.maartenballiauw.be/posts/2026-06-16-discriminated-unions-in-csharp-for-real-this-time/) | Maarten Balliauw | 2026-06-16 | Language, preview |
| 2  | [What is new in ASP.NET Core authentication in .NET 11](https://nestenius.se/net/whats-new-in-asp-net-core-authentication-in-net-11/) | Tore Nestenius | 2026-10-25 | Security, reliability |
| 3  | [Explore new features available in C# 15 preview](https://devblogs.microsoft.com/dotnet/explore-csharp-15/) | Bill Wagner | 2026-08-24 | Language, preview |
| 4  | [Routing and Failover for Microsoft.Extensions.AI](https://devblogs.microsoft.com/dotnet/routing-and-failover-for-microsoft-extensions-ai/) | Joshua Yue | 2026-08-13 | Reliability, performance |
| 5  | [Exploring .NET 11 Preview 1 Runtime Async](https://laurentkempe.com/2026/02/14/exploring-net-11-preview-1-runtime-async-a-dive-into-the-future-of-async-in-net/) | Laurent Kempé | 2026-02-14 | Runtime, preview |
| 6  | [When SearchValues<T> Actually Pays Off](https://dev.to/ssukhpinder/when-searchvalues-actually-pays-off-310l) | Sukhpinder Singh | 2026-07-25 | Performance |
| 7  | [The WhenAny Drain Loop Can Finally Retire](https://dev.to/ssukhpinder/the-whenany-drain-loop-can-finally-retire-144c) | Sukhpinder Singh | 2026-07-28 | Performance, reliability |
| 8  | [One Unbounded Channel, 188 MB of Regret](https://dev.to/ssukhpinder/one-unbounded-channel-188-mb-of-regret-598f) | Sukhpinder Singh | 2026-07-27 | Reliability, performance |
| 9  | [High-Performance .NET: Reducing Garbage Collector Overhead by Cutting Allocations](https://dev.to/alexey_popov/high-performance-net-reducing-garbage-collector-overhead-by-cutting-allocations-295l) | Alexey Popov | 2026-09-16 | Performance |
| 10 | [7.8 MB of Keys I Allocated Just to Throw Away](https://dev.to/ssukhpinder/78-mb-of-keys-i-allocated-just-to-throw-away-50mn) | Sukhpinder Singh | 2026-08-04 | Performance |
| 11 | [I Hashed Every Word Twice to Count It Once](https://dev.to/ssukhpinder/i-hashed-every-word-twice-to-count-it-once-1mg9) | Sukhpinder Singh | 2026-08-04 | Performance |
| 12 | [Your JSON Array Was Streaming All Along](https://dev.to/ssukhpinder/your-json-array-was-streaming-all-along-162j) | Sukhpinder Singh | 2026-07-26 | Performance |
| 13 | [Your Request Timeout Is a Polite Suggestion](https://dev.to/ssukhpinder/your-request-timeout-is-a-polite-suggestion-3c6c) | Sukhpinder Singh | 2026-07-27 | Reliability |
| 14 | [One Task.Run Quietly Killed the BackgroundService Startup Footgun](https://dev.to/ssukhpinder/one-taskrun-quietly-killed-the-backgroundservice-startup-footgun-4b70) | Sukhpinder Singh | 2026-07-26 | Reliability |
| 15 | [My /robots.txt Was Paying Full Pipeline Price](https://dev.to/ssukhpinder/my-robotstxt-was-paying-full-pipeline-price-1f5) | Sukhpinder Singh | 2026-10-25 | Performance |
| 16 | [My Output Cache Served the Wrong Price for an Afternoon](https://dev.to/ssukhpinder/my-output-cache-served-the-wrong-price-for-an-afternoon-4ge8) | Sukhpinder Singh | 2026-12-18 | Reliability |
| 17 | [Behind Cloudflare and nginx, All My Users Had the Same IP](https://dev.to/mrviduus/behind-cloudflare-and-nginx-all-my-users-had-the-same-ip-3hae) | Vasyl | 2026-10-06 | Security |
| 18 | [ASP.NET Core Authentication and Authorization Explained](https://dev.to/chethanramaswamy/aspnet-core-authentication-authorization-explained-what-to-use-when-and-how-to-ship-it-safely-fo2) | Chethan Ramaswamy | 2026-11-02 | Security |
| 19 | [JPEG header, PHP payload: why I built UploadGuard for ASP.NET Core uploads](https://dev.to/granttotinov/jpeg-header-php-payload-why-i-built-uploadguard-for-aspnet-core-uploads-445d) | Grant Totinov | 2026-11-15 | Security |
| 20 | [The pitfalls of configuring OpenIddict from scratch: what can go wrong](https://dev.to/_stefano_pinato/the-pitfalls-of-configuring-openiddict-from-scratch-what-can-go-wrong-11d5) | Stefano Pinato | 2026-07-22 | Security |
| 21 | [10 ASP.NET Core API Performance Mistakes That Hurt Scalability](https://dev.to/alinabi19/10-aspnet-core-api-performance-mistakes-that-hurt-scalability-5h04) | alinabi19 | 2026-03-11 | Performance |

## Method

1. List every source-level shape that an article measures or recommends.
2. Compare each shape with the analyzer README, catalog, and skipped decisions.
3. Check the installed SDK, ASP.NET Core, third-party, and E128 rules. Include disabled rules.
4. Score each open shape on the register rubric.
5. Search this repository for local hits.

The WebSearch service returned a fault in this session.
DuckDuckGo, Google, Mojeek, and Brave fetches failed with verification checks or HTTP errors.
Discovery used the HN Algolia API, the dev.to API, and the .NET blog WordPress API.
Each article was fetched directly.
The probe uses `net11.0`, SDK 11.0.101, and `Microsoft.NET.Sdk.Web`.
The probe sets `AnalysisLevel=latest-all` and `EnforceCodeStyleInBuild=true`.
The probe includes every installed analyzer package and the local E128 analyzer projects.
The probe produced zero compiler errors.
The fixed shapes compile on `net11.0`: `Task.WhenEach`, `CollectionsMarshal.GetValueRefOrAddDefault`, `GetAlternateLookup<ReadOnlySpan<char>>`, and `ISpanDataProtector.Protect`.
`MA0080` requires `.WithCancellation(...)` on the `await foreach` form.
Measured claims belong to the source article. Other claims are recommendations.

## Open Candidates

| #  | Pattern | Score | Code fix | Sources |
|----|---------|-------|----------|---------|
| 1 | `Task.WhenAny` drain loop over a mutable list | 3/5 | Rewrite to `Task.WhenEach` | 7 |
| 2 | `Dictionary.TryGetValue` then indexer write | 3/5 | Rewrite to `CollectionsMarshal.GetValueRefOrAddDefault` | 11 |
| 3 | Documented ASP.NET Core middleware order violation | 3/5 | Reorder adjacent calls only | 17, 18 |
| 4 | Authorization policy checks `scope` with `RequireClaim` | 3/5 | None | 18 |
| 5 | `IFormFile` metadata decides upload validation | 3/5 | None | 19 |
| 6 | `IFormFile.FileName` used as a storage path segment | 3/5 | None | 19 |

## Candidate Notes

- **1. `Task.WhenAny` drain loop.** Detection: a `while (pending.Count > 0)` loop that calls `await Task.WhenAny(pending)`, removes the result with `pending.Remove(done)`, and consumes `done`. `E128066` reports the `List.Remove` line and suggests a hash set. That suggestion leaves the per-iteration `WhenAny` cost. Add a rule or widen `E128066` so the drain rewrite takes precedence. The fix replaces the `while` with `await foreach (var done in Task.WhenEach(pending).WithCancellation(CancellationToken.None))` and removes `pending.Remove(done)`. Gate the fix on a declared `Task.WhenEach`, on `List<Task>` or `List<Task<T>>`, and on a loop that uses `pending` only for `Count`, `WhenAny`, and `Remove`. Append `.WithCancellation(CancellationToken.None)` to satisfy `MA0080` and keep the non-cancellable wait. Measured on .NET 10: 5,000 tasks took 50 ms with `WhenEach` and 274 ms with the drain loop. Allocation was 1.3 MB against 110.4 MB. `Task.WhenEach` applies from .NET 9. Zero local hits outside tests.
- **2. `Dictionary.TryGetValue` then indexer write.** Detection: an `if (d.TryGetValue(key, out var value))` with a then branch `d[key] = value + ...` and an else branch `d[key] = ...`. The receiver is `Dictionary<TKey, TValue>`. `CA1854` owns `ContainsKey` plus read. `CA1864` owns `ContainsKey` plus `Add`. No rule owns the two-lookup update. The fix uses `CollectionsMarshal.GetValueRefOrAddDefault(d, key, out _)` and mutates the returned slot. Apply only when `key` is a name or constant, the value expression cannot throw, and no alias to the slot escapes the statement. The rewrite adds a missing key before the value write. That order differs if the value expression throws. Measured on .NET 10: 5 million tokens took 95 ms with the ref API and 160 ms with the pair. API applies from .NET 6. Zero local hits.
- **3. Middleware order.** Detection: order rules over middleware calls on `WebApplication` or `IApplicationBuilder`. The probe confirms no installed rule reports these wrong orders. Pairs: `UseRateLimiter` before `UseRouting` when endpoint policies exist, `UseAuthorization` before `UseAuthentication`, `UseCors` after `UseAuthentication` or `UseAuthorization`, `UseForwardedHeaders` after `UseHsts`, `UseRequestTimeouts` before `UseRouting`, and `UseOutputCache` before `UseRouting`, `UseCors`, `UseAuthentication`, or `UseAuthorization`. A global-only rate limiter may run before `UseRouting`. `ASP0001` owns `UseAuthorization` before `UseRouting`. Keep that pair silent. The fix swaps only two adjacent calls in one block. A non-adjacent call has no fix because other middleware changes position. Sources 17 and 18 agree with the Microsoft Learn middleware and rate-limit pages.
- **4. Scope claim with `RequireClaim`.** Detection: `RequireClaim("scope", "value")` or the `scp` type on `AuthorizationPolicyBuilder` or `AuthorizationOptions.AddPolicy`. `RequireClaim` compares each claim value with `StringComparison.Ordinal`. A token with one space-delimited `scope` claim does not match one value. No fix applies. Token claim layout belongs to the issuer. Report only a literal claim type and a literal value. Stay silent inside `RequireAssertion`. Source 18 and Microsoft Learn claim-based authorization describe the same risk. Zero local hits.
- **5. `IFormFile` metadata as validation.** Detection: `IFormFile.ContentType` compared with a literal or `StartsWith` in a method that returns a validation decision. Also `Path.GetExtension(file.FileName)` in an allow-list decision. Report only when the method reads no file bytes and does no content inspection. No fix applies. Validation must inspect bytes and needs an app allow-list. The probe confirms no installed or E128 rule reports this shape. Source 19 and Microsoft Learn upload security considerations support this gap. Zero local hits.
- **6. Untrusted upload file name in a path.** Detection: `IFormFile.FileName` passed to `Path.Combine` or interpolation that forms a storage path without `Path.GetFileName`. Also direct `File` calls that take `file.FileName`. No fix applies. The app must generate a safe name, for example `Path.GetRandomFileName()`. `Path.GetFileName` blocks traversal but allows overwrite. The probe confirms no installed or E128 rule reports this shape. Source 19 and Microsoft Learn upload security considerations support this gap. Zero local hits.

## Owned And Declined Shapes

| Shape | Owner or reason | Disposition |
|-------|-----------------|-------------|
| `SearchValues.Create` per call | E128124 and CA1870 | Owned by source 6 |
| Unbounded `Channel.CreateUnbounded` | E128216 | Owned by source 8 |
| EF Core query or `SaveChanges` in a loop | E128180 and E128185 | Owned by source 21 |
| `Split` in `foreach` | E128231 | Owned by source 9. The stored `Range` form has no before sample. |
| `CancellationToken.None` in an endpoint | CancelCop CC012 and CA2016 | Owned by source 13 |
| Forwarded headers trust removal | E128346 | Owned by source 17. Middleware order stays in candidate 3. |
| `Substring` temporary lookup key | ZA0203 and E128133 | Partially owned. ZA0203 reports every `Substring`. Avoid a double report. |
| C# 15 unions and closed hierarchies | E128219 to E128221, E128225, CS8509 | Owned by sources 1 and 3 |
| C# 15 labeled break and continue | IDE0410 | Owned by source 3 |
| Runtime async source conversion | Skipped decision on the assembly switch | Declined by source 5 and the prior sweep |
| Small fixed heap buffer | E128341 and E128109 | Owned by source 9 |
| ArrayPool and MemoryPool return rules | E128110, E128270, E128070 | Owned by source 9 |
| JWT flags, CORS wildcard, weak cookies | E128228, E128241, E128283 | Owned by source 18 |
| OpenIddict PKCE and development certificates | Per-client PKCE is valid. Guard policy is app-owned. | Not opened. Needs evidence. |
| `ISpanDataProtector` buffer path | No measured guidance. Needs a cast and buffer destination. | Not opened. Needs evidence. |
| Output cache tag eviction missing | Cross-handler invalidation is app policy. | Declined, score 2 |
| `MapShortCircuit` absent for robots or favicon | Absence heuristic and app policy. | Declined, score 2 |
| `BackgroundService` synchronous warmup | Framework behavior change with no source shape. | Declined by source 14 |
| JSON streaming myth | The article refutes the buffering defect. | No shape from source 12 |
| `ObjectPool<JsonSerializer>` | `JsonSerializer` is static in .NET 11. | Declined by source 9 |
| C# 15 collection expression `with(capacity:)` | Feature guidance with no measured defect. | Gap from source 3 |
| Upload Zip, PDF, and SVG checks | Parser and policy detail with no shared static shape. | Gap from source 19 |
| Global rate-limit partition and 429 test | App policy. | Declined, score 2 from sources 17 and 18 |

## Gaps That Need More Evidence

- C# 14 language feature articles: none read in this sweep. The 2026-12-18 sweep covered .NET 10 performance.
- .NET 12, C# 16, and later releases: no published guidance in the read sources.
- OpenIddict: add a fixture with the package and settle per-client PKCE enforcement.
- `ISpanDataProtector`: measure the array savings and define the fallback for custom `IDataProtector`.
- Stored `string.Split` array to `stackalloc Range`: measure the gain and define the safe usage rewrite.
- C# 15 collection expression arguments: measure the capacity gain and check adoption.
- Upload archive, PDF, and SVG checks: identify a library contract before a rule.

## Related

- [index.md](index.md): open register
- [catalog.md](catalog.md): settled rule table
- [skipped-decisions.md](skipped-decisions.md): declined shapes and reasons
- [web-article-sweep-2026-12-19.md](web-article-sweep-2026-12-19.md): prior sweep
- [web-article-sweep-2026-12-18.md](web-article-sweep-2026-12-18.md): prior sweep
