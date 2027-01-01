# Analyzer Candidates: Skipped Decisions
confidence: high
*Updated: 2027-01-01T17:03:03Z*

This file is the single record of shapes that a rule does not pursue.
A row is `declined` or `owned` by another rule or tool.
The open candidate queue lives in [index.md](index.md), and the shipped rules live in [catalog.md](catalog.md).
Declined packages live in [declined-packages.md](declined-packages.md).
When a candidate is skipped, remove it from index.md and add its row here.

## Skipped Decisions

| Pattern | Outcome | Reason and evidence | Source |
|---------|---------|---------------------|--------|
| SharpSource SS066: field of an IDisposable type never disposed | declined | Rule cannot see ownership. 5 sites, zero real leaks: container singleton, xUnit fixture, Task, process in flight, cast to IDisposable. Consumer sets ss066 to none. | analyzer config 2026-12-12 (Phase 2) |
| SharpSource SS039: enum zero value not named None or Unknown | declined | Naming preference, not a defect. 50 enums give zero a meaningful name. Consumer sets ss039 to none. | analyzer config 2026-12-12 (Phase 3) |
| Roslynator RCS1250: new TypeName where the target type fixes it | declined | Duplicates IDE0090. 699 sites already governed by csharp_style_implicit_object_creation_when_type_is_apparent. Consumer sets rcs1250 to none. | analyzer config 2026-12-12 (Phase 3) |
| SonarAnalyzer S4040: lowercase text normalized to uppercase | declined | 7 sites lowercase on purpose: kebab names, URL hosts, extensions, keywords. Invariant calls already used. Consumer sets s4040 to none. | analyzer config 2026-12-12 (Phase 3) |
| SonarAnalyzer S1227: break inside a loop | declined | 42 sites where a direct loop exit is clearest. A rewrite hides the condition. Consumer sets s1227 to none. | analyzer config 2026-12-12 (Phase 3) |
| Inline new Option<T> inside Command.Create() | declined | Style only, score 2/5. A rule would report a common convention. | analyzer-scout 2026-07-16 |
| HttpClient per-request instantiation | declined | E128004 owns the zero-arg form. No handler-arg site, and the one candidate is a sanctioned custom-handler exception. Score 4 with zero occurrences. | analyzer discover 2026-08-11 |
| Two bool fields encoding one state | owned | E128218 owns the implicit state machine shape. It also covers the lifecycle pair and the nullable-plus-bool union. | analyzer-scout 2026-11-10 |
| Disposable local from a factory call | owned | E128286 owns the shape. 6 sites fixed in 2381b8535. 11 suppressions declare ownership transfer. | analyzer-scout 2026-11-10 |
| Struct equality guards lost to a union relaxation | declined | Score 2.5/5. One plain struct implements IEquatable on purpose. Two scoped suppressions cost less. Re-score at a second struct or union. | session 2026-11-13 |
| JSON enumerator without a using declaration | declined | foreach disposes the hidden enumerator. Dispose only marks the cursor finished. 7 sites moved. | analyzer discover 2026-11-10 |
| AsReadOnly() in a property getter | declined | E128058 and E128060 require this getter shape. 10 sites have the allocation as the cost of the guard. | Tier 2 register triage 2026-11-14 |
| Initializer value stability check | declined | Score 2/5. FipsSymbolHelpers.ResolveInitializer owns the check. E128133 and the FIPS rules call it. | invariant audit 2026-12-02 |
| Lambda captures an outer local where a static lambda takes the state | owned | IDE0320 Make anonymous function static. | BlazingFastDotnet read 2026-11-17 |
| lock on a plain object field instead of System.Threading.Lock | owned | IDE0330 Use System.Threading.Lock. | BlazingFastDotnet read 2026-11-17 |
| response.Headers["Content-Type"] instead of the typed property | owned | ASP.NET Core analyzer Use IHeaderDictionary properties instead of indexer. | BlazingFastDotnet read 2026-11-17 |
| RequestDelegate returns Task<T> | owned | ASP.NET Core analyzer Do not return a value from RequestDelegate. | BlazingFastDotnet read 2026-11-17 |
| EqualityComparer<T>.Create over a hand-rolled IEqualityComparer<T> | declined | Score 2. One implementation compares natural-sort keys. Create takes a key selector only. | net11-upgrade close 2026-11-13 |
| Type.GetNullableUnderlyingType over Nullable.GetUnderlyingType reflection | declined | Score 2.5. Zero sites. The behavior change touches a custom Type subclass only. Re-score when a reflection helper lands. | net11-upgrade close 2026-11-13 |
| Process.TryGetProcessById over try/catch around GetProcessById | declined | Score 2. Zero sites. | net11-upgrade close 2026-11-13 |
| Enumerable.LeftJoin over GroupJoin plus DefaultIfEmpty | declined | Score 2. Zero sites. | net11-upgrade close 2026-11-13 |
| Direct open-generic JsonConverter over a JsonConverterFactory | declined | Score 2. Zero JsonConverterFactory implementations. | net11-upgrade close 2026-11-13 |
| Source conversion for runtime async | declined | Assembly-level switch. CS1998, E128007, E128008, and the task-run rule own the bad async shapes. | net11-upgrade close 2026-11-13 |
| Project file with NoWarn, disabled warnings-as-errors, Nullable disable, or inline CPM Version | declined | A DiagnosticAnalyzer does not read the project file. Slopwatch SW005 and SW006 own project-file checks. A script or MSBuild target enforces them. | slopwatch-sweep read 2026-11-18 |
| JSON baseline with hashed findings and diff-scoped report | declined | Tool state, not a code shape. A baseline lets known defects pass the build. | slopwatch-sweep read 2026-11-18 |
| NuGet transitive pinning promoted into the packed nuspec | declined | Score 2/5. Needs evaluated MSBuild settings or the restored package graph. See [NuGet Transitive Pinning](#nuget-transitive-pinning). | maintainer proposal 2026-11-19 |
| Base64 span conversion E128252 | declined | Rule shipped in 3.5.0 and was removed in 3.5.1. It flagged sound code: 5 consumer sites need the string that Convert returns. | session friction 2026-11-19 |
| Whole-compilation duplicate code detector | declined | Score 2/5. Needs a whole-compilation fragment registry and a cross-type extract refactor. Boilerplate repeats are noisy. | session idea 2026-11-30 |
| Constant Uri allocated per call | declined | No measurable win: 20.61 us before and 23.82 us after on the same harness. | BlazingFastDotnet performance pass 2026-11-25 |
| E128049: verify the suppression justification claim | declined | The compiler filters a pragma suppression after the analyzer reports. One compilation cannot see another assembly registration. Four stale reasons are a comment cleanup. | client triage 2026-12-18 |
| E128093: walk caller chains to a synchronous-only contract | declined | No whole-program call graph. External callers and multi-caller helpers give no safe answer. A justified pragma covers it. | client triage 2026-12-18 |
| Sonar S6585 rejects a culture-invariant ISO-8601 format | owned | S6585 owns the shape. The standard s specifier with a literal Z is the workaround. | session friction 2026-11-26 |
| CA1508 and E128221 reject the obvious union read | owned | CA1508 is an SDK rule with no per-shape exemption. E128221 owns union reads. | session friction 2026-12-05 |
| TextRemovalRule threshold is not a required parameter | declined | The type is local to the consumer repository. A package rule would match a name no other consumer uses. | text-audit-ablation sweep 2026-12-04 |
| Unparenthesized await replaces a receiver | declined | The repository helper FixSyntax.WrapAwaitReceiver owns the shape. AwaitExpressionConstructionTests fails on an outside construction. | session fix 2026-12-01 |
| DI-registered type has a non-public constructor | declined | An analyzer cannot see the registration list. DependencyInjectionTests validates the real registration. | text-audit-ablation sweep 2026-12-04 |
| Path guard flattens a multi-segment leaf with Path.GetFileName | owned | E128222 and its fixer. | capture triage 2026-12-23 |
| Regex over untrusted input with unbounded backtracking | owned | E128011, E128013, E128014, E128265, MA0009, MA0110. | capture triage 2026-12-23 |
| Private helper declared with a concrete collection type | owned | CA1859. | capture triage 2026-12-23 |
| Repo-wide analyzer relaxation for one union declaration | declined | Two scoped suppressions cost less. See the struct equality row above. | capture triage 2026-12-23 |
| Caching a degraded result and writing a shared cache file in place | owned | E128422 and E128427. | capture triage 2026-12-23 |
| Symlinked occupant reads as absent in a link-aware guard | declined | Library-specific helper contract. No static source shape. | capture triage 2026-12-23 |
| Probe or scratch class written into library code | declined | Workflow rule. Not a code shape. | capture triage 2026-12-23 |
| Comment claims behavior that the body does not show | declined | Documentation practice. No analyzer signal. | capture triage 2026-12-23 |
| Expected failure returned as a thrown exception | declined | Architecture preference. Exceptions are a valid contract. | capture triage 2026-12-23 |
| Audit rules made redundant by a new runtime band | declined | Maintenance workflow. | capture triage 2026-12-23 |
| E128287 fires on a library-owned process-global instance | declined | The library owns the lifetime. A static rule cannot see the contract. | capture triage 2026-12-23 |
| S109 and S2339 leave a constant table unbuildable | declined | Two third-party rules conflict. Resolve in consumer configuration. | capture triage 2026-12-23 |
| Style selector names a control type that was replaced | declined | UI style selector. No Roslyn code shape. | capture triage 2026-12-23 |
| One resource cap shared across unrelated pipeline callers | declined | Application design. | capture triage 2026-12-23 |
| Rerun every test class after a shared fixture shrinks | declined | Test workflow. | capture triage 2026-12-23 |
| Per-channel color fuzz tolerance check | declined | Domain algorithm detail. | capture triage 2026-12-23 |
| Unsupported markup tag leaks to plain output | declined | Parser behavior specific to the domain. | capture triage 2026-12-23 |
| Inverting a nullable comparison guard | declined | Current code is sound. Only a manual rewrite introduces the bug. | capture triage 2026-12-23 |
| Delete cache state keyed by content hash | declined | Domain state design. | capture triage 2026-12-23 |
| Triage stream omits a local capture source | declined | Domain design. | capture triage 2026-12-23 |
| Console logging provider missing from a CLI | declined | Application policy. Many registration styles. | capture triage 2026-12-23 |
| Warning IDE diagnostic left at warning | declined | Configuration workflow. | capture triage 2026-12-23 |
| Style option severity suffix hides a diagnostic row | declined | Editorconfig semantics. A config check belongs in tooling. | capture triage 2026-12-23 |
| Plan fix pattern recorded outside the register | declined | Workflow. | capture triage 2026-12-23 |
| One config option with two limits | declined | Design principle. | capture triage 2026-12-23 |
| Utf8JsonReader property match ignores depth | declined | Domain logic. The intended depth is not static. | capture triage 2026-12-23 |
| App-wide DisableCsrfProtection key for one endpoint | declined | Config policy. The antiforgery rows in the open register own code shapes. | capture triage 2026-12-23 |
| Dictionary<TKey, bool> used only for membership | declined | Score 2/5. Proving values carry no meaning needs local dataflow. | capture triage 2026-12-23 |
| Wrapper type missing from a JsonSerializerContext | declined | IL2026 and IL3050 own AOT. Reflection fallback works otherwise. | capture triage 2026-12-23 |
| Collection initializer without capacity | declined | Four sites are test fixtures. Collection expressions replace the shape. Recheck at a production hot path. | web sweep 2026-12-18 |
| PasswordSignInAsync with lockoutOnFailure false | declined | No Identity consumer, so no site to protect. Recheck when a consumer adds Identity. | web sweep 2026-12-18 |
| Chaos strategy added with no guard | declined | Guard policy belongs to the application. A static check cannot separate a dev-only registration from a leak. Expressibility 0. | web sweep 2026-12-18 |
| Custom type in interpolation lacks ISpanFormattable | declined | Reports every custom ToString in a message. 5 overrides, none on a measured hot path. | web sweep 2026-12-18 |
| Retry ShouldHandle covers non-transient outcomes | declined | Retry policy depends on the endpoint. HCR041 and HCR043 own unsafe-method retry. Zero sites. | web sweep 2026-12-18 |
| Output cache tag eviction missing | declined | Cross-handler invalidation is application policy. | web sweep 2026-12-18 |
| MapShortCircuit absent for static endpoints | declined | Absence heuristic and application policy. | web sweep 2026-12-18 |
| Synchronous BackgroundService warmup | declined | Framework behavior change with no source shape. | web sweep 2026-12-18 |
| ObjectPool of JsonSerializer | declined | JsonSerializer is static in .NET 11. | web sweep 2026-12-18 |
| Global rate-limit partition and 429 test | declined | Application policy. | web sweep 2026-12-18 |
| OpenIddict PKCE and development certificates | declined | Enforcement and certificate policy belong to each client. | web sweep 2026-12-18 |
| Request bound directly to an entity type | declined | Type-role heuristic with no reliable signal. | web sweep 2026-12-18 |
| Default timeout, ConnectTimeout, and MaxConnectionsPerServer | declined | Values depend on the downstream service. | web sweep 2026-12-18 |
| await Task.WhenAll surfaces one exception | declined | Reading InnerExceptions is caller policy. | web sweep 2026-12-18 |
| Task.WhenEach loop stops at the first fault | declined | Fail-fast is a valid choice. | web sweep 2026-12-18 |
| JsonSerializerOptions.Strict for external input | declined | Contract policy. | web sweep 2026-12-18 |
| Unsigned bounds guard rewrite | declined | Not equivalent when the index expression overflows. | web sweep 2026-12-18 |
| Collection expression with(capacity:) | declined | No measured defect. The compiler sizes spreads of sized sources. | web sweep 2026-12-18 |
| AsParallel() over a small or lightweight workload | declined | Speed depends on workload and hardware. | web sweep 2026-12-18 |
| GeneratedRegex with RegexOptions.NonBacktracking | declined | The generator fallback keeps the runtime option. SYSLIB1044 reports at Info. | web sweep 2026-12-18 |
| ToFrozenDictionary over random integer or Guid keys | declined | Key distribution is a runtime property. | web sweep 2026-12-18 |
| Mutable object inserted as a hashed collection key | declined | Mutation follows the insert. A rule cannot prove the key changes. | web sweep 2026-12-18 |
| Cookie-authenticated JSON endpoint with no antiforgery metadata | declined | Trust policy and test surfaces are not separable statically. | web sweep 2026-12-18 |
| Sync versus async file I/O selection | declined | Depends on latency or concurrency. | web sweep 2026-12-18 |
| FileOptions.SequentialScan and buffer-size tuning | declined | Effect depends on file system and size. | web sweep 2026-12-18 |
| JsonSourceGenerationMode.Serialization | declined | Fast-path eligibility depends on options and overloads across the assembly. | web sweep 2026-12-18 |
| Catch-log-rethrow at every layer | declined | Logging boundaries are application design. | web sweep 2026-12-18 |
| Large JSON payload deserialized into List<T> | declined | Payload size and memory budget are deployment policy. | web sweep 2026-12-18 |
| Utf8JsonReader as a default parser | declined | The reader fits only measured bottlenecks on very large input. | web sweep 2026-12-18 |
| Drop an empty PropertyGroup from a new project file | declined | Project-file style. A Roslyn analyzer does not read the project file. Slopwatch SW005 owns this shape. | review 2026-12-31 |
| Retarget literal source paths in tests in the same commit as the move | declined | Rename workflow. A rule cannot see a commit boundary. | review 2026-12-31 |
| Resolve shared test fixtures from the solution root instead of the caller project directory | declined | Test infrastructure design. The lookup depends on the build output layout. | review 2026-12-31 |
| Extract a shared pipeline finish path onto the base converter | declined | Duplication refactor. Not a rule shape. | review 2026-12-31 |
| Do not keep a downstream-only helper on a shared library base class | declined | Cross-project API design. A single compilation cannot prove the consumers. | review 2026-12-31 |
| Do not name a library activity source after one consumer app | declined | Naming preference. | review 2026-12-31 |
| Keep library tests with the library project | declined | Test project layout. An architecture test or workflow owns it. | review 2026-12-31 |
| Use TempDir instead of a second temp-dir helper | declined | Test helper duplication. The shared helper is consumer-specific. | review 2026-12-31 |
| Avoid redundant anti-vacuity assertions | declined | Test style. The extra assertion is valid and does not change the result. | review 2026-12-31 |
| Write converted text through one base helper for pipeline and extraction converters | declined | Duplication refactor. | review 2026-12-31 |
| When a pixel signature is unavailable, treat the pair as not near rather than near | declined | Domain similarity logic. The missing-signature meaning depends on the duplicate policy. | review 2026-12-31 |
| When classification is disabled for duplicate gating, read cached metadata but never invoke the classifier | declined | Domain contract. No static link joins the cached path and the classifier call. | review 2026-12-31 |
| A background classification catch must cover the same failure set as the classification path it wraps | declined | The rule needs an exception set across methods. | review 2026-12-31 |
| Reuse existing path containment helpers instead of copying guard logic | declined | Design and consumer-specific helper. E128222 and E128263 own the path guards. | review 2026-12-31 |
| Write backend output to a temp sibling before moving over the target | declined | The backend process writes the output path. No static link reaches a partial file. E128422 owns in-place state writes. | review 2026-12-31 |
| Expand leading tilde in configured process executable paths | declined | The path comes from runtime configuration. A literal-only rule has little value. | review 2026-12-31 |
| Bound test process waits and keep helper scripts inside the temp directory | declined | Test hygiene. E128099 owns untimed waits and E128206 owns empty spin loops. | review 2026-12-31 |
| Anchor timestamp header stamps to the header line | declined | Tooling regex correction. Document stamping has no Roslyn code shape. | review 2026-12-31 |
| Anchor the read sentinel root to the project root, not the process working directory | declined | Hook workflow. The sentinel path belongs to the hook contract. | review 2026-12-31 |
| Filter --not matches out of context lines as well as match lines | declined | Search CLI behavior. The context policy is domain logic. | review 2026-12-31 |
| Honor output mode flags in JSON output or reject the combination | declined | CLI output contract design. | review 2026-12-31 |
| Count file lines only when the report mode, sort, or JSON shape needs them | declined | The analyzer cannot see the runtime report mode. | review 2026-12-31 |
| Map regex match timeouts to an exit-2 diagnostic at the command boundary | declined | CLI error contract. | review 2026-12-31 |
| Convert ripgrep byte offsets to character indices before reporting a column | declined | External tool offset semantics. The conversion belongs to the search adapter. | review 2026-12-31 |
| Allow colon characters in explicit path-mode arguments | declined | CLI argument parsing domain logic. | review 2026-12-31 |
| Route external command argument assembly and replacement grammar through one adapter | declined | Tooling design duplication. | review 2026-12-31 |
| Share summary formats and mode literals through named helpers | declined | Output string design. No code defect. | review 2026-12-31 |
| Delete dead JSON events and record fields instead of carrying them | declined | Public schema. A compilation cannot prove zero external consumers. | review 2026-12-31 |
| Keep shared helper diagnostics free of a single caller's command name | declined | Shared-helper design and naming. | review 2026-12-31 |
| Use a nullable parser mode instead of a real enum value as the unset sentinel | declined | API design preference. Any enum value can be a valid selection. | review 2026-12-31 |
| File reread after a write in a test as a state assertion | owned | E128064 owns the write-then-read round trip. | review 2026-12-31 |
| Hand-built test paths with a silent return on a missing fixture | owned | E128428 owns the early return. | review 2026-12-31 |
| Catch around Process.Kill(entireProcessTree: true) with an incomplete exception filter | owned | E128429 owns the documented exception set. | review 2026-12-31 |
| Cancellation catch that reports a subprocess timeout without checking the caller token | owned | E128368 owns the unfiltered cancellation catch and E128424 owns the caller-token link. | review 2026-12-31 |
| Multidimensional array creation in performance-sensitive code | owned | CA1814 owns jagged-array preference. | review 2026-12-31 |
| ArgumentException message printed to a CLI error stream with the parameter suffix | owned | The open row "ArgumentException parameter suffix leaks into CLI diagnostics" owns it. | review 2026-12-31 |
| Plan gate regex that matches nested repo-root paths | owned | The deferred row "Regex path alternation lacks a left boundary anchor" owns it. | review 2026-12-31 |
| Clear a stale reload error after RefreshAsync succeeds | declined | Notification lifecycle in a view model. No static shape separates a recovering reload from a fresh one. Score 2/5. | capture triage 2027-01-01 |
| Keep synthesis success notification when prompt reload fails | declined | View model notification ordering. The contract is application policy. Score 2/5. | capture triage 2027-01-01 |
| Review plan, context, tasks, and full diff before rating each Phase 1 behavior | declined | Review process rule. Not a code shape. Score 0/5. | capture triage 2027-01-01 |
| Require the selected row to stay visible after every filtered reload | declined | Selection state is UI state. Current WatchApp.Gallery applies the check in ApplyImages and ApplyFilteringChange. Score 1/5. | capture triage 2027-01-01 |
| Wait for an in-flight timer callback before Stop returns | declined | Dispose synchronization design. Current ImageFileWatcher waits for the in-flight callback. Detection needs alias proof across the callback and Dispose. Score 2/5. | capture triage 2027-01-01 |

## NuGet Transitive Pinning

Transitive pinning can promote packages to explicit dependencies in the generated `.nuspec`.
A C# syntax rule cannot detect it: detection needs evaluated MSBuild settings or the restored package graph.
`E128TransitivePinningGuidance` prints a high-importance message before `Pack` when central transitive pinning is enabled and the project emits package dependencies.
It skips design-time builds, non-packable projects, and `SuppressDependenciesWhenPacking=true`.
Enabled pinning alone does not prove that a transitive package was promoted.
See [Package Layout](../analyzers/package-layout.md#transitive-pinning-guidance).

Never automatically add `PrivateAssets="all"`, disable pinning, or remove a pin.
Hiding a runtime dependency can leave consumers with an older vulnerable version or a missing dependency.
NuGet reports a transitive downgrade as `NU1109`, and NuGet Audit owns vulnerability detection.
A pin reason and removal condition belong to dependency review.

**Source**: maintainer proposal, evaluated 2026-11-19.
[NuGet CPM](https://learn.microsoft.com/nuget/consume-packages/central-package-management#transitive-pinning-and-pack),
[NuGet Audit](https://learn.microsoft.com/nuget/concepts/auditing-packages#configuring-nuget-audit),
and [NuGet Pack](https://learn.microsoft.com/nuget/reference/msbuild-targets#pack-scenarios).
