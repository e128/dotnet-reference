# Analyzer Package Adoption Tasks
*Updated: 2026-12-05T18:45:03Z*

## Phase 0: Baseline and census

- [x] Record the current diagnostic count with `scripts/analyzer-stats.sh --json`
- [x] Record the median clean build time over three runs
- [ ] Add one package to `Directory.Packages.props` and `Directory.Build.props` with `PrivateAssets="all"`
- [ ] Run `scripts/build.sh` and capture every new diagnostic
- [ ] Extract the full rule list from the package docs or `AnalyzerReleases` files
- [ ] Classify every default-on rule as `error`, `none`, or a source fix
- [ ] Record the census in `analyzer-package-adoption-context.md`
- [ ] Extend `scripts/analyzer-stats.sh` with a census mode when manual extraction repeats

## Phase 1: Security packages

- [ ] Add `Microsoft.CodeAnalysis.BannedApiAnalyzers` and create `BannedSymbols.txt`
- [ ] Add the FIPS map and the known-dangerous APIs to `BannedSymbols.txt`
- [ ] Verify RS0030, RS0031, and RS0035 stay at `error`
- [ ] Add `SecuritySharp.Analyzers` and census 66 SES rules
- [ ] Keep the unique SES shapes and set duplicates to `none` with the owner named
- [ ] Keep SES1508 for the open fail-open guard candidate
- [ ] Add `DotnetSecurityAnalyzers` and keep DSA001, DSA002, DSA003, DSA005, DSA006, DSA007, and DSA008
- [ ] Set DSA004 to `none` with the SecuritySharp or E128 owner named
- [ ] Trial `Meridian.Analyzer` and keep only the rules that fit the minimal API host
- [ ] Drop Meridian when fewer than eight rules apply
- [ ] Run `scripts/check.sh`

## Phase 2: Performance packages

- [ ] Add `PerformanceSharp.Analyzers` and census 133 PSH rules
- [ ] Keep the allocation, collection, string, and API selection shapes
- [ ] Set PSH1009, PSH1010, PSH1025, PSH1104, and PSH1105 to `none` with the E128 owner named
- [ ] Add `ZeroAlloc.Analyzers` and census 63 ZA rules
- [ ] Set the ZA09xx sealing rules to `none` with E128005 named
- [ ] Set rules for unused TFMs to `none` with the TFM reason
- [ ] Trial `HotPathGuard.Analyzers` and add `HotPathGuard.Abstractions`
- [ ] Mark a small set of real hot paths with `[HotPath]`
- [ ] Drop HotPathGuard when no hot path is worth marking
- [ ] Run `scripts/check.sh`

## Phase 3: Reliability packages

- [ ] Add `CancelCop.Analyzer` and census 53 CC diagnostics
- [ ] Keep cancellation propagation, CTS lifetime, async stream, `BackgroundService`, and sync-over-async shapes
- [ ] Set duplicates of E128, CA2016, AsyncFixer, and VSTHRD to `none` with the owner named
- [ ] Add `none` for every `ConfigureAwait` rule
- [ ] Add `HttpClient.Resilience.Analyzers` and keep the lifetime, handler, resilience, response lifetime, and cancellation rules
- [ ] Keep HCR041, HCR042, and HCR043
- [ ] Set HCR022 and HCR064 to `none` with the E128 or SES owner named
- [ ] Add `CryptoHives.Foundation.Threading.Analyzers` and keep CHT001 to CHT013
- [ ] Set CHT001 to `none` with CA2012 named when the diagnostic matches
- [ ] Run `scripts/check.sh`

## Phase 4: Listing metadata

- [x] Update `<PackageTags>` in `src/E128.Analyzers/E128.Analyzers.csproj`
- [x] Add `security`, `performance`, `reliability`, `diagnostics`, `best-practices`, and `code-analysis`
- [x] Add `codeanalysis`, `conventions`, `codefix`, and `compile-time`
- [x] Keep the ten current tags
- [x] Run `scripts/build.sh --project E128.Analyzers`

## Phase 5: Verification and ship

- [ ] Compare the final build time with the Phase 0 baseline
- [ ] Run `scripts/format.sh --check`
- [ ] Update `lode/dotnet/analyzers.md`
- [ ] Update `lode/decisions/` with each overlap and license decision
- [ ] Update `lode/dotnet/analyzer-candidates/skipped-decisions.md` with every declined package
- [ ] Run `scripts/lode-check.sh --changed`
- [ ] Bump the version once per release batch
- [ ] Run `scripts/internal/analyzer-release-check.sh`
- [ ] Run `scripts/check.sh`

## Phase 6: Rule porting and tooling

- [x] Add `scripts/analyzer-package-inspect.sh`
- [x] Add `scripts/internal/port-rule.sh`
- [x] Add `scripts/internal/rule-fixtures.sh`
- [x] Document the pattern in `lode/dotnet/analyzers/porting-third-party-rules.md`
- [x] Run `scripts/lint-shell.sh` on the new scripts
- [x] Inspect `SecuritySharp.Analyzers` and confirm SES1513
- [x] Extract the SES1513 source examples
- [x] Scaffold E128275 with `scripts/internal/port-rule.sh`
- [x] Write the SES1513 tests and implement E128275
- [x] Fill the SES1513 parity matrix
- [x] Inspect `PerformanceSharp.Analyzers` and confirm PSH1022
- [x] Extract the PSH1022 source examples
- [x] Scaffold E128276 with `scripts/internal/port-rule.sh`
- [x] Write the PSH1022 tests and implement E128276
- [x] Add the E128276 code fix
- [x] Fill the PSH1022 parity matrix
- [x] Inspect `HttpClient.Resilience.Analyzers` and confirm HCR087
- [x] Extract the HCR087 source examples
- [x] Scaffold E128277 with `scripts/internal/port-rule.sh`
- [x] Write the HCR087 tests and implement E128277
- [x] Fill the HCR087 parity matrix
- [x] Set SES1513, PSH1022, and HCR087 to `none` with the E128 owners named, or drop the source packages
- [x] Update the README rule tables and sections for E128275 to E128277
- [x] Record the source package, version, license, and URL in `lode/decisions/`
- [x] Run `scripts/check.sh`

## Acceptance Contract

- [ ] Every added package has a complete rule census
- [ ] Every default-on rule is `error` or `none` with a reason
- [ ] No new analyzer diagnostic remains unclassified in a clean build
- [ ] The build time stays within 15 percent of the baseline
- [ ] Each overlap has one named owner
- [ ] All tests pass
- [ ] The package tags are updated
- [x] Three rules port into E128.Analyzers with a parity record
- [x] The porting scripts pass shell lint
- [x] The lode files and decision records match the final state
