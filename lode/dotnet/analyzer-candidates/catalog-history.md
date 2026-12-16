# Analyzer Candidates: Catalog History

*Updated: 2026-12-16T15:29:13Z*

This file holds the release, sweep, and narrowing notes that the settled
[catalog.md](catalog.md) outgrew.

No open candidate remains from the 2026-04-15 mining pass. Each of the three
candidates from that pass ships as a real analyzer. See the catalog table for
the rule ID, and see `src/E128.Analyzers/README.md` for the current rule
description.

The closed sweeps and reads keep their own files: the external sweep, the
performance sweep, the async sweep, the slopwatch read, the roadmap pass, the
security batch, the foreign semantic model read, the candidate batch, and the
vulnerability checklist. Their rules are in the catalog table. The files are
listed under Related in [index.md](index.md).

The 2026-12-05 consumer harvest ships E128273 and E128274 in E128.Analyzers
3.13.0. It also narrows E128001, E128045, and E128093. See
[consumer-harvest-2026-12-05.md](consumer-harvest-2026-12-05.md).

The implicit state machine rule ships as E128218. It also recognizes a
two-member bool pair, a separate-site lifecycle pair, a nullable union, and a
nullable-plus-bool pair. See
[implicit-state-machine-rule.md](../implicit-state-machine-rule.md).
The union and closed-hierarchy family ships as E128219 to E128221, from the
net11-upgrade plan. Detection shape: [rule-details-union.md](../analyzers/rule-details-union.md).
The hand-rolled process capture shape ships as E128223, the first rule from the
conversion plan. The .NET 11 conversion sweep is closed, and its five rules
ship. See [net11-conversion-sweep.md](net11-conversion-sweep.md).

The 2026-12-15 harvest ships E128366 to E128378 in package 3.32.0. Three rules
come from a benchmark and code review pass over this repository, and ten come
from a consumer rule-set review. The batch also widens E128156 and E128269.
See [rule-details-harvest-2026-12-15.md](../analyzers/rule-details-harvest-2026-12-15.md).

The 2026-12-16 CodeAnalyzer harvest ships E128379 to E128398 in package 3.33.0.
It also adds the E128361 code fix. See
[codeanalyzer-harvest-2026-12-16.md](codeanalyzer-harvest-2026-12-16.md).

The 2026-12-14 consumer triage closed two rows as widenings of shipped rules.
E128340 declines its fix when a parameter reference would not compile against a
span. That covers an extension-method receiver, a member the span lacks, and an
array-typed target. E128152 treats a loop over a fixed `static readonly` array
as constant-trip. It also stops counting an enclosing loop that claims each
element once through a failed set add.

The 2026-12-10 consumer session resolved three false-positive rows in place.
E128333 requires the name `Parse` or `TryParse`. E128362 requires the only
awaited statement to be the only block operation. E128328 gained the
receiver-surface widening, and E128338 exempts the
`AddXxx(this IServiceCollection, IConfiguration)` handoff.

The 2026-12-06 candidate batch ships E128292 to E128298. It also narrows
E128076 to live AngleSharp collections, widens E128165 to post-quantum
private-key import sinks, and narrows E128280 to exempt assertion delegates.
The batch closes the S6585 and CA1508 rows as documented skips.

The 2026-12-07 session narrowed E128107 and E128220 without a new rule. The
E128107 `MagicConstantEcho` condition ignores a literal returned on a branch
the production method selects with its own parameter, so a pure mapping
function stays silent. The E128220 fixer adds an arm for each case type the
switch does not handle before it writes the null arm, so the fixed switch stays
exhaustive. Both shapes came from the consumer solution-wide sweep.

The 2026-12-07 session closed the E128217 and E128162 rows without a new rule.
E128217 gained a code fix that adds `in` to the parameter and to each call-site
argument that can pass by reference, and it skips an `async` method and an
iterator, where `in` is illegal. E128162 exempts a method group passed
as an argument, so an assertion helper call stays silent. See
[code-fixers-performance.md](../../decisions/code-fixers-performance.md) and
[analyzer-reliability.md](../../decisions/analyzer-reliability.md).

The 2026-12-07 threading port ships E128299 to E128307 and E128309 to E128325,
26 rules in all. Each is an E128 implementation of a rule from
`Microsoft.VisualStudio.Threading.Analyzers` 18.12.1. E128308 stays unused. The
package stays installed, because each E128 rule is narrower than its source. See
[analyzer-package-ports.md](../../decisions/analyzer-package-ports.md) and
[rule-details-threading-ports.md](../analyzers/rule-details-threading-ports.md).

The 2026-12-09 package alignment rule ships E128326, with a code fix and Fix
All. The rule reads `Directory.Packages.props` as an additional file and compares
pins in one major line and one `Condition` chain. See
[rule-details-package-alignment.md](../analyzers/rule-details-package-alignment.md).

The 2026-12-10 Meridian and ZeroAlloc port ships E128327 to E128345 in package
release 3.25.0. It also widens E128192 to report a raw `GetBuffer` array that
escapes before a written range. The source rules hold the `none` severity in
`.globalconfig` with an E128 owner. The sweep file carries the owner checks and
the port notes:
[meridian-zeroalloc-port-review-2026-12-10.md](meridian-zeroalloc-port-review-2026-12-10.md).

The 2026-12-12 register read ships E128365. It flags a method or property whose
declared return type is a tuple with a nullable `string` element named `Error`,
and it reads through `Task<T>` and `ValueTask<T>`. The rule skips an override, an
explicit interface implementation, a partial implementation part, and a local
function. A consumer that still carries the shape needs its own sweep.

## Related

- [catalog.md](catalog.md): shipped rule table
- [index.md](index.md): open register
