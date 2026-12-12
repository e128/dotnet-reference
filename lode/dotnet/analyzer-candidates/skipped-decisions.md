# Analyzer Candidates: Skipped Decisions
confidence: high
*Updated: 2026-12-12T15:48:20Z*

The settled side of the open register. A skipped row keeps `/analyzer` from reporting the same idea twice. Each decision names the reason and the installed rule or the site count that settled it. The open side lives in [index.md](index.md), and the shipped rules live in [catalog.md](catalog.md). The 2026-12-06 batch decisions live in [skipped-decisions-batch-2.md](skipped-decisions-batch-2.md).

## SharpSource SS066: Disposable Field Not Disposed

**Pattern**: a field whose type implements `IDisposable` that the containing type never disposes.

**Why skipped**: the rule cannot see ownership, and none of its five hits is a real leak. `PugFetcher._browserFetcher` is an injected singleton the container owns. `MhtmlConversionTests._fixture` is an xUnit class fixture the test host owns. `ComfyUIServerSupervisor._ensureTask` is a `Task`, whose disposal throws while the task is incomplete. `ComfyUIServerSupervisor._process` stays undisposed on purpose while an ensure is in flight, because a concurrent reader calls `HasExited`, which throws after disposal, and the `SafeHandle` finalizer releases the handle. `OllamaVisionClassifier._visionClient` is disposed through an `as IDisposable` cast the rule cannot follow. The consumer repository sets `dotnet_diagnostic.ss066.severity = none` with this cause.

**Evidence**: 5 sites across `src/` and `tests/`, measured 2026-12-12 by the analyzer-strictness-audit Phase 2 sweep. Zero genuine findings.

**Source**: `analyzer config 2026-12-12` (analyzer-strictness-audit Phase 2)

## SharpSource SS039: Enum Without Default Value

**Pattern**: an enum whose zero value is not named `None` or `Unknown`.

**Why skipped**: the rule encodes a naming preference, not a defect. Every one of the 50 enums gives 0 a meaningful name: `FetchMode.HttpBasic`, `ColorMode.Auto`, `ColumnAlignment.Left`, `InboxItemKind.AssignedWorkItem`. Renaming those members would make each default less clear. Adding a second member at 0 would make `default(Enum)` ambiguous. The consumer repository sets `dotnet_diagnostic.ss039.severity = none` with this cause.

**Evidence**: 50 enum declarations in `src/`, measured 2026-12-12 by the analyzer-strictness-audit Phase 3 sweep. Zero genuine findings.

**Source**: `analyzer config 2026-12-12` (analyzer-strictness-audit Phase 3)

## Roslynator RCS1250: Use Implicit Or Explicit Object Creation

**Pattern**: `new TypeName(...)` where the target type already fixes `TypeName`.

**Why skipped**: the rule duplicates IDE0090, which every project already configures through `csharp_style_implicit_object_creation_when_type_is_apparent`. It also blocks every build with ROS0003 until `roslynator_object_creation_type_style` is set, so its first configured run reported 699 sites that the existing style option already governs. The consumer repository sets `dotnet_diagnostic.rcs1250.severity = none` with this cause.

**Evidence**: 699 sites across the solution, measured 2026-12-12 by the analyzer-strictness-audit Phase 3 sweep. Zero findings that IDE0090 does not already own.

**Source**: `analyzer config 2026-12-12` (analyzer-strictness-audit Phase 3)

## SonarAnalyzer S4040: Strings Should Be Normalized To Uppercase

**Pattern**: a `ToLowerInvariant()` or `char.ToLowerInvariant()` call.

**Why skipped**: all 7 sites lowercase on purpose. Kebab-case file names, RFC 3986 URL hosts, file extensions, and rank-folded keywords are required to be lowercase output. Each site already calls the invariant method, so the Turkish-I hazard the rule targets does not apply. Uppercasing would change user-visible file names, hosts, and keywords. The consumer repository sets `dotnet_diagnostic.s4040.severity = none` with this cause.

**Evidence**: 7 sites in `src/`, measured 2026-12-12 by the analyzer-strictness-audit Phase 3 sweep. Zero genuine findings.

**Source**: `analyzer config 2026-12-12` (analyzer-strictness-audit Phase 3)

## SonarAnalyzer S1227: Break Statement In A Loop

**Pattern**: a `break` statement inside a loop rather than inside a switch section.

**Why skipped**: the recommended rewrite replaces every `break` with a flag variable, an extracted method, or a LINQ query. At all 42 sites the direct loop exit is the clearest form, and the rewrite hides the exit condition. The consumer repository sets `dotnet_diagnostic.s1227.severity = none` with this cause.

**Evidence**: 42 sites (36 `src/`, 6 `tests/`), measured 2026-12-12 by the analyzer-strictness-audit Phase 3 sweep. Zero genuine findings.

**Source**: `analyzer config 2026-12-12` (analyzer-strictness-audit Phase 3)

## Inline `new Option<T>(...)` Inside `Command.Create()`

**Pattern**: `System.CommandLine` `Option<T>` instances created inline inside the `Create()` method body. A static readonly field at the type level is reusable across unit tests and follows the PascalCase convention for static members.

**Why skipped**: style only, score 2/5. A Roslyn fix is possible, but the analyzer would report a convention that most projects follow.

**Evidence**: 1 site in a consumer repository, refactored on 2026-05-26.

**Source**: `analyzer-scout 2026-07-16` (code-review-2026-05-26)

## HttpClient Per-Request Instantiation

**Pattern**: `new HttpClient()` inside a method that runs many times, instead of `IHttpClientFactory`, a singleton `HttpClient`, or an `AddHttpClient` registration.

**Why skipped**: E128004 already flags the zero-arg form. No real handler-arg evidence exists in the consumer repository. The one candidate site is a sanctioned custom-handler exception.

**Evidence**: zero occurrences in the consumer repository. Score 4 (frequency 2, coverage gap 1, expressibility 1, value 1).

**Source**: `analyzer discover 2026-08-11`

## Two Boolean Fields Encoding One State

**Pattern**: two `bool` members the caller must keep in sync, such as `IsComplete` with `IsSuccess`, or a flag beside a nullable snapshot.

**Why skipped**: E128218 already reports the implicit state machine shape at `error`. Commit 3dd5c99fd and commit 7d7de220d are findings from that rule, so a second rule would double-report.

**Source**: `analyzer-scout 2026-11-10` (session repeat)

**Closed 2026-11-29.** The `explicit-state-machines` audit in the consumer repository found E128218 missed a separate-site lifecycle pair and a nullable-plus-bool union. The rule owns both shapes, plus a two-member bool pair. The detector families and their limits live in [implicit-state-machine-rule.md](../implicit-state-machine-rule.md). The paired co-write shape stays skipped because that rule owns it, and the widened rule covers all three.

## Disposable Local From a Factory Call

**Pattern**: `var x = await factory.GetConnectionAsync(ct)` with no `using` or `await using`.

**Why skipped**: E128286 owns the shape. Commit 2381b8535 fixed 6 sites from a review, and 11 suppression sites declare ownership transfer. The remaining work is the ownership declaration, not a rule.

**Source**: `analyzer-scout 2026-11-10` (fix 2381b8535)

## Struct Equality Guards Lost to a Union Relaxation

**Pattern**: `.globalconfig` sets `ca1815`, `ca2231`, and `ss017` to `none` so one union declaration compiles, which drops the struct equality guards for every value type in the repo. A rule would restore them by firing only on a hand-written `struct` or `record struct` that neither declares a union nor generates equality members.

**Why skipped**: score 2.5/5, below the bar. Frequency is 0, because the consumer repository holds one plain `struct`, and it implements `IEquatable` on purpose. Every other value type is a `record struct`, which generates the members the three rules ask for. The cheaper fix is two scoped suppressions: one around the union declaration, and one on that struct, which overloads no `operator ==` on purpose. That restores the guard repo-wide at the cost of a few lines. Re-score when a second hand-written struct lands without equality members, or when a second union declaration appears.

**Source**: `session 2026-11-13` (net11-upgrade close)

## JSON Enumerator Without a `using` Declaration

**Pattern**: `foreach (var x in element.EnumerateArray())` or
`element.EnumerateObject()` with no `using` declaration over the enumerator.

**Why skipped**: the enumerator releases nothing, and `foreach` already disposes
it. `JsonElement.ArrayEnumerator.Dispose()` and
`JsonElement.ObjectEnumerator.Dispose()` both set `_curIdx = _endIdxOrVersion`,
which only marks the cursor finished. Both types implement
`System.IDisposable`, so the compiler disposes the hidden enumerator local. The
`using` declaration is correct but redundant, and a rule would report correct
code.

**Evidence**: a consumer repository moved 7 sites to a `using` declaration.
Four direct `foreach` calls over an enumerator remain today, 3 of them in
one test file (as of 2026-11-13). Both `Dispose`
bodies were checked against the runtime source on 2026-11-13.

**Source**: `analyzer discover --from-commits 2026-11-10`

## `AsReadOnly()` In A Property Getter

**Pattern**: a property getter returns `_items.AsReadOnly()` and allocates a new
`ReadOnlyCollection<T>` on every access.

**Why skipped**: E128058 and E128060 require `.AsReadOnly()` in exactly this
getter shape. A second rule would report the code the shipped rules demand. The
allocation is the price of the guard those rules buy.

**Evidence**: 10 getter sites in a consumer repository (as of 2026-11-14), including
`Names.SelectedNames` and `SynthesisOptions.Priors`.

**Source**: Tier 2 register triage, 2026-11-14

## Initializer Value Stability

An analyzer reads an initializer as a later value with no write check. Score 2/5: `FipsSymbolHelpers.ResolveInitializer` owns the check, and E128133 and the FIPS rules call it. Source: the 2026-12-02 invariant audit.

## Shapes With an Installed Owner

The BlazingFastDotnet skill guide lists each shape below. An installed rule
already reports it, and `AnalysisLevel=latest-all` enables that rule in build.

| Shape | Owner |
| ----- | ----- |
| A lambda that captures an outer local where a `static` lambda takes the state | IDE0320, "Make anonymous function static" |
| `lock` on a plain `object` field instead of `System.Threading.Lock` | IDE0330, "Use `System.Threading.Lock`" |
| `response.Headers["Content-Type"]` instead of the typed property | The ASP.NET Core analyzer titled "Use IHeaderDictionary properties instead of indexer" |
| A `RequestDelegate` that returns `Task<T>` | The ASP.NET Core analyzer titled "Do not return a value from RequestDelegate" |

**Evidence**: the installed SDK style configuration sets both IDE rules to
warning. Both ASP.NET Core analyzer titles come from
`Microsoft.AspNetCore.App.Analyzers.dll` in the installed ref pack. Checked on
2026-11-17.

**Source**: BlazingFastDotnet skill guide, read 2026-11-17

## Declined from the .NET 11 Band

The net11-upgrade close on 2026-11-13 checked each shape below and declined it. The conversion shapes that clear the bar live in [net11-conversion-sweep.md](net11-conversion-sweep.md).

| Shape | Reason |
| ----- | ------ |
| `EqualityComparer<T>.Create` over a hand-rolled `IEqualityComparer<T>` | One implementation in a consumer repository, and it compares natural-sort keys rather than selecting one. `Create` takes a key selector only. Score 2. |
| `Type.GetNullableUnderlyingType()` over `Nullable.GetUnderlyingType` or `typeof(Nullable<>)` reflection | Zero sites in a consumer repository. The .NET 11 behavior change touches a custom `Type` subclass only, and no such type exists here. Score 2.5. Re-score when a reflection helper lands. |
| `Process.TryGetProcessById` over a `try`/`catch` around `Process.GetProcessById` | Zero sites. Score 2. |
| `Enumerable.LeftJoin` over `GroupJoin` plus `DefaultIfEmpty` | Zero sites. Score 2. |
| A direct open-generic `JsonConverter` over a `JsonConverterFactory` | Zero `JsonConverterFactory` implementations. Score 2. |
| A source conversion for runtime async | The switch is assembly level, and the bad async shapes already report. CS1998 owns an `async` body with no `await`, E128007 owns `async void`, E128008 owns sync-over-async, and the task-run rule owns a `Task.Run` wrapper. No rule remains. |

## Project File Shapes From Slopwatch

**Pattern**: a project file that adds `NoWarn`, sets
`TreatWarningsAsErrors` to `false`, sets `Nullable` to `disable`, leaves
`WarningsAsErrors` empty, or bypasses Central Package Management with a
`VersionOverride` attribute or an inline `Version` attribute.

**Why skipped**: a Roslyn `DiagnosticAnalyzer` receives a `Compilation`. It
reads source files and additional files. The producing project file is not an
automatic input. Explicit MSBuild properties or additional files can bridge
that boundary. E128062 reads an xUnit constant named `ReferenceAssemblies`, so
it is no precedent for project-file access. A project-file guard belongs in a
script or an MSBuild target that fails the build.

**Evidence**: slopwatch rules SW005 and SW006 implement these checks against
`*.csproj`, `*.props`, and `*.targets` files. The repository already routes
dependency questions through `scripts/deps-graph.sh` and
`scripts/nuget-heat-map.sh`.

**Source**: [slopwatch-sweep.md](slopwatch-sweep.md), read 2026-11-18

## Slopwatch Baseline And Diff Scope

**Pattern**: a JSON baseline that hashes each finding, so a scan reports only
new slop, plus report filtering to the added and modified lines of a diff.

**Why skipped**: both mechanisms hold tool state, not a code shape. A
diff-scoped Roslyn report duplicates the IDE. A baseline lets a known defect
stay in the tree while the build passes, which conflicts with the repository
rule that a skip and a suppression each need a tracked reason.

**Source**: [slopwatch-sweep.md](slopwatch-sweep.md), read 2026-11-18

## NuGet Transitive Pinning

**Pattern**: transitive pinning can promote packages to explicit dependencies
in the generated `.nuspec` when a library is packed.

**Why skipped as a C# syntax rule**: score 2/5 (frequency 0, coverage gap 1,
expressibility 0, value 1). This idea has no verified defect site. Detection
needs evaluated MSBuild settings or the restored package graph, not C# syntax
or symbols. A Roslyn rule could read explicitly exposed inputs, but an MSBuild
target has direct access to the relevant settings.

**Consumer guidance**: the package README explains transitive pinning.
`E128TransitivePinningGuidance` prints a high-importance message before `Pack`
when central transitive pinning is enabled and the C# project emits package
dependencies. It skips design-time builds and non-packable projects. It also
skips `SuppressDependenciesWhenPacking=true`. This is not a warning or an error.
Enabled pinning alone does not prove that a transitive package was promoted.
A precise diagnostic needs the actual resolved pins and their pack behavior.
See [Package Layout](../analyzers/package-layout.md#transitive-pinning-guidance).

**Fix boundary**: never automatically add `PrivateAssets="all"`, disable
pinning, or remove a pin. Hiding a runtime dependency can leave consumers with
an older vulnerable version or a missing dependency.

**Other practices**:

- NuGet already reports a transitive downgrade as `NU1109`.
- NuGet Audit owns vulnerability detection. Auditing defaults to all dependencies
  when a project targets .NET 10 or later.
- A pin reason and removal condition belong in dependency review. A comment
  cannot prove that an upstream update makes a pin unnecessary.
- Global or per-project pinning is a scope decision, not an unconditional defect.

**Evidence**: `E128.Analyzers.targets` supplies the existing package-guard
mechanism. `E128.Analyzers.csproj` suppresses package dependencies when packing.
This exception rules out a blanket error for every packable project with pinning.

**Source**: maintainer proposal, evaluated 2026-11-19.
[NuGet CPM](https://learn.microsoft.com/nuget/consume-packages/central-package-management#transitive-pinning-and-pack),
[NuGet Audit](https://learn.microsoft.com/nuget/concepts/auditing-packages#configuring-nuget-audit),
and [NuGet Pack](https://learn.microsoft.com/nuget/reference/msbuild-targets#pack-scenarios).

## Declined Packages and Sweep Shapes

Every declined package, with its version and reason, lives in
[declined-packages.md](declined-packages.md). The 2026-11-27 vulnerability
sweep declined four shapes, with the reasons in [vulnerability-sweep-2026-11-27.md](vulnerability-sweep-2026-11-27.md).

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
