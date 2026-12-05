# Analyzer Package Adoption Plan
*Updated: 2026-12-05T18:32:06Z*

Evaluate ten third-party Roslyn analyzer packages across security, performance,
and reliability. Adopt each package only after a complete rule census. Add the
researched tags to the E128.Analyzers NuGet listing.

Every candidate has a release within the last six months, a permissive license,
a public repository or rule catalog, and analyzer-only assets. The evidence and
the rejected packages live in the [context](analyzer-package-adoption-context.md).

The repository enables every analyzer diagnostic as `error`. A new package can
therefore add hundreds of build errors in one restore. The census is the gate.
No package lands until every default-on rule is classified as `error`, `none`
with a reason, or a source fix.

## Scope

Rule counts are from the cited release and the package rule catalog.

| Batch | Package | Prefix | Category | Rules | Released | License | Disposition |
| ----- | ------- | ------ | -------- | ----- | -------- | ------- | ----------- |
| Security | Microsoft.CodeAnalysis.BannedApiAnalyzers | RS0030, RS0031, RS0035 | Security policy | 3 | 2026-07-02 | MIT | Adopt |
| Security | SecuritySharp.Analyzers | SES | Security | 66 | 2026-12-04 | MIT | Adopt with census |
| Security | DotnetSecurityAnalyzers | DSA | Security | 8 | 2026-11-28 | MIT | Adopt |
| Security | Meridian.Analyzer | MER | Security, reliability, performance | 26 | 2026-10-06 | MIT | Trial subset |
| Performance | PerformanceSharp.Analyzers | PSH | Performance | 133 | 2026-12-04 | MIT | Adopt with census |
| Performance | ZeroAlloc.Analyzers | ZA | Performance | 63 | 2026-11-22 | MIT | Adopt with census |
| Performance | HotPathGuard.Analyzers | HPG | Performance | 6 | 2026-07-06 | MIT | Trial subset |
| Reliability | CancelCop.Analyzer | CC | Reliability | 53 | 2026-09-10 | MIT | Adopt with census |
| Reliability | HttpClient.Resilience.Analyzers | HCR | Reliability | 27 | 2026-10-26 | MIT | Adopt with census |
| Reliability | CryptoHives.Foundation.Threading.Analyzers | CHT | Reliability | 11 | 2026-11-21 | MIT OR Apache-2.0 | Adopt |

The ten packages add about 396 rules. The census is the largest cost. Each
batch is one pull request so a bad package does not block the others.

## Adoption Gates

1. License: MIT, Apache-2.0, or BSD. All ten pass. Dotnetarium is rejected
   because the package is LGPL-3.0-or-later.
2. Maintenance: a release in the last six months. All ten pass.
3. Public evidence: a public repository or a rule catalog. All ten pass.
4. Packaging: analyzer assets only, `netstandard2.0`, and `PrivateAssets="all"`.
   All ten pass. HotPathGuard adds a small attributes dependency.
5. Rule census: extract every rule ID and default severity. Classify each rule.
6. Overlap: one owner per shape. If an installed rule owns the shape, set the
   new rule to `none` and name the owner in the reason. If the new rule is
   stronger, ask before you disable the installed rule.
7. Build cost: measure the build before and after each batch. Revert a package
   that adds more than 15 percent.

## Phases

### Phase 0: Baseline and census

- Record the current rule count with `scripts/analyzer-stats.sh --json`.
- Record the current clean build time over three runs.
- Add one package at a time to `Directory.Packages.props` and
  `Directory.Build.props`.
- Run `scripts/build.sh` and capture every new diagnostic.
- Extract the package rule list from its docs or `AnalyzerReleases` files.
- Write the census row in the [context](analyzer-package-adoption-context.md)
  before you add the next package.
- Add a census helper only if manual extraction repeats. Extend
  `scripts/analyzer-stats.sh` with a mode that lists rule IDs missing from
  `.globalconfig`.

### Phase 1: Security packages

1. Adopt `Microsoft.CodeAnalysis.BannedApiAnalyzers`. Add a root
   `BannedSymbols.txt` as an `AdditionalFiles` item. Start with the FIPS map
   and the known-dangerous APIs. Keep RS0030, RS0031, and RS0035 at `error`.
2. Adopt `SecuritySharp.Analyzers`. Census 66 SES rules. Keep the unique
   shapes. Set duplicates of E128, Sonar, and Meziantou to `none` with the
   owner named. Keep SES1508 because it covers the open fail-open guard
   candidate.
3. Adopt `DotnetSecurityAnalyzers`. Keep DSA001, DSA002, DSA003, DSA005,
   DSA006, DSA007, and DSA008. DSA004 overlaps SecuritySharp and E128. Keep
   one owner.
4. Trial `Meridian.Analyzer`. Keep the security and reliability rules that fit
   the minimal API host. Set the controller, Serilog, Redis, and EF rules to
   `none`. Drop the package if fewer than eight rules apply.

### Phase 2: Performance packages

1. Adopt `PerformanceSharp.Analyzers`. Census 133 PSH rules. Keep the
   allocation, collection, string, and API selection rules. Set duplicates of
   Roslynator, Meziantou, and E128 to `none` with the owner named. PSH1025
   overlaps the union family E128219 to E128221.
2. Adopt `ZeroAlloc.Analyzers`. Census 63 ZA rules. Keep the memory, LINQ,
   boxing, value type, data layout, and AOT rules. Set rules that target a TFM
   the repository does not use to `none`. The ZA09xx sealing rules overlap
   E128005.
3. Trial `HotPathGuard.Analyzers`. Add `HotPathGuard.Abstractions`. Mark a
   small set of real hot paths in the analyzer helpers or the benchmark
   project. Drop the package when no hot path is worth marking.

### Phase 3: Reliability packages

1. Adopt `CancelCop.Analyzer`. Census 53 CC diagnostics. Keep cancellation
   propagation, CTS lifetime, async stream, `BackgroundService`, and
   sync-over-async rules. Set duplicates of E128, CA2016, AsyncFixer, and
   VSTHRD to `none`. Add `none` for any `ConfigureAwait` rule. That rule class
   stays off by maintainer policy.
2. Adopt `HttpClient.Resilience.Analyzers`. Keep the lifetime, handler,
   resilience, response lifetime, and cancellation rules. Set duplicates of the
   E128 `IHttpClientFactory` rules to `none` with the E128 ID in the reason.
   HCR041 to HCR043 cover unsafe retries and hedging, which no installed rule
   owns.
3. Adopt `CryptoHives.Foundation.Threading.Analyzers`. Keep CHT001 to CHT013.
   Set duplicates of CA2012 and AsyncFixer to `none` with the owner named.

### Phase 4: Listing metadata

- Update `<PackageTags>` in `src/E128.Analyzers/E128.Analyzers.csproj`.
- Keep the ten current tags. Add `security`, `performance`, `reliability`,
  `diagnostics`, `best-practices`, `code-analysis`, `codeanalysis`,
  `conventions`, `codefix`, and `compile-time`.
- Defer `maintainability`, `linter`, and `guardrails` until a later listing
  review. The full evidence is in the context file.

### Phase 5: Verification and ship

- Run `scripts/check.sh` after each phase.
- Run `scripts/format.sh --check` before the version bump.
- Compare the build time with the Phase 0 baseline.
- Update `lode/dotnet/analyzers.md` with the package table and the new
  `Rules Not Enabled` rows.
- Record each overlap and license decision in `lode/decisions/`.
- Record every declined package in
  `lode/dotnet/analyzer-candidates/skipped-decisions.md`.
- Bump the version once per release batch.
- Run `scripts/internal/analyzer-release-check.sh` before the release.

### Phase 6: Rule porting and tooling

Port three rules from the candidate packages into E128.Analyzers. The clean-room
workflow and the tooling live in
[Porting Third-Party Rules](../../lode/dotnet/analyzers/porting-third-party-rules.md).

| Port | Source package | Source rule | New ID | Category | Fix |
| ---- | -------------- | ----------- | ------ | -------- | --- |
| Discarded authorization result | SecuritySharp.Analyzers | SES1513 | E128275 | Security | No |
| EventArgs.Empty allocation | PerformanceSharp.Analyzers | PSH1022 | E128276 | Performance | Yes |
| BaseAddress trailing slash | HttpClient.Resilience.Analyzers | HCR087 | E128277 | Reliability | No |

The shapes exercise a discarded invocation result, an object creation, and a
constant URI check. That spread tests the tooling against the common analyzer
forms.

For each port:

1. Run `scripts/analyzer-package-inspect.sh <package> --prefix <PREFIX>`.
2. Extract the source examples with `scripts/internal/rule-fixtures.sh`.
3. Scaffold with `scripts/internal/port-rule.sh`.
4. Replace the placeholder test snippets with the source cases.
5. Implement the detector. Reuse the shared helpers.
6. Add the PSH1022 code fix with the existing fixer patterns.
7. Fill the parity matrix in the port record.
8. Set the source rule to `none` with the E128 ID as owner, or drop the source
   package. One owner per shape.
9. Update release tracking, the README, the decision record, and the lode.
10. Run `scripts/test.sh <Name>AnalyzerTests` and `scripts/check.sh`.

Cut line: drop a port when the source rule needs cross-compilation data flow or
a framework model that the repository does not use. Record the deferred rule.

The tooling is part of this phase. It is already in the working tree:
`scripts/analyzer-package-inspect.sh`, `scripts/internal/rule-fixtures.sh`, and
`scripts/internal/port-rule.sh`. The tooling tasks are checked in
[Tasks](analyzer-package-adoption-tasks.md).

## Success Criteria

- Every added package has a complete rule census.
- Every default-on rule is `error` or `none` with a reason.
- No new analyzer diagnostic remains unclassified in a clean build.
- The build time stays within 15 percent of the baseline.
- Each overlap has one named owner.
- All tests pass.
- The package tags are updated.
- Three rules port into E128.Analyzers with a parity record.
- The porting scripts pass shell lint and the lode check.
- The lode files and decision records match the final state.

## Cut Lines

- Drop a package when more than half its rules duplicate an installed owner.
- Drop Meridian when fewer than eight of its rules apply.
- Drop HotPathGuard when no hot path is marked.
- Drop any package that adds more than 15 percent build time.

## Risks

- Rule volume: about 396 rules need classification. Census quality decides the
  batch quality.
- Single-maintainer packages: pin the version, keep `PrivateAssets="all"`, and
  read the release notes before an update.
- Duplicate diagnostics: two errors on one line slow the fix loop. Prefer one
  owner per shape.
- Package churn: Renovate proposes updates. Refresh the census for each new
  rule, as the Meziantou process already requires.
- Build cost: semantic analysis packages can be slow. Measure every batch.

## Related

- [Context and evidence](analyzer-package-adoption-context.md)
- [Tasks](analyzer-package-adoption-tasks.md)
- [Roadmap](../roadmap.md)
- [Analyzer candidates](../../lode/dotnet/analyzer-candidates/index.md)
- [Analyzer packages](../../lode/dotnet/analyzers.md)
