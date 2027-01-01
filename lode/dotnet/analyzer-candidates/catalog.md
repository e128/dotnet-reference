# Analyzer Candidates: Settled Catalog
*Updated: 2027-01-01T17:03:03Z*

This file holds the settled side of the register: which rule shipped, which idea
was checked and rejected, and which sweep closed. Every rule ships from
`src/E128.Analyzers`. The open side, including every candidate that waits for a
decision, lives in [index.md](index.md).

Batch and harvest notes moved to [catalog-history.md](catalog-history.md).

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
| E128227 | http-body-read-without-size-bound      | implemented | 3.5/5 | 2026-12-18 |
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
| E128135 | span-reduction-loop                   | implemented | n/a   | 2026-12-18 |
| E128255 | elementwise-span-loop                  | implemented | n/a   | 2026-12-18 |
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
| E128368 | unfiltered-cancellation-loop-exit      | implemented | 4/5   | 2026-12-20 |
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
| E128379 | rsa-post-quantum-stopgap               | implemented | n/a   | 2026-12-16 |
| E128380 | record-secret-member                   | implemented | n/a   | 2026-12-16 |
| E128381 | unzeroed-secret-buffer                 | implemented | n/a   | 2026-12-16 |
| E128382 | remote-query-interpolation             | implemented | n/a   | 2026-12-16 |
| E128383 | odbc-connection-string-credentials     | implemented | n/a   | 2026-12-16 |
| E128384 | regex-replacement-value                | implemented | n/a   | 2026-12-16 |
| E128385 | placeholder-await                      | implemented | n/a   | 2026-12-16 |
| E128386 | blocking-wait-sync-function            | implemented | n/a   | 2026-12-16 |
| E128387 | task-run-single-log-call               | implemented | n/a   | 2026-12-16 |
| E128388 | add-idisposable-interface              | implemented | n/a   | 2026-12-16 |
| E128389 | call-dispose-true                      | implemented | n/a   | 2026-12-16 |
| E128390 | call-dispose-false                     | implemented | n/a   | 2026-12-16 |
| E128391 | suppress-finalize-sealed-type          | implemented | n/a   | 2026-12-16 |
| E128392 | seal-async-disposable                  | implemented | n/a   | 2026-12-16 |
| E128393 | equals-not-null-when                   | implemented | n/a   | 2026-12-16 |
| E128394 | stored-exception-rethrow               | implemented | n/a   | 2026-12-16 |
| E128395 | arithmetic-wrap-before-widen           | implemented | n/a   | 2026-12-16 |
| E128396 | exception-message-without-exception    | implemented | n/a   | 2026-12-16 |
| E128397 | assembly-get-types-handler             | implemented | n/a   | 2026-12-16 |
| E128398 | wall-clock-elapsed                     | implemented | n/a   | 2026-12-16 |
| E128399 | struct-equality-without-equatable      | implemented | 5/5   | 2026-12-17 |
| E128400 | generic-switch-boxes-nullable-and-enum | implemented | 4/5   | 2026-12-17 |
| E128401 | inline-interpolated-throw              | implemented | 4/5   | 2026-12-17 |
| E128402 | throw-helper-missing-doesnotreturn      | implemented | 3/5   | 2026-12-17 |
| E128403 | decimal-getbits-allocates-array        | implemented | 4/5   | 2026-12-17 |
| E128404 | convert-changetype-in-loop             | implemented | 3/5   | 2026-12-17 |
| E128405 | expression-compile-in-generic-code     | implemented | 3/5   | 2026-12-17 |
| E128406 | stackalloc-bitconverter-roundtrip      | implemented | 3/5   | 2026-12-17 |
| E128407 | biginteger-128bit-conversion           | implemented | 3/5   | 2026-12-17 |
| E128408 | getoradd-factory-captures-argument     | implemented | 4/5   | 2026-12-17 |
| E128409 | non-generic-enumerator-boxing          | implemented | 3/5   | 2026-12-17 |
| E128410 | generic-virtual-method-hot-path        | implemented | 3/5   | 2026-12-17 |
| E128411 | async-valuetask-after-sync-work        | implemented | 2/5   | 2026-12-18 |
| E128412 | required-json-constructor-parameter    | implemented | 3/5   | 2026-12-18 |
| E128413 | httpclient-timeout-vs-pipeline-timeout | implemented | 4/5   | 2026-12-18 |
| E128414 | jsonelement-parse                      | implemented | 4/5   | 2026-12-18 |
| E128415 | stringbuilder-movechunks-snapshot      | implemented | 4/5   | 2026-12-19 |
| E128416 | ipaddress-isvalid-discarded            | implemented | 4/5   | 2026-12-19 |
| E128417 | common-prefix-length-loop              | implemented | 4/5   | 2026-12-19 |
| E128418 | indexofany-search-loop                 | implemented | 4/5   | 2026-12-19 |
| E128419 | closed-type-json-inference             | implemented | 3/5   | 2026-12-19 |
| E128420 | hybridcache-missing-options            | implemented | 3/5   | 2026-12-19 |
| E128421 | bound-options-property-type            | implemented | 4/5   | 2026-12-20 |
| E128422 | cache-file-written-in-place            | implemented | 4/5   | 2026-12-20 |
| E128423 | findnode-tie-break                     | implemented | 4/5   | 2026-12-20 |
| E128424 | unlinked-timeout-token                 | implemented | 3/5   | 2026-12-20 |
| E128425 | benchmark-constructor-setup            | implemented | 3/5   | 2026-12-20 |
| E128426 | async-fast-path-ignores-canceled-token | implemented | 3/5   | 2026-12-20 |
| E128427 | faulted-single-flight-entry            | implemented | 3/5   | 2026-12-20 |
| E128428 | fixture-missing-early-return           | implemented | 4/5   | 2026-12-24 |
| E128429 | process-kill-catch                   | implemented | 4/5   | 2026-12-26 |
| E128430 | concurrent-dictionary-count-gate     | implemented | 4/5   | 2026-12-26 |
| E128431 | json-context-http-options-mismatch   | implemented | 4/5   | 2026-12-26 |
| E128432 | minimal-api-result-wrapper           | implemented | 4/5   | 2026-12-26 |
| E128433 | extension-indexer-array-or-string    | implemented | 3/5   | 2026-12-28 |
| E128434 | enumerable-extension-indexer-loop    | implemented | 3/5   | 2026-12-28 |
| E128435 | switch-statement-missing-union-case  | implemented | 3/5   | 2026-12-28 |
| E128436 | union-switch-missing-null-arm        | implemented | 3/5   | 2026-12-28 |
| E128437 | union-json-classifier                | implemented | 3/5   | 2026-12-28 |
| E128458 | ring-buffer-snapshot-copy            | implemented | 4/5   | 2026-12-28 |
| E128459 | logging-provider-min-level           | implemented | 4/5   | 2026-12-28 |
| E128460 | task-fromresult-valuetask            | implemented | 3/5   | 2026-12-28 |
| E128461 | pipe-reader-json-deserialization     | implemented | 3/5   | 2026-12-30 |
| E128462 | direct-utf8-json-serialization       | implemented | 3/5   | 2026-12-30 |
| E128464 | task-wheneach-item-discarded         | implemented | 3/5   | 2026-12-30 |
| E128465 | bounded-channel-trywrite-discarded   | implemented | 3/5   | 2026-12-30 |
| E128466 | channel-writer-never-completed       | implemented | 3/5   | 2026-12-30 |
| E128467 | parallel-body-collection-mutation    | implemented | 3/5   | 2026-12-30 |
| E128468 | value-task-source-post-completion    | implemented | 3/5   | 2026-12-30 |
| E128469 | whenany-drain-loop                   | implemented | 3/5   | 2026-12-30 |
| E128470 | wait-registration-execution-context | implemented | 3/5   | 2026-12-30 |
| E128471 | keyed-http-client-transient          | implemented | 3/5   | 2026-12-30 |
| E128472 | http-json-fast-path-options          | implemented | 3/5   | 2026-12-30 |
| E128473 | utf8-text-result-default-status     | implemented | 3/5   | 2026-12-30 |
| E128474 | typed-header-collection-count       | implemented | 3/5   | 2026-12-30 |
| E128475 | frozen-conversion-source-comparer    | implemented | 3/5   | 2026-12-30 |
| E128476 | alternate-lookup-comparer-support    | implemented | 3/5   | 2026-12-30 |
| E128477 | per-byte-hex-loop                    | implemented | 3/5   | 2026-12-30 |
| E128481 | regex-match-count                    | implemented | 3/5   | 2026-12-30 |
| E128482 | route-group-antiforgery-conflict     | implemented | 3/5   | 2026-12-30 |
| E128483 | discarded-task-filtered-catch        | implemented | 5/5   | 2027-01-01 |

E128154 also checks `IOptionsSnapshot<T>` on a singleton constructor. E128196
checks direct writes to read-only JSON presets. E128216 includes unbounded
`BlockingCollection<T>` constructors.

## ID Maps And Owned Shapes

The guidance-document ID ranges, the FIPS set, the proof-test sweep, and the
rejected-shape table outgrew this file. They live in
[catalog-id-maps.md](catalog-id-maps.md).

The AI-assisted technical debt notes moved to
[catalog-id-maps.md](catalog-id-maps.md).
