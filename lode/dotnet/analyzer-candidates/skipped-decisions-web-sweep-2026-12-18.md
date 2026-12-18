# Analyzer Candidates: Skipped Decisions, Web Sweep 2026-12-18
*Updated: 2026-12-18T22:18:52Z*

Five shapes declined from the 2026-12-18 web article sweep. The other declined
shapes live in [skipped-decisions.md](skipped-decisions.md), the sweep notes
live in [web-article-sweep-2026-12-18.md](web-article-sweep-2026-12-18.md), and
the open side lives in [index.md](index.md).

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
