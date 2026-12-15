# Analyzer Candidates: Settled Catalog
*Updated: 2026-12-15T18:01:40Z*

This file holds the settled side of the register: which rule shipped, which idea
was checked and rejected, and which sweep closed. Every rule ships from
`src/E128.Analyzers`. The open side, including every candidate that waits for a
decision, lives in [index.md](index.md).

No open candidate remains from the 2026-04-15 mining pass. Each of the three
candidates from that pass ships as a real analyzer. See the catalog table for the
rule ID, and see `src/E128.Analyzers/README.md` for the current rule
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

## Catalog

| ID      | Name                                   | Status      | Score | Last seen  |
| ------- | -------------------------------------- | ----------- | ----- | ---------- |
| E128061 | mutable-static-readonly-array          | implemented | 5/5   | 2026-04-15 |
| E128062 | test-reference-assemblies-tfm-mismatch | implemented | 4/5   | 2026-04-15 |
| E128074 | readonly-struct-property-no-init       | implemented | 3/5   | 2026-04-15 |
| E128070 | pool-rent-capacity-guard               | implemented | n/a   | 2026-05-09 |
| E128071 | fips-unapproved-hash                   | implemented | n/a   | 2026-05-10 |
| E128072 | sha256-create-obsolete                 | implemented | n/a   | 2026-05-10 |
| E128054 | temp-dir-no-cleanup                    | implemented | 5/5   | 2026-04-12 |
| E128056 | fileinfo-exists-toctou                 | implemented | 4/5   | 2026-04-12 |
| E128057 | finally-block-swallows-exception       | implemented | 3/5   | 2026-04-12 |
| E128058 | list-as-readonly-return                | implemented | 3/5   | 2026-04-13 |
| E128059 | unused-interface-parameter             | implemented | 4/5   | 2026-04-13 |
| E128063 | mid-name-underscore                    | implemented | 4/5   | 2026-04-15 |
| E128082 | composite-detection-specificity        | implemented | 3/5   | 2026-05-06 |
| E128089 | bare-parse-without-tryparse            | implemented | 3/5   | 2026-05-26 |
| E128092 | async-file-io                          | implemented | 5/5   | 2026-07-22 |
| E128096 | sync-local-function-call               | implemented | 3/5   | 2026-07-23 |
| E128098 | chained-string-replace                 | implemented | 4.5/5 | 2026-08-06 |
| E128099 | untimed-process-exit                   | implemented | 5/5   | 2026-08-06 |
| E128100 | oce-when-token-filter                  | implemented | 3.5/5 | 2026-08-06 |
| E128088 | switch-enum-not-exhaustive             | implemented | 3/5   | 2026-08-08 |
| E128094 | pragma-before-file-scoped-namespace    | implemented | 4/5   | 2026-08-08 |
| E128097 | comment-in-test-code                   | implemented | 3/5   | 2026-08-08 |
| E128101 | process-output-not-validated           | implemented | 3/5   | 2026-08-13 |
| E128103 | unregistered-service-resolve           | implemented | 4/5   | 2026-09-26 |
| E128104 | constant-operand-assertion             | implemented | 4/5   | 2026-09-26 |
| E128105 | out-of-repo-resolver-no-skip           | implemented | 3.5/5 | 2026-09-26 |
| E128106 | parallel-collection-index              | implemented | 3/5   | 2026-09-26 |
| E128107 | low-value-test-condition               | implemented | n/a   | 2026-10-03 |
| E128108 | low-value-test-conditions              | implemented | n/a   | 2026-10-03 |
| E128218 | implicit-state-machine                 | implemented | n/a   | 2026-11-07 |
| E128219 | memberless-abstract-base-is-closed     | implemented | 4/5   | 2026-11-12 |
| E128220 | union-switch-discard-arm               | implemented | 4/5   | 2026-11-12 |
| E128221 | union-value-read                       | implemented | 4/5   | 2026-11-12 |
| E128222 | uncontained-root-join                  | implemented | 5/5   | 2026-11-10 |
| E128223 | hand-rolled-process-capture            | implemented | 5/5   | 2026-11-13 |
| E128224 | read-only-memory-stream                | implemented | 4/5   | 2026-11-13 |
| E128225 | abstract-base-with-members-is-closed   | implemented | 4/5   | 2026-11-13 |
| E128226 | comparer-set-by-loop                   | implemented | 3.5/5 | 2026-11-13 |
| E128227 | http-body-read-without-size-bound      | implemented | 3.5/5 | 2026-11-13 |
| E128228 | token-validation-flag-false            | implemented | n/a   | 2026-11-17 |
| E128229 | middleware-func-task-next-delegate     | implemented | 4/5   | 2026-11-17 |
| E128230 | static-files-runtime-pipeline          | implemented | 4/5   | 2026-11-17 |
| E128231 | split-result-enumerated                | implemented | 3.5/5 | 2026-11-17 |
| E128232 | dynamic-keyword-in-a-type-position     | implemented | 4/5   | 2026-11-18 |
| E128233 | parallel-for-per-item-body             | implemented | n/a   | 2026-11-18 |
| E128234 | filestream-captured-by-parallel-body   | implemented | n/a   | 2026-11-18 |
| E128235 | readonly-field-loop-hoist              | implemented | n/a   | 2026-11-18 |
| E128236 | unconditional-test-delay               | implemented | 3.5/5 | 2026-11-18 |
| E128237 | foreign-test-disable                   | implemented | 3/5   | 2026-11-18 |
| E128238 | array-compared-by-reference            | implemented | n/a   | 2026-11-19 |
| E128239 | discarded-stream-read-count            | implemented | n/a   | 2026-11-19 |
| E128240 | blocking-call-in-lock                  | implemented | n/a   | 2026-11-19 |
| E128241 | cors-wildcard-with-credentials         | implemented | n/a   | 2026-11-19 |
| E128242 | antiforgery-missing-on-action          | implemented | n/a   | 2026-11-19 |
| E128243 | list-span-invalidated-by-mutation      | implemented | n/a   | 2026-11-19 |
| E128244 | division-guard-order                   | implemented | n/a   | 2026-11-19 |
| E128245 | enum-cast-outside-member-set           | implemented | n/a   | 2026-11-19 |
| E128246 | flags-member-not-power-of-two          | implemented | n/a   | 2026-11-19 |
| E128247 | readonly-mutable-struct-field          | implemented | n/a   | 2026-11-19 |
| E128248 | floating-point-loop-counter            | implemented | n/a   | 2026-11-19 |
| E128249 | array-growth-in-loop                   | implemented | n/a   | 2026-11-19 |
| E128250 | dead-private-field-store               | implemented | n/a   | 2026-11-19 |
| E128251 | loop-with-no-exit-path                 | implemented | n/a   | 2026-11-19 |
| E128253 | struct-key-without-equatable           | implemented | 3/5   | 2026-11-25 |
| E128254 | static-readonly-reflection-write       | implemented | 3/5   | 2026-11-25 |
| E128255 | elementwise-span-loop                  | implemented | n/a   | 2026-11-25 |
| E128256 | log-argument-carries-local-path        | implemented | 4/5   | 2026-11-27 |
| E128257 | bound-options-property-not-public      | implemented | 4/5   | 2026-11-27 |
| E128258 | service-lookup-throws-generic-exception | implemented | 3/5  | 2026-11-27 |
| E128259 | plural-twin-type-name                  | implemented | 4/5   | 2026-11-27 |
| E128260 | retained-memory-read-after-dispose     | implemented | 3/5   | 2026-11-27 |
| E128261 | padded-struct-marshal-copy             | implemented | 3/5   | 2026-11-27 |
| E128262 | http-context-accessor-in-service       | implemented | 3/5   | 2026-11-27 |
| E128263 | path-containment-prefix                | implemented | 4/5   | 2026-11-27 |
| E128264 | overlapping-alternation                | implemented | 3/5   | 2026-11-27 |
| E128265 | dynamic-regex-pattern                  | implemented | 3/5   | 2026-11-27 |
| E128266 | certificate-chain-bypass               | implemented | 3/5   | 2026-11-27 |
| E128267 | decompression-without-bound            | implemented | 3/5   | 2026-11-27 |
| E128268 | weak-symmetric-key-source              | implemented | 3/5   | 2026-11-27 |
| E128269 | cross-tree-semantic-model              | implemented | 4/5   | 2026-12-01 |
| E128270 | pooled-buffer-never-returned           | implemented | 4/5   | 2026-12-02 |
| E128271 | memory-stream-round-trip-copy          | implemented | 3/5   | 2026-12-02 |
| E128272 | post-quantum-migration-review          | implemented | n/a   | 2026-12-03 |
| E128273 | multiline-regex-whitespace-escape      | implemented | 5/5   | 2026-12-05 |
| E128274 | sync-directory-enumeration-in-async    | implemented | 4/5   | 2026-12-05 |
| E128275 | discarded-authorization-result         | implemented | 3/5   | 2026-12-05 |
| E128276 | eventargs-empty-allocation             | implemented | 3/5   | 2026-12-05 |
| E128277 | httpclient-baseaddress-trailing-slash  | implemented | 3/5   | 2026-12-05 |
| E128281 | endpoint-without-authorization         | implemented | n/a   | 2026-12-06 |
| E128282 | hardcoded-jwt-signing-key              | implemented | n/a   | 2026-12-06 |
| E128283 | weakened-security-cookie               | implemented | n/a   | 2026-12-06 |
| E128284 | secret-in-appsettings                  | implemented | n/a   | 2026-12-06 |
| E128285 | hardcoded-password-argument            | implemented | n/a   | 2026-12-06 |
| E128286 | created-disposable-not-disposed        | implemented | n/a   | 2026-12-06 |
| E128287 | discarded-disposable-creation          | implemented | n/a   | 2026-12-06 |
| E128288 | injected-disposable-disposed           | implemented | n/a   | 2026-12-06 |
| E128289 | returned-disposed-instance             | implemented | n/a   | 2026-12-06 |
| E128290 | task-returned-from-using               | implemented | n/a   | 2026-12-06 |
| E128291 | reference-type-in-finalizer            | implemented | n/a   | 2026-12-06 |
| E128292 | guard-predicate-returns-true           | implemented | 3/5   | 2026-12-06 |
| E128293 | runtime-type-activation                | implemented | 3/5   | 2026-12-06 |
| E128294 | grpc-detailed-errors                   | implemented | 3/5   | 2026-12-06 |
| E128295 | grpc-credentials-over-plaintext        | implemented | 3/5   | 2026-12-06 |
| E128296 | static-iv-or-nonce                     | implemented | 3/5   | 2026-12-06 |
| E128297 | command-action-discards-exit-code      | implemented | 3/5   | 2026-12-06 |
| E128298 | redundant-query-selector-all-to-list   | implemented | 3/5   | 2026-12-06 |
| E128326 | core-package-version-alignment        | implemented | n/a   | 2026-12-09 |
| E128327 | search-result-index-guard              | implemented | 5/5   | 2026-12-10 |
| E128328 | exception-message-control-flow         | implemented | 5/5   | 2026-12-10 |
| E128329 | unordered-positional-selection         | implemented | 5/5   | 2026-12-10 |
| E128330 | cancellation-through-broad-catch       | implemented | 5/5   | 2026-12-10 |
| E128331 | concurrent-dictionary-keys-values      | implemented | 4/5   | 2026-12-10 |
| E128332 | delegate-invocation-in-lock            | implemented | 4/5   | 2026-12-10 |
| E128333 | enum-parse-result-not-validated        | implemented | 4/5   | 2026-12-10 |
| E128334 | bitconverter-byte-order                | implemented | 4/5   | 2026-12-10 |
| E128335 | runtime-hash-code-boundary             | implemented | 4/5   | 2026-12-10 |
| E128336 | health-check-without-registration      | implemented | 4/5   | 2026-12-10 |
| E128337 | timer-outside-time-provider            | implemented | 4/5   | 2026-12-10 |
| E128338 | raw-configuration-read                 | implemented | 4/5   | 2026-12-10 |
| E128339 | enum-reflection-in-loop                | implemented | 4/5   | 2026-12-10 |
| E128340 | params-array-read-only                 | implemented | 4/5   | 2026-12-10 |
| E128341 | small-fixed-buffer-stackalloc          | implemented | 4/5   | 2026-12-10 |
| E128342 | redundant-materialization              | implemented | 4/5   | 2026-12-10 |
| E128343 | controller-static-mutable-state        | implemented | 4/5   | 2026-12-10 |
| E128344 | signed-abs-before-modulo               | implemented | 3/5   | 2026-12-10 |
| E128345 | large-temporary-array-pooling          | implemented | 3/5   | 2026-12-10 |
| E128365 | nullable-error-tuple                   | implemented | 4/5   | 2026-12-12 |
| E128366 | redirected-stream-never-read           | implemented | 3/5   | 2026-12-15 |
| E128367 | cancelled-process-wait-without-kill    | implemented | 3/5   | 2026-12-15 |
| E128368 | unfiltered-cancellation-loop-exit      | implemented | 3/5   | 2026-12-15 |
| E128369 | async-lambda-at-sync-overload          | implemented | 4/5   | 2026-12-15 |
| E128370 | fixed-pointer-escape                   | implemented | 3/5   | 2026-12-15 |
| E128371 | toarray-to-span-overload               | implemented | 3/5   | 2026-12-15 |
| E128372 | certificate-rawdata-copy               | implemented | 3/5   | 2026-12-15 |
| E128373 | grpc-metadata-key-casing               | implemented | 3/5   | 2026-12-15 |
| E128374 | underscore-variable                    | implemented | 3/5   | 2026-12-15 |
| E128375 | nunit-source-nameof                    | implemented | 2/5   | 2026-12-15 |
| E128376 | display-string-identity                | implemented | 5/5   | 2026-12-15 |
| E128377 | per-node-type-resolution               | implemented | 4/5   | 2026-12-15 |
| E128378 | keep-no-trivia-directive-drop          | implemented | 4/5   | 2026-12-15 |

## ID Maps And Owned Shapes

The guidance-document ID ranges, the FIPS set, the proof-test sweep, and the
rejected-shape table outgrew this file. They live in
[catalog-id-maps.md](catalog-id-maps.md).

The AI-assisted technical debt notes moved to
[catalog-id-maps.md](catalog-id-maps.md).
