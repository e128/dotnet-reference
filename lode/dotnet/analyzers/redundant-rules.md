# Overlapping E128 Rules
*Updated: 2027-01-01T17:03:03Z*

An E128 rule overlaps when an installed third-party rule fires on the same code. Every overlapping rule is enabled at `error` in `.globalconfig`, so one construct can report two diagnostics. A fix for either diagnostic clears both.

This file keeps its old name so existing links resolve. Until 2026-11-09 the rules below were set to `none` as redundant.

| Overlapping rule | Also reported by         |
| ---------------- | ------------------------ |
| E128004          | HCR002                   |
| E128008          | VSTHRD002, SS034, MA0042 |
| E128020          | RCS1242                  |
| E128067          | S1643, SS058             |
| E128075          | CA5394, S2245            |
| E128088          | IDE0010, SS018, SS019    |
| E128096          | VSTHRD002, SS034         |
| E128302          | VSTHRD002                |

E128007 (async void) overlaps S3168 and VSTHRD100. E128309 reports the async void event handlers and local functions that E128007 skips. Probe method: build a scratch project with one snippet per rule, then compare which diagnostic IDs fire on the same line. `scripts/build.sh --project` accepts a project name or a path to a `.csproj` file, so a scratch project under `.opencode/tmp/` builds through the same script.

## Async Drop Family

Probe run 2026-11-11 in `.opencode/tmp/async-probe/` against every installed rule
set. Every shape that the async candidate rules targeted has an owner, so no
E128 rule covers this family.

| Shape                                                | Fires                        |
| ---------------------------------------------------- | ---------------------------- |
| A statement drops a `Task` returned from a call       | MA0134, VSTHRD110            |
| A statement drops a `ValueTask` returned from a call  | MA0134, VSTHRD110            |
| An `async` lambda assigns to `Action`                 | MA0147, VSTHRD101 |
| An `async` lambda assigns to `EventHandler`           | MA0147, VSTHRD101 |
| An `async` lambda assigns to `Func<Task>` (control)   | none                         |
| `await` over `ConfigureAwait(SuppressThrowing)`       | none                         |
| Dependency event subscription (control)               | none                         |

The probe predates E128310 and E128318. Both rules report a narrower copy
of the VSTHRD101 and VSTHRD110 shapes. See Threading Ports below.

`VSTHRD100` did not fire on the lambda shapes. It reports a method body only.
The drop shapes report at every statement level, not only inside an `async`
method, so the compiler rule CS4014 adds no coverage.

## Threading Ports

The package `Microsoft.VisualStudio.Threading.Analyzers` stays installed, so
each rule below reports the same line as its source rule. The E128 rule is the
same shape or narrower. A fix for either diagnostic clears both.

| E128 rule | Source rule | Also reported by             |
| --------- | ----------- | ---------------------------- |
| E128299   | VSTHRD107   |                              |
| E128300   | VSTHRD200   |                              |
| E128301   | VSTHRD001   |                              |
| E128302   | VSTHRD002   | Split with E128008           |
| E128303   | VSTHRD003   |                              |
| E128304   | VSTHRD004   |                              |
| E128305   | VSTHRD010   |                              |
| E128306   | VSTHRD011   |                              |
| E128307   | VSTHRD012   |                              |
| E128309   | VSTHRD100   | E128007 owns other shapes    |
| E128310   | VSTHRD101   | MA0147                       |
| E128311   | VSTHRD102   |                              |
| E128312   | VSTHRD103   | E128008, E128092, E128093    |
| E128313   | VSTHRD104   | E128008 owns the Result part |
| E128314   | VSTHRD105   | CA2008 (superset)            |
| E128315   | VSTHRD106   |                              |
| E128316   | VSTHRD108   |                              |
| E128317   | VSTHRD109   |                              |
| E128318   | VSTHRD110   | MA0134                       |
| E128319   | VSTHRD112   |                              |
| E128320   | VSTHRD113   |                              |
| E128321   | VSTHRD114   | CS8603 (nullable code only)  |
| E128322   | VSTHRD115   |                              |
| E128323   | VSTHRD116   | CA2259                       |
| E128324   | VSTHRD117   | CA2019                       |
| E128325   | VSTHRD202   | RCS1174                      |

E128008 and E128302 split VSTHRD002. E128008 reports `.Result` and
`GetAwaiter().GetResult()`. E128302 reports `Wait`, `WaitAll`, `WaitAny`, and
`GetResult` on a configured awaiter. E128312 and E128313 skip the shapes that
E128008, E128092, and E128093 own. The parity records live in
[rule-details-threading-ports.md](rule-details-threading-ports.md).

Related: [analyzers.md](../analyzers.md), [release-tracking.md](../release-tracking.md).
