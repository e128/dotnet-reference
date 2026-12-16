# CodeAnalyzer Harvest, 2026-12-16

*Updated: 2026-12-16T15:29:13Z*

This read compared the CodeAnalyzer analyzer suite with the E128 rule set. The
source repository stayed read-only. The read produced twenty new rules and two
code fixers, with E128 names and IDs.

## Shipped Rules

The new rules are E128379 to E128398. Detailed shapes live in
[rule-details-harvest-2026-12-16.md](../analyzers/rule-details-harvest-2026-12-16.md).

- Security: E128379 to E128384 add RSA post-quantum stopgap, record secret
  printing, unzeroed secret buffers, remote query interpolation, ODBC
  credentials formatting, and regex replacement values.
- Reliability: E128385 to E128397 add placeholder await, synchronous blocking
  wait, single-log `Task.Run`, disposal contract checks, stored exception
  rethrow, arithmetic wrap before widening, exception message logging, and
  unguarded `Assembly.GetTypes`.
- Style: E128398 adds wall-clock elapsed time. Its fixer uses `Stopwatch`.
- Fixers: E128398 and E128361 have code fix providers.

## Owned and Skipped Shapes

- **Single `HttpClient` instance.** The zero-argument form belongs to
  E128004. The handler form has no consumer evidence, and the prior decision
  stands. See [skipped-decisions.md](skipped-decisions.md).
- **`HttpResponseMessage` never disposed.** E128286 owns the created
  disposable shape. A second rule would double-report.
- **E128385 and E128362 overlap.** E128385 stays silent when the single await
  is a pass-through return that E128362 owns.
- **E128386 and E128008 overlap.** E128386 reports only instance `Task.Wait`.
  E128008 owns `GetAwaiter().GetResult()`.
- **E128385 and E128386 test wording.** A lambda with an async sibling must
  return a value to compile, and a property getter must use a block body.

## Open Widenings

These CodeAnalyzer shapes are wider than the current E128 owner. They stay
open until a consumer defect or review evidence justifies them.

| CodeAnalyzer shape | Current E128 owner | Open difference |
| --- | --- | --- |
| DELINEA0202 | E128156 | Custom validator verdict and Cosmos handler shapes |
| DELINEA0203 | E128228 | Extra token flags and validator exemptions |
| DELINEA0204 | E128268 | More text-derived key sinks and HMAC text names |
| DELINEA0616 | E128115 | `bool` against wider unmanaged and reference reinterpretation |

## Repository Follow-ups

E128397 reports `Assembly.GetTypes` in the new analyzer code. Test and
benchmark helpers catch `ReflectionTypeLoadException` and read its `Types`
property. The new analyzers also use `ReferenceAssemblies.NetStandard.NetStandard20`
where a test needs an API that net10 lacks.

## Related

- [catalog.md](catalog.md): settled rule table
- [index.md](index.md): open register
- [../analyzers/rule-details-harvest-2026-12-16.md](../analyzers/rule-details-harvest-2026-12-16.md): detection shapes
