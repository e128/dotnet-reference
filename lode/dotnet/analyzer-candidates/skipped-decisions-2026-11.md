# Analyzer Candidates: Skipped Decisions, November 2026
*Updated: 2026-12-18T22:18:52Z*

Three declined shapes from November 2026. The earlier decisions live in
[skipped-decisions.md](skipped-decisions.md), and the open side lives in
[index.md](index.md).

## Base64 Span Conversion (E128252)

**Pattern**: `Convert.ToBase64String` or `Convert.FromBase64String` where
`Base64.EncodeToUtf8` or `Base64.DecodeFromUtf8` could take over.

**Why removed**: the rule shipped in 3.5.0 and left in 3.5.1. A base64 payload
is text by definition, so the caller needs the string that `Convert.ToBase64String`
returns: a `System.Uri` data URI, an `AuthenticationHeaderValue` credential, a
JSON field. `Base64.EncodeToUtf8` writes bytes, so a string consumer pays a
buffer rent plus an UTF-8 decode for the same string. `Convert.FromBase64String`
takes a `string`, so `Base64.DecodeFromUtf8` first needs an
`Encoding.UTF8.GetBytes` pass that costs more than the decode saves. The rule
flags sound code in both directions.

**Evidence**: five consumer sites on 2026-11-19. A Basic auth header, a `data:`
URI builder, a `ReadOnlySpan<char>` data-URI payload, and two data-URI round-trip
tests. The sound shape is the one the rule flagged.

**Source**: `session friction 2026-11-19`, consumer build against 3.5.0.

## Whole-Compilation Duplicate Code Detector

**Pattern**: an analyzer that finds duplicated code fragments across a compilation, with a code fix that extracts the shared code.

**Why skipped**: score 2/5 (frequency 0, coverage gap 1, expressibility 0, value 1). Roslyn shows an analyzer one declaration at a time. Duplicate detection needs a whole-compilation fragment registry, and the fix needs a cross-type extract-method refactor. The repeated shapes in this repository are conventional boilerplate, so the rule would be noisy. The analyzer `Initialize` prologue is one example, because RS1025 and RS1026 require it inline in every analyzer. No offline scan script is planned.

**Evidence**: the 2026-11-26 duplication audit scanned the analyzer, code fixer, union, and test projects with 8-line and 15-line windows. The audit moved the reusable shapes into shared helpers. See [Shared Analyzer Helpers](../analyzers/shared-helpers.md).

**Source**: `session idea`, closed 2026-11-30.

## Constant `Uri` Allocated Per Call

**Pattern**: a constant relative `Uri`, such as
`Results.Created(new Uri("/greetings", UriKind.Relative), greeting)`, created
on every request.

**Why skipped**: the allocation is about 40 bytes against a 16.9 KB endpoint
request in the benchmark. Hoisting the `Uri` into a static readonly field
produced no measurable win. The two runs overlap: 20.61 us before and 23.82 us
after on the same in-process harness. The new type did not earn its place, so
the inline form stays.

**Evidence**: `WebEndpointBenchmarks.PostGreetingAsync` in this repository,
measured 2026-11-25 on macOS arm64. The `GET /` path showed a real win from a
cached greeting instead. See [performance.md](../performance.md).

**Source**: BlazingFastDotnet performance pass, 2026-11-25.
