# Web Research Decisions
*Updated: 2026-12-23T22:59:52Z*

This file records decisions that keep web research from reopening the same shapes without evidence.
See the [candidate queue](index.md) for items to consider or revisit.
See the [reviewed sources ledger](reviewed-sources.md) for page identity.

## Collection Initializer Without Capacity

**Pattern**: a `List<T>`, `Dictionary<K, V>`, `HashSet<T>`, `Queue<T>`, or
`Stack<T>` initializer with at least four elements and the default constructor.

**Why skipped**: the four pugworks hits are test fixtures, and collection
expressions replace the shape. Adding a capacity to a test fixture buys nothing.
Recheck when a production hot path shows the shape.

**Evidence**: four sites in `tests/`, measured 2026-12-18 across pugworks and
dotnet-reference. Zero production findings.

**Source**: `web sweep 2026-12-18` review, closed 2026-12-18.

## `PasswordSignInAsync` With Lockout Disabled

**Pattern**: a `PasswordSignInAsync` or `CheckPasswordSignInAsync` call on
`SignInManager<T>` with a literal `false` for `lockoutOnFailure`.

**Why skipped**: no consumer in either checkout uses ASP.NET Identity, so the
shape has no site to protect. Recheck when a consumer adds Identity.

**Evidence**: zero sites across pugworks and dotnet-reference, measured
2026-12-18 by the web sweep review.

**Source**: `web sweep 2026-12-18` review, closed 2026-12-18.

## Chaos Strategy Added With No Guard

**Pattern**: an `AddChaosLatency`, `AddChaosOutcome`, or `AddChaosInjection` call
outside a conditional, environment, or configuration guard.

**Why skipped**: the guard policy belongs to the application, so a static check
cannot separate a deliberate dev-only registration from a leak. A guard check
reports false positives on a dedicated registration method. The declined
security policy shapes carry the same reason.

**Evidence**: zero sites across both checkouts, measured 2026-12-18. The sweep
also scored expressibility 0.

**Source**: `web sweep 2026-12-18` review, closed 2026-12-18.

## Custom Type In Interpolation Lacks `ISpanFormattable`

**Pattern**: a type that overrides `ToString()`, lacks `ISpanFormattable` and
`IUtf8SpanFormattable`, and appears as an interpolation hole.

**Why skipped**: the shape reports every custom `ToString` used in a message,
where the cost does not matter. It has no fix because `TryFormat` needs
type-specific code. Five overrides exist in pugworks, and none sits on a
measured hot path.

**Evidence**: five `ToString` overrides in `src/`, measured 2026-12-18. Zero
hot-path findings.

**Source**: `web sweep 2026-12-18` review, closed 2026-12-18.

## Retry `ShouldHandle` Covers Non-Transient Outcomes

**Pattern**: a `RetryStrategyOptions` or `HttpRetryStrategyOptions`
`ShouldHandle` predicate that handles `Exception`, `BrokenCircuitException`,
`OperationCanceledException`, or result status 400, 401, 403, 404, or 501.

**Why skipped**: the retry policy depends on the endpoint, so a static rule
cannot call a status non-transient. HCR041 and HCR043 already own unsafe-method
retry. A predicate with no site has no defect to prevent.

**Evidence**: zero sites across both checkouts, measured 2026-12-18.

**Source**: `web sweep 2026-12-18` review, closed 2026-12-18.

## Other Declined Research Shapes

Reopen a shape below only with a production call site and evidence that a safe rule can tell it from the intended pattern.

| Shape | Reason |
|-------|--------|
| Output cache tag eviction missing | Cross-handler invalidation is application policy |
| `MapShortCircuit` absent for static endpoints | Absence heuristic and application policy |
| Synchronous `BackgroundService` warmup | Framework behavior change with no source shape |
| `ObjectPool<JsonSerializer>` | `JsonSerializer` is static in .NET 11 |
| Global rate-limit partition and 429 test | Application policy |
| OpenIddict PKCE and development certificates | Enforcement and certificate policy belong to each client |
| Request bound directly to an entity type | Type-role heuristic with no reliable signal |
| Default timeout, `ConnectTimeout`, and `MaxConnectionsPerServer` | Values depend on the downstream service |
| `await Task.WhenAll` surfaces one exception | Reading `InnerExceptions` is caller policy |
| `Task.WhenEach` loop stops at the first fault | Fail-fast is a valid choice |
| `JsonSerializerOptions.Strict` for external input | Contract policy |
| Unsigned bounds guard rewrite | Not equivalent when the index expression overflows |
| Collection expression `with(capacity:)` | No measured defect, and the compiler already sizes spreads of sized sources |
| `AsParallel()` over a small or lightweight workload | Speed depends on the workload and hardware. No static size or cost signal separates the two |
| `[GeneratedRegex]` with `RegexOptions.NonBacktracking` | The generator fallback keeps the NonBacktracking runtime option, and SYSLIB1044 reports the fallback at Info severity |
| `ToFrozenDictionary` over random integer or `Guid` keys | Key distribution is a runtime property, and dense integer ranges benefit while random keys lose |
| Mutable object inserted as a hashed collection key | Mutation follows the insert. A rule cannot prove the key changes |
| A cookie-authenticated JSON endpoint with no antiforgery metadata | Trust policy and test surfaces are not separable statically |
| Sync versus async file I/O selection | Depends on latency or concurrency, so no blanket rule exists |
| `FileOptions.SequentialScan` and buffer-size tuning | Effect depends on file system and size, and no universal value exists |
| `JsonSourceGenerationMode.Serialization` | Fast-path eligibility depends on options and overloads across the assembly |
| Catch-log-rethrow at every layer | Logging boundaries are application design |
| Large JSON payload deserialized into `List<T>` | Payload size and memory budget are deployment policy |
| `Utf8JsonReader` as a default parser | The reader fits only measured bottlenecks on very large input |
