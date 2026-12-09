# Dependencies

Package maintenance, ReferenceTrimmer installation, and NuGet hardening. Run this after
the baseline check.

## Package Maintenance

Assess the packages the target resolves. This step can add evidence-backed private-source
mappings. It restores the target and queries nuget.org only for confirmed-public packages
and, when `gh` is signed in, checks confirmed-public GitHub repositories.

1. Run `dotnet restore '<target>'`. Stop and report the restore errors when it fails.
2. List direct and transitive packages:
   `dotnet package list --project '<target>' --include-transitive --format json`. Skip
   auto-referenced packages. Record each package's resolved version, and keep direct and
   transitive packages distinct.
3. Deduplicate package IDs and classify every package as `private`, `public`, or
   `unknown` from local source, ownership, and restored metadata evidence. A private feed
   can proxy public packages, and a wildcard mapping does not prove origin. Treat neither
   as proof. Record each classification and its evidence, then record a
   `public_lookup_allowlist` under `steps.maintenance` before any metadata lookup. Never
   send private or unknown IDs to a public service.
4. Package source mapping does not constrain `dotnet package list --deprecated` or
   `--vulnerable`. Those commands can query every configured source. Run them against the
   target only when every configured source may receive every resolved ID. Otherwise use
   a scratch NuGet configuration with only private sources for private-feed metadata, and
   query public metadata only for allowlisted IDs. Record each hit as `deprecated` or
   `vulnerable`, with severity and advisory URL when present. Report unavailable private
   or unknown evidence without treating it as a pass. For a solution target, run these
   commands per project, or pass the solution when the SDK accepts it. Stop and report
   when a metadata command returns problems instead of JSON.
5. When local evidence establishes that an ID is private and restored metadata proves it
   came from a configured private feed, check effective source-mapping precedence. When
   the private feed is not selected, add the narrowest safe pattern to that feed. Use an
   exact package ID unless local evidence confirms that a namespace belongs exclusively
   to that feed. Preserve existing mappings and sources. When an exact public mapping
   already selects the same ID, do not edit, record the conflict, and continue. Validate
   with a restore under the command contract. A warm-cache restore alone does not prove
   source mapping. Inspect effective patterns and report that limitation. When source,
   ownership, or mapping effects are uncertain, do not edit. Report the gap and continue.
6. For allowlisted packages, fetch registration data with a shell loop and write
   responses under `<tmp>`:
   `curl -sL --compressed 'https://api.nuget.org/v3/registration5-gz-semver2/<lowercase-id>/index.json'`.
   Follow the last page when it is not inlined. Read deprecation and vulnerability fields
   for the resolved version when present. A package with no release in 730 days is
   `stale`. Record unavailable release evidence for private or unknown packages.
7. For allowlisted packages, read the repository URL from the newest version nuspec at
   `https://api.nuget.org/v3-flatcontainer/<lowercase-id>/<version>/<lowercase-id>.nuspec`,
   else from the registration entry `projectUrl`. When `gh auth status` succeeds and the
   URL is a GitHub repository, run `gh api repos/<owner>/<name>`. A repository with
   `archived: true` is `archived`. A repository whose `pushed_at` is more than 730 days old
   is `inactive`. Check direct and transitive packages. Record skipped checks and
   unavailable evidence. When `gh` is missing, not signed in, or a permission classifier
   denies a call, record the affected checks as unavailable and not re-measured. Do not
   bypass a denied permission or present earlier results as current.

Signals and levels:

- `deprecated`: the feed deprecates the version. It covers transitive packages.
- `vulnerable`: an advisory covers the version. A vulnerable finding is `required`. Ask
  the developer to move to a fixed version or accept the risk.
- `stale`, `archived`, and `inactive`: `recommended`. Treat inactivity as a signal, not
  proof of abandonment. Report these findings without pausing setup or changing packages.

List every finding and unavailable lookup in the report. Include the package, version,
dependency kind, source, and evidence. Suggest a replacement only when the feed names
one. Do not swap or update a package on your own.

## Unused Dependencies

Install [ReferenceTrimmer](https://github.com/dfederm/ReferenceTrimmer) permanently after
Package Maintenance. Analyze every supported C# project, including libraries,
executables, web apps, and tests. Remove only high-confidence unused references. Keep the
tool enabled on normal builds and use experimental symbol analysis. This mode does not
require XML documentation generation. When generation is off, it misses references used
only in XML documentation `cref` attributes. Verify `cref` handling against the installed
version.

### Installation and Policy

1. **Reuse package ownership.** Inspect evaluated references, versions, props, targets,
   asset metadata, lock files, and explicit analyzer settings. Add the confirmed-public ID
   `ReferenceTrimmer` to the lookup allowlist before public lookup. Reuse a compatible
   exact version that supports symbol analysis. Otherwise resolve a compatible stable
   version through an authorized source within repository version-age constraints. Ask
   before changing an existing incompatible pin, feed, mapping, lock-file policy, or
   explicit tool override. Assess the added package with the same maintenance rules as
   existing public dependencies.
2. **Install repo-wide.** Follow existing analyzer package conventions without
   duplicates. With Central Package Management, reuse `PackageVersion` plus versionless
   references when that is the repository pattern. Add the missing exact `PackageVersion`
   for `ReferenceTrimmer` to the owning `Directory.Packages.props` and add only missing
   versionless references. Otherwise use `GlobalPackageReference` in the applicable
   `Directory.Packages.props`. Without central management, use versioned
   `PackageReference` items in existing shared props or individual projects. Ordinary
   references use `PrivateAssets="all"`. Include production and test projects, and verify
   later-created architecture projects. Ask before regenerating lock files. Record the
   package, resolved version, and authorized lock changes. Do not inject a temporary
   package or remove the installation after cleanup.
3. **Enable symbol analysis.** Ensure effective `EnableReferenceTrimmer=true` and
   `ReferenceTrimmerUseSymbolAnalysis=true` in every project, supported framework, and
   configuration. An unset `EnableReferenceTrimmer` is effectively `true`. Do not add it.
   Add only a missing `ReferenceTrimmerUseSymbolAnalysis=true` through the existing props
   owner. Preserve differing or conditional values and ask per conflict. Preserve
   `GenerateDocumentationFile` as it is. Add no XML-warning suppression,
   `WarningsNotAsErrors`, or project-wide RT suppression. Preserve existing
   `DisableTransitiveProjectReferences` and build-file ignore lists. Do not expand the
   ignore list to force tool or generator packages into analysis.
4. **Verify loading.** Restore and verify analyzer and build-task assets, evaluated
   properties, and actual analysis. Check existing RT diagnostic severities,
   suppressions, and warning-as-error overrides in every project, framework, and
   configuration. Report conflicting repository choices and ask before changing them.
   `EnableReferenceTrimmerDiagnostics=true` can write used and unused reference evidence
   to the intermediate directory for a diagnostic run. Do not persist it for setup.
   `RT0000` means the default analysis path ran with documentation generation off, so
   symbol analysis is not effective for that project. Fix the property, not the
   documentation settings. `RT9999` is a tool failure, never an unused-reference finding.
   Stop and report compatibility, loading, or analysis failures.

### Reference Cleanup and Verification

1. **Collect candidates.** Use the recorded command contract for a non-incremental build
   with ReferenceTrimmer enabled. Rebuild iteratively when a failing dependency hides
   other projects. Capture `RT0001` (assembly `Reference`), `RT0002` (`ProjectReference`),
   and `RT0003` (`PackageReference`) per project, target framework, supported build
   configuration, and relevant runtime identifier. These diagnostics can have no source
   location. Map each to its evaluated item and owning XML file. A diagnostic-only build
   can relax warning promotion temporarily through the command contract or a wrapper
   equivalent, but never counts as gate evidence. Do not disable locked restore or bypass
   repository instructions to collect findings.
2. **Establish removal evidence.** Inspect each item's source, evaluated metadata, source
   use, generated source, build tasks, and output copying. Check runtime assets,
   reflection, configuration-based loading, plugins, dependency-injection registration,
   and test infrastructure. A diagnostic and a passing test alone do not prove runtime
   non-use. Inspect XML documentation `cref` references too, because symbol mode skips
   them when documentation generation is off. Preserve analyzers, generators, build-only
   packages, test runners and loggers, runtime-only dependencies, and uncertain items
   unless evidence establishes safe removal. Tool-skipped items provide no proof.
3. **Limit automatic removal.** Remove only a project-local, unconditional item with
   high-confidence evidence for every affected consumer, framework, configuration, and
   documented runtime scope. Preserve unrelated XML and asset metadata. Multiline
   formatting does not make an item ineligible. Before removing a shared, imported, or
   conditional item, show every affected consumer and condition and request approval,
   even when evidence is complete. When a reference is used under any applicable
   condition, preserve it or propose a reviewed narrower condition. Shared-item removal
   approval does not authorize wider suppressions.
4. **Handle proven runtime false positives.** This skill preauthorizes only narrow
   per-reference exceptions backed by concrete runtime evidence. For a package, set
   `TreatAsUsed="true"`. For a project or assembly reference, append only `RT0002` or
   `RT0001` to that item `NoWarn` metadata, preserving existing values. Reuse matching
   exceptions without duplicates. Record the item, evidence, scope, and this policy
   authorization under `authorized_suppressions`. For shared or conditional metadata,
   verify that the exception covers only proven consumers. Ask when a narrower placement
   or conflicting manual setting needs a decision. An uncertain candidate stays unchanged
   and needs a decision if its warning blocks the build now or after Analyzer Policy sets
   `TreatWarningsAsErrors`. Documentation-only uses and other exceptions need approval.
   Add no project-wide suppression or blanket tool disable.
5. **Verify removals.** Snapshot the owning files and resolved dependency graph before
   each removal. Remove one independent reference, or one approved related group. Restore
   and build with ReferenceTrimmer and existing gates enabled. Compare failures with the
   preceding diagnostic inventory. Unrelated outstanding RT errors can still block the
   build and are not proof that this removal broke it. Investigate new failures. Restore
   only the exact removal edits when one causes failure, and preserve all other work. Run
   documented affected tests and available host startup or integration smoke checks when
   their projects can build. Once outstanding diagnostics are resolved, run the full
   required build and tests, confirm actual test execution, and revalidate retained
   removals. When a required runtime check is unavailable, preserve runtime-sensitive
   candidates and report the gap. When the retained tree still fails required checks, stop
   and report. Never edit tests to accept a broken removal, install a replacement, or
   lower a gate to make cleanup pass.
6. **Preserve central pins.** ReferenceTrimmer reports direct references, not unused
   central `PackageVersion` items or every transitive dependency. Under Central Package
   Management, inspect all direct consumers and `obj/project.assets.json` before proposing
   a central-version deletion. A pin can control a transitive version even with no direct
   reference. Judge each pin as if `CentralPackageTransitivePinningEnabled=true`, because
   NuGet Hardening enables it next. Treat central versions as shared items. Ask before
   removal, require separate advisory or concrete restore and compatibility evidence for
   an active pin, and report resolved-version changes. Preserve uncertain and needed pins.
   A version decrease alone neither proves a conflict nor justifies a replacement pin.
   Verify every affected host when runtime package families change.
7. **Check package contracts.** Before removing a reference from a packable project,
   compare the baseline packed `.nuspec` with the proposed tree. Use a disposable
   baseline checkout and the repository pack contract. Review required build assets and
   XML documentation alongside dependency declarations. List dropped consumer
   dependencies as human-review items and ask before changing a published package
   contract. When safe comparison is unavailable, preserve the contract-sensitive
   reference and report the limitation. Never publish packages during this check.
8. **Finish cleanup.** Run the normal required build and tests with ReferenceTrimmer still
   installed and enabled. Verify that no unapproved RT warning, error, or tool failure
   remains, because Analyzer Policy promotes RT warnings to errors. Record the version,
   experimental mode, effective properties, analyzed and skipped scopes, candidates,
   removals, retained or restored items, runtime checks, authorized exceptions, and
   commands under `steps.unused-dependencies`. List package changes and source locations.
   Freeze architecture boundaries only from this validated graph.

Use the [ReferenceTrimmer configuration reference](https://github.com/dfederm/ReferenceTrimmer#configuration),
[symbol-analysis limitations](https://github.com/dfederm/ReferenceTrimmer#experimental-symbol-based-analysis),
and [per-reference exception syntax](https://github.com/dfederm/ReferenceTrimmer#disabling-a-rule-on-a-reference).
Match capabilities to the installed version. These links do not prove that a build or
runtime check passed.

## NuGet Hardening

Work from the repository root. NuGet reads `nuget.config` in any letter case, so match the
name that way.

**`nuget.config` missing.** First discover the effective sources with
`dotnet nuget list source` from the repository root. Inspect the applicable user and
machine configuration without changing it.

- When the only effective source is nuget.org, create the file without approval, with LF
  line endings and no byte order mark:

    ```xml
    <?xml version="1.0" encoding="utf-8"?>
    <configuration>
      <packageSources>
        <clear />
        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
      </packageSources>
      <packageSourceMapping>
        <packageSource key="nuget.org">
          <package pattern="*" />
        </packageSource>
      </packageSourceMapping>
    </configuration>
    ```

- When private feeds are inherited, a nuget.org-only file would drop them and could send
  private package names to nuget.org. Propose a repository-local `nuget.config` that keeps
  each inherited feed and its mappings alongside an explicit nuget.org source with
  `protocolVersion="3"`. Show the proposal and create the file only after approval.
  Record the decision.

Also report a `recommended` finding that the file has no `trustedSigners`.

**`nuget.config` present.** Confirm valid XML and inspect effective and inherited sources
before adding `<clear />`. When private feeds depend on inherited configuration, propose a
fix that preserves them and their mappings, and ask before adding or changing a feed
source. Do not route private package IDs to nuget.org. Otherwise add a missing `<clear />`
as the first child of `packageSources` without approval. You can add a missing
`protocolVersion="3"` to the nuget.org source without approval. Keep line endings and byte
order mark. Add a missing mapping automatically only when local evidence establishes that
the ID is private and restored metadata proves it came from an already configured private
feed. Preserve every existing mapping and use the narrowest safe pattern as Package
Maintenance specifies. Ask before any other mapping rewrite. List each fix in the report.
Report every other gap as a finding:

- `required`: no `<clear />` after your fix attempt, no explicit nuget.org source, a
  nuget.org source without `protocolVersion="3"`, no `packageSourceMapping`, and any
  source with no mapping entry.
- `recommended`: no `trustedSigners`. Add no certificate fingerprints until someone
  verifies them.

**Central Package Management.** Detect it with
`dotnet msbuild '<one production project>' -getProperty:ManagePackageVersionsCentrally`.
Apply this section only when the value is `true`. Never convert a repository to Central
Package Management unasked. Make sure `CentralPackageTransitivePinningEnabled` is `true`
and, subject to the compatibility check below, `CentralPackageVersionOverrideEnabled` is
`false`. Each flag keeps one owner:

- Before disabling version overrides, inspect metadata in projects, props, and targets,
  plus evaluated items per framework and configuration:
  `dotnet msbuild '<project>' -p:TargetFramework='<framework>' -p:Configuration='<configuration>' -getItem:PackageReference`.
  Disabling overrides that are in use can break restore. When overrides are used or their
  effect is uncertain, leave the flag and overrides unchanged. Report a `required`
  compatibility conflict with package, version, project, framework, and rationale. Mark
  `steps.nuget.status` as `deferred`, name the unresolved override-hardening item, and
  continue unrelated setup without waiting. Do not remove a framework-specific override
  to make hardening pass.
- When `Directory.Build.props` already sets the flag to the wanted value, add no second
  copy. When `Directory.Packages.props` also defines it, note that two files own it and
  leave both. That file loads later, so its value wins.
- When `Directory.Build.props` sets a different value, or sets it conditionally or inside
  a target, report a conflict and leave it. The developer decides.
- When no file sets the flag, add it inside the first unconditional root `PropertyGroup`
  of `Directory.Packages.props`, or create a root `PropertyGroup` when none exists.
- When a flag already carries the wanted value, change nothing. When an earlier
  `repository-setup:begin cpm-hardening` block holds a flag, verify its hash before you
  edit `Directory.Packages.props`. If the hash does not match, stop and ask. Leave the
  block as it is. Do not move, reformat, or add to it, and do not add new markers.

Build and test after this step. A new `<clear />` removes sources that came only from user
or machine configuration. When the build fails after it, report the failure and ask the
developer. Never restore sources by editing configuration outside the repository. Record
changes, conflicts, findings, and check results.
