# Analyzer Package Adoption Context
*Updated: 2026-12-05T18:32:06Z*

## Problem

The repository ships E128.Analyzers and consumes ten third-party analyzer
packages. The NuGet ecosystem has newer packages in security, performance, and
reliability that the repository does not use. A package can add useful coverage
or a large number of duplicate errors. The plan needs evidence before adoption.

## Method

1. Query the NuGet search API for packages tagged `roslyn`, `analyzers`,
   `analyzer`, `security`, `performance`, and `reliability`.
2. Keep packages with a release in the last six months.
3. Check the package nuspec for the license, repository, development
   dependency flag, target framework, and dependencies.
4. Check the package contents for `analyzers/dotnet` assets. A library asset
   with no analyzer asset is rejected.
5. Read the public repository README or rule catalog. A package with no public
   rule evidence is rejected.
6. Record the rule prefix and rule count.
7. Reject a package that duplicates an installed rule with no new shape.

The review date is 2026-12-05. The six-month window starts on 2026-06-05.

## Adopted Candidates

| Package | Version | Released | License | Evidence | Assets | Rules |
| ------- | ------- | -------- | ------- | -------- | ------ | ----- |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | 5.6.0 | 2026-07-02 | MIT | [dotnet/roslyn](https://github.com/dotnet/roslyn) | `analyzers/dotnet/cs` | RS0030, RS0031, RS0035 |
| SecuritySharp.Analyzers | 5.3.1 | 2026-12-04 | MIT | [RoslynCommonAnalyzers](https://github.com/glennawatson/RoslynCommonAnalyzers) | Roslyn 4.8 to 5.12 slots | 66 SES rules |
| DotnetSecurityAnalyzers | 0.3.0 | 2026-11-28 | MIT | [dotnet-security-analyzers](https://github.com/abdulrahman-haroon/dotnet-security-analyzers) | `analyzers/dotnet/cs` | 8 DSA rules |
| Meridian.Analyzer | 0.8.0 | 2026-10-06 | MIT | [Meridian.Analyzer](https://github.com/the-erratic-ensemble/Meridian.Analyzer) | `analyzers/dotnet/cs`, lib placeholder | 26 MER rules |
| PerformanceSharp.Analyzers | 5.3.1 | 2026-12-04 | MIT | [RoslynCommonAnalyzers](https://github.com/glennawatson/RoslynCommonAnalyzers) | Roslyn 4.8 to 5.12 slots | 133 PSH rules |
| ZeroAlloc.Analyzers | 1.13.2 | 2026-11-22 | MIT | [ZeroAlloc docs](https://analyzers.zeroalloc.net/) | `analyzers/dotnet/cs` | 63 ZA rules |
| HotPathGuard.Analyzers | 0.2.0 | 2026-07-06 | MIT | [HotPathGuard](https://github.com/ilehtoranta/HotPathGuard) | `analyzers/dotnet/cs` | 6 HPG rules |
| CancelCop.Analyzer | 1.52.52 | 2026-09-10 | MIT | [CancelCop](https://github.com/georgepwall1991/CancelCop.Analyzer) | `analyzers/dotnet/cs` | 53 CC diagnostics |
| HttpClient.Resilience.Analyzers | 0.1.216 | 2026-10-26 | MIT | [HttpClient docs](https://georgepwall1991.github.io/HttpClient.Resilience.Analyzers/) | `analyzers/dotnet/cs` | 27 HCR rules |
| CryptoHives.Foundation.Threading.Analyzers | 0.7.79 | 2026-11-21 | MIT OR Apache-2.0 | [CryptoHives Foundation](https://github.com/CryptoHives/Foundation) | `analyzers/dotnet/cs/netstandard2.0` | 11 CHT rules |

Rule counts are from the cited release. A later release can add or remove a
rule. Refresh the count from the package docs at each update.

## Package Notes

### BannedApiAnalyzers

The package does nothing until a `BannedSymbols.txt` file exists. This makes it
the safest first adoption. RS0031 reports a duplicate entry. RS0035 restricts
internal access. The first policy set should reuse the E128 FIPS map and add
the .NET APIs that the repository already treats as unsafe. The file is an
`AdditionalFiles` item, not a shipped package asset.

### SecuritySharp.Analyzers

The package ships five Roslyn slots, so it matches the repository's 5.9 base
band and 5.12 union band. The rules cover cryptography, transport, secrets,
injection, serialization, web hardening, and AI trust boundaries. It is
analyzer-only and has no dependencies. Several rules overlap E128 and Sonar.
The census must name the owner for each duplicate.

### DotnetSecurityAnalyzers

The package has eight ASP.NET Core rules with code fixes. DSA001 covers an
endpoint with no authorization. DSA006 and DSA007 cover secrets in
`appsettings` and code. DSA004 overlaps the developer exception page and
sensitive logging rules in SecuritySharp and E128. The package is small and
has a clear rule list.

### Meridian.Analyzer

The package targets controller-based ASP.NET Core applications. The repository
hosts a minimal API. Rules for `Admin*Controller`, `[Authorize]` policies,
Serilog, Redis keyspace scans, and EF materialisation mostly do not apply.
Keep the generic reliability rules, such as `TimeProvider`, static mutable
state, health-check parity, and unowned tasks. Drop the package if fewer than
eight rules apply.

### PerformanceSharp.Analyzers

The package has six rule families: allocations, collections, strings,
concurrency, API selection, and union boxing. It ships the same five Roslyn
slots as SecuritySharp. PSH1009 and PSH1010 overlap E128109 and E128110.
PSH1104 and PSH1105 overlap E128208. PSH1025 overlaps the union family. Keep
the shapes that E128 does not own.

### ZeroAlloc.Analyzers

The package has 63 rules with multi-TFM awareness. The repository targets
`net11.0`, so rules that only apply to older TFMs are inert. The sealing rules
overlap E128005. The collection and memory rules overlap several E128
performance rules. The AOT, data layout, and logging rules add new shapes.

### HotPathGuard.Analyzers

The package depends on `HotPathGuard.Abstractions`, which supplies the
`[HotPath]` and `[HotPathAllocationAllowed]` attributes. The analyzer does
nothing until a member is marked. This is a trial package. Mark a real hot path
in the analyzer helper code or the benchmark project. Drop the package when no
hot path is worth marking.

### CancelCop.Analyzer

The package has 53 diagnostics for cancellation and async reliability. It
compiles against Roslyn 4.8 and targets `netstandard2.0`. Many rules overlap
E128, CA2016, AsyncFixer, and VSTHRD. The unique value is the cancellation
propagation and CTS lifetime coverage across ASP.NET Core, EF Core, HttpClient,
gRPC, SignalR, and `BackgroundService`. The census must keep the
`ConfigureAwait` class at `none`.

### HttpClient.Resilience.Analyzers

The package has 27 rules for lifetime, handlers, resilience, response
lifetime, and typed clients. HCR041 to HCR043 cover retries and hedging on
unsafe HTTP methods. No installed rule owns that shape. HCR022 overlaps the
certificate bypass rules. HCR064 overlaps the cancellation rules. The package
ships advisory editorconfig profiles as content files.

### CryptoHives.Foundation.Threading.Analyzers

The package has 11 diagnostics for `ValueTask` misuse. CHT001 overlaps CA2012.
The package adds shapes for `ValueTask` fields, closures, double consumption,
and `SemaphoreSlim(1,1)` used as an async lock. It is analyzer-only and targets
`netstandard2.0`.

## Overlap Map

| New rule | Existing owner | Action |
| -------- | -------------- | ------ |
| SES1102, SES1108 | E128156 | Keep one owner |
| SES1201 | E128165 | Keep one owner |
| SES1304, SES1305 | E128263 | Keep one owner |
| SES1503 | E128202, E128228 | Keep one owner |
| SES1508 | Open fail-open guard candidate | Keep SES1508 |
| SES1509 | E128264 to E128268 | Keep one owner |
| DSA004 | SES1506, SES1512, E128 | Keep one owner |
| DSA005 | SES1504 | Keep one owner |
| DSA008 | E128166 | Keep one owner |
| PSH1009 | E128109 | Keep one owner |
| PSH1010 | E128110 | Keep one owner |
| PSH1025 | E128219 to E128221 | Keep one owner |
| PSH1104, PSH1105 | E128208 | Keep one owner |
| ZA09xx | E128005 | Keep one owner |
| CC002, CC003, CC004 | E128203, E128204, CA2016 | Keep one owner |
| CC023 | E128001 | Keep one owner |
| CC015, CC028, CC030 | AsyncFixer, VSTHRD | Keep one owner |
| HCR022 | E128156, SES1102 | Keep one owner |
| HCR064 | E128203, CA2016 | Keep one owner |
| CHT001 | CA2012 | Keep one owner |

The default action is to set the new rule to `none` and name the existing
owner. Keep the new rule when it reports a shape the owner misses. Do not
disable an E128 rule without approval.

## Porting Candidates

The plan ports three rules into E128.Analyzers. The clean-room workflow and the
tooling live in
[Porting Third-Party Rules](../../lode/dotnet/analyzers/porting-third-party-rules.md).

| Source rule | Package | Target | Shape | Source doc |
| ----------- | ------- | ------ | ----- | ---------- |
| SES1513 | SecuritySharp.Analyzers | E128275 | Discarded authorization result | [SES1513](https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/SES1513.md) |
| PSH1022 | PerformanceSharp.Analyzers | E128276 | `new EventArgs()` allocation | [PSH1022](https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/PSH1022.md) |
| HCR087 | HttpClient.Resilience.Analyzers | E128277 | `BaseAddress` path without a trailing slash | [HCR087](https://github.com/georgepwall1991/HttpClient.Resilience.Analyzers/blob/main/docs/rules/HCR087.md) |

The three shapes exercise a discarded invocation result, an object creation,
and a constant URI check. Each port records the source license and version in
its port record.

## Rejected Candidates

| Package | Version | Released | Reason |
| ------- | ------- | -------- | ------ |
| Dotnetarium.Analyzers.SCS | 1.4.0 | 2026-11-10 | The nuspec license is LGPL-3.0-or-later. The repository policy allows MIT, Apache-2.0, or BSD. Sonar is the existing LGPL exception, and a new exception needs approval. |
| SecurityCodeScan | 3.5.4 | 2021-02-10 | LGPL-3.0 and outside the maintenance window. |
| ErrorProne.NET.CoreAnalyzers | 0.1.2 | 2018-11-01 | Outside the maintenance window. |
| ErrorProne.NET.Structs | 0.1.2 | 2018-11-01 | Outside the maintenance window. |
| NetFabric.Hyperlinq.Analyzer | 2.3.0 | 2023-10-13 | Outside the maintenance window. |
| NonCopyableAnalyzer | 0.7.0 | 2021-11-28 | Outside the maintenance window. |
| Microsoft.CodeAnalysis.PerformanceSensitiveAnalyzers | 3.3.1 | 2021-03-02 | Outside the maintenance window. |
| ClrHeapAllocationAnalyzer | 3.0.0 | 2020-02-03 | Outside the maintenance window. |
| Nullable.Extended.Analyzer | 1.19.0 | 2026-10-27 | Its four rules duplicate E128043 and MA0191. |
| Menees.Analyzers | 4.0.2 | 2026-09-12 | Style-heavy rules conflict with the repository conventions, such as tabs and regions. |
| Philips.CodeAnalysis.MaintainabilityAnalyzers | 2.2.0 | 2026-11-14 | More than 80 style and maintainability rules, with conflicts on static methods, copyright headers, and naming. |
| Qowaiv.Analyzers.CSharp | 2.9.0 | 2026-12-02 | The rules target Qowaiv library conventions. |
| Faithlife.Analyzers | 1.8.2 | 2026-11-11 | The rules target Faithlife libraries, such as AsyncWorkItem and DbConnector. |
| CSharpIsNullAnalyzer | 0.2.19 | 2026-08-20 | Null-test syntax is style, not security, performance, or reliability. |
| Lindhart.Analyser.MissingAwaitWarning | 3.2.0 | 2026-01-02 | Outside the six-month window and overlaps AsyncFixer and CS4014. |
| Philips.CodeAnalysis.SecurityAnalyzers | Not published | Not available | The repository lists two rules, and NuGet has no package. |
| SmartAnalyzers.MultithreadingAnalyzer | 1.1.31 | 2019-09-17 | Outside the maintenance window. |
| StructuredLogging.Analyzers | 0.2.0 | 2021-02-19 | Outside the maintenance window. |
| ReflectionAnalyzers | 0.3.1 | 2021-12-19 | Outside the maintenance window. |
| ExhaustiveMatching.Analyzer | 0.5.0 | 2020-05-26 | Outside the maintenance window. |
| RuntimeContracts.Analyzer | 0.4.3 | 2022-11-10 | Outside the maintenance window. |
| SerilogAnalyzer | 0.15.0 | 2018-12-14 | Outside the maintenance window, and the repository uses `Microsoft.Extensions.Logging`. |
| Octopus.Nevermore.Analyzers | 25.0.2840 | 2026-10-21 | The rules target the Nevermore ORM. |
| Swevo.PollyAnalyzers | 1.0.1 | 2026-07-07 | The rules target Polly, which the repository does not use. |
| Swevo.AutoBus.Analyzers | 1.3.0 | 2026-10-02 | The rules target AutoBus, which the repository does not use. |
| LinqContraband | 5.18.0 | 2026-11-01 | The rules target EF Core, which the repository does not use. |
| AutoMapperAnalyzer.Analyzers | 2.30.110 | 2026-09-15 | The rules target AutoMapper, which the repository does not use. |
| Reins.Analyzers | 0.1.1 | 2026-07-24 | The rules target AI application guardrails. |
| ANcpLua.Analyzers | 3.0.0 | 2026-11-23 | Deferred. The package has 85 rules, and the helper-API band does not apply. Revisit for the AOT and trim rules. |
| Microsoft.CodeAnalysis.Analyzers | 5.12.0 | 2026-11-13 | Deferred. The rules govern analyzer authoring, not application security, performance, or reliability. |
| Trax.Analyzers | 1.72.0 | 2026-11-24 | Deferred. The package is broad and mostly cultural. |

## NuGet Tag Research

The current listing has ten tags:
`csharp`, `roslyn`, `static-analysis`, `analyzer`, `code-quality`,
`analyzers`, `roslyn-analyzers`, `dotnet`, `code-fix`, `roslyn-analyzer`.

Comparable listings use 8 to 21 tags. SonarAnalyzer.CSharp uses 21.
SecurityCodeScan uses 20. AsyncFixer uses 14. Meziantou.Analyzer uses 8.

| Add tag | NuGet hits | Reason |
| ------- | ---------- | ------ |
| `security` | 4315 | The package has a security category. |
| `performance` | 1763 | The package has a performance category. |
| `diagnostics` | 1456 | A common analyzer discovery term. |
| `best-practices` | 885 | A broad discovery term. |
| `code-analysis` | 205 | The standard hyphenated spelling. |
| `codeanalysis` | 201 | The no-hyphen spelling used by Roslyn packages. |
| `conventions` | 177 | The package enforces conventions. |
| `compile-time` | 118 | States the value of an analyzer. |
| `codefix` | 98 | The no-hyphen spelling used by AsyncFixer. |
| `linter` | 95 | A common discovery term. |
| `guardrails` | 81 | Fits the enforcement goal. |
| `reliability` | 69 | The package has a reliability category. |
| `maintainability` | 19 | The package has a maintainability category. |
| `fips` | 10 | Niche. Add only if FIPS searches matter. |

Applied on 2026-12-05: `security`, `performance`, `reliability`, `diagnostics`,
`best-practices`, `code-analysis`, `codeanalysis`, `conventions`, `codefix`,
and `compile-time`. The listing keeps the ten current tags and now carries
twenty tags. Deferred: `maintainability`, `linter`, `guardrails`, and `fips`.

## Phase 0 Baseline

Recorded on 2026-12-05 before any package lands.

| Metric | Value |
| ------ | ----- |
| E128 diagnostic IDs | 271 |
| Analyzer classes | 262 |
| Source lines | 87586 |
| Clean build, run 1 | 55.38 seconds |
| Clean build, run 2 | 81.54 seconds |
| Clean build, run 3 | 119.62 seconds |
| Median clean build | 81.54 seconds |

The three runs used `dotnet clean` and `scripts/build.sh`. The spread is wide,
so compare a package batch against a fresh three-run median, not one run.

## Build Cost Method

1. Run `scripts/build.sh` three times on a clean working tree.
2. Record the median wall time.
3. Add one package.
4. Run the same three builds.
5. Keep the package when the median rises by 15 percent or less.
6. Drop the package when the median rises by more than 15 percent.

## Open Questions

- Does the repository want an LGPL exception for Dotnetarium, as it has for
  Sonar? The default answer is no.
- Does the minimal API host warrant the Meridian trial, or should the plan drop
  it before the census?
- Does the BannedSymbols policy belong in the repository root or in a build
  props file?

## Related

- [Plan](analyzer-package-adoption-plan.md)
- [Tasks](analyzer-package-adoption-tasks.md)
- [Roadmap](../roadmap.md)
- [Analyzer packages](../../lode/dotnet/analyzers.md)
- [Porting Third-Party Rules](../../lode/dotnet/analyzers/porting-third-party-rules.md)
