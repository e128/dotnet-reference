# Analyzers

Configure the SDK analyzers, then add or reuse `Meziantou.Analyzer` and fix existing
findings. Use repository-native package management and analyzer configuration. Meziantou
and the ReferenceTrimmer installation are the authorized analyzer additions. Preserve
other analyzer references and policies. Apply both policies to production and test
projects.

## Policy Values

Ensure these effective values in the root `Directory.Build.props`. Broader settings can
satisfy category modes.

| Property | Value |
|---|---|
| `AnalysisModeSecurity` | `All` |
| `AnalysisModeReliability` | `All` |
| `AnalysisModePerformance` | `All` |
| `EnableNETAnalyzers` | `true` |
| `TreatWarningsAsErrors` | `true` |

These are logical policy values. Do not repeat a value that broader configuration already
supplies. A verified effective global `All` mode satisfies the category modes unless a
category setting overrides it. Add no redundant category properties.
`TreatWarningsAsErrors` promotes all warnings to errors, including compiler and third-party
warnings, not only the three categories. Tell the developer that when you report the step.

## Existing Broad Configuration

Recognize an unconditional root group with either `AnalysisLevel=latest-all` or
`AnalysisMode=All`.

- `AnalysisLevel=latest-all` selects the SDK released rules in `All` mode.
  `AnalysisMode=All` also supplies a global `All` mode unless a compound `AnalysisLevel`
  overrides it. Verify category levels, category modes, and imports before treating the
  three categories as satisfied. Preserve conflicting settings and ask before changing
  them. Do not add properties solely to restate effective policy.
- Preserve the global `latest-all` setting. Replacing it with category-only settings can
  disable rules outside security, reliability, and performance. Report pre-existing
  redundant entries for review. Remove only setup-created redundancies through Props
  Cleanup.
- Keep `EnableNETAnalyzers=true`, even when it matches the default for .NET 5 or later.
  The explicit value also enables analyzers for older targets, including .NET Standard.
  Add a one-line props comment that names this reason, so a later reviewer does not delete
  it as redundant. Do not accept a finding that calls it redundant while any target is
  older than .NET 5, or while the repository might add one.
- Keep `EnforceCodeStyleInBuild=true`. It enables build-time code-style analysis and does
  not replace code-quality analyzer modes.
- Reuse the existing group and add only policy properties not already satisfied by the
  effective configuration. For this pattern, add `TreatWarningsAsErrors=true` when absent.
  Do not add category modes. Follow the conflict and legacy-marker rules before editing.

See the [Microsoft analyzer property reference](https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props#code-analysis-properties)
for precedence and defaults.

## Policy Application

1. When `Directory.Build.props` is missing, create it as `<Project>` with a closing
   `</Project>`.
2. Before editing, scan and verify effective policy as described below. Reuse matching
   properties and verified broader settings without adding duplicates. When a property has
   a different value, or is conditional or inside a target, report a conflict and leave it
   unchanged.
3. Add only unsatisfied policy properties to an existing unconditional root analysis
   group when the file has one. Otherwise add one new `PropertyGroup` before `</Project>`
   under a `<!-- Code Analysis -->` comment. Add no hash, begin, or end marker to new
   content.
4. When a property appears both inside an earlier `repository-setup:begin analyzer-policy`
   block and outside it, stop. Show the developer both definitions. The block value can
   mask the manual one. Leave the file unchanged.
5. Stop and ask the developer to resolve each conflict before you continue.
6. After you edit props, run `git diff` and confirm that only the intended policy
   properties changed and that no existing property value changed.

## Earlier Setup Blocks

Leave earlier blocks in place and report them for human review. These include `meziantou`
in `.globalconfig`, `analysis-modes` and `analyzer-policy` in `Directory.Build.props`, and
`analyzer-packages` in either props file. Do not delete, reorder, reformat, or extend one,
and never edit inside a block whose begin line stores a hash. Say what each block can do.
`meziantou` severities can override the package mode. `analyzer-packages` can add
third-party analyzers. Verify an earlier block hash before you edit any file that holds it.
Stop and ask when the hash does not match or you cannot determine that the block is
unedited.

## Scan for Overrides

Search `*.csproj`, `*.fsproj`, `*.vbproj`, `*.props`, and `*.targets` outside `.git`,
`.opencode`, `agents`, `bin`, `obj`, and `node_modules`. Use `rg`, or `git grep` on tracked files.
Report each of these as a potential conflict with its file and value:

- `AnalysisLevel`, `AnalysisLevelSecurity`, `AnalysisLevelReliability`, or
  `AnalysisLevelPerformance` with a suffix other than `-all`, a `$(` reference, or a value
  starting with `none`. Evaluate bare levels such as `latest` with the corresponding mode.
  They do not establish `All` alone.
- `AnalysisMode`, `AnalysisModeSecurity`, `AnalysisModeReliability`, or
  `AnalysisModePerformance` below `All`, conditional, or expressed through another
  property. Include root definitions and imported overrides. Verify precedence before
  classifying them as effective conflicts.
- `CodeAnalysisTreatWarningsAsErrors` or `EffectiveCodeAnalysisTreatWarningsAsErrors` set
  to anything but `true`.
- `WarningsNotAsErrors` with any value.
- `SkipGlobalAnalyzerConfigForPackage` set to anything but `false`.
- `RunAnalyzers` or `RunAnalyzersDuringBuild` set to anything but `true`.
- A policy property in a file other than the root `Directory.Build.props` with a different
  value, or conditional.
- A nested `Directory.Build.props`, which can keep projects from importing the root file.

This MSBuild scan does not evaluate imports or conditions, and it cannot prove effective
policy. The Meziantou step also inspects applicable diagnostic configuration. For each
project, target framework, and supported build configuration, inspect evaluated levels,
modes, warning settings, and selected SDK analyzer configuration:

```
dotnet msbuild '<project>' -p:TargetFramework='<framework>' -p:Configuration='<configuration>' \
  -getProperty:AnalysisLevel,AnalysisMode,AnalysisLevelSecurity,AnalysisModeSecurity,AnalysisLevelReliability,AnalysisModeReliability,AnalysisLevelPerformance,AnalysisModePerformance,EnableNETAnalyzers,TreatWarningsAsErrors
```

An empty category property can inherit the global value. It proves neither failure nor
satisfaction alone. Check nested imports and diagnostic overrides. When effective policy is
uncertain, report it and ask instead of adding duplicate settings. Do not claim that `All`
enables every legacy rule. The SDK documents exceptions.

## Meziantou Installation and Rule Policy

### ConfigureAwait Hard Exclusion

Never enable or recommend a Roslyn diagnostic whose purpose is to require, prohibit, or
otherwise enforce calls to `ConfigureAwait`. Examples include `CA2007`, `MA0004`,
`xUnit1030`, and equivalent rules from any analyzer. Keep every such diagnostic disabled,
even when category-wide settings or all-rule selection would enable it. Exclude these IDs
from the selected inventory and per-ID error entries. When existing configuration enables
one, add a per-ID `none` override through the applicable configuration owner and verify the
effective severity. Never ask whether to enable one or edit source to satisfy one. When
configuration precedence prevents a verified `none` override, stop before changing
analyzer policy and report the blocker.

Set every Meziantou rule in `Usage`, `Performance`, and `Security` to `error`, including
disabled-by-default rules, except diagnostics covered by this hard exclusion. Keep
`TreatWarningsAsErrors=true`. Enabled warnings outside these categories also fail builds.
Do not enable unrelated categories or change another analyzer policy merely to configure
Meziantou.

1. **Inspect existing ownership.** Evaluate `PackageReference`, `GlobalPackageReference`,
   package versions, and imports for every supported C# project, framework, and
   configuration. Include tests and nested props. Reuse compatible existing references,
   versions, and asset metadata. A central `PackageVersion` alone does not install an
   analyzer. Ask before resolving conflicting versions, missing build assets, or
   intentional project exclusions. Preserve legacy blocks and verify their hashes before
   editing their files.
2. **Install missing references.** Reuse an exact compatible version already selected by
   the repository. Otherwise resolve the newest stable version from the configured
   authorized source for the public ID `Meziantou.Analyzer`, follow repository version-age
   constraints, and pin the result. Preserve package mappings and add no feed without
   approval. Treat `Meziantou.Analyzer` as a confirmed-public ID. Add it to the
   `public_lookup_allowlist` before lookup. Confirm compiler compatibility by comparing
   the package `analyzers/dotnet/roslyn*` folders with the selected SDK compiler version.
   Target framework alone proves no compatibility. Choose the newest compatible stable
   version that meets the repository age constraint. Stop and report unavailable version
   or compatibility evidence instead of upgrading the SDK or an existing pin unasked.
3. **Follow package conventions.** Before installation, inspect lock files and ask before
   regenerating them. This applies with or without central management. Assess the added
   public package under Package Maintenance and record its findings. With Central Package
   Management, the repository existing analyzer pattern wins. When other analyzers use
   `PackageVersion` plus versionless `PackageReference` items, add the missing exact
   `PackageVersion` for `Meziantou.Analyzer` to the owning `Directory.Packages.props`, then
   add only missing versionless references. When no analyzer pattern exists, add a
   `GlobalPackageReference` with the exact version in the applicable
   `Directory.Packages.props`. Global references provide private development assets
   automatically. Record the added package and version under `package_changes`, and
   authorized lock-file changes under the owning step `changed_files`. Without central
   management, add versioned `PackageReference` items through the existing shared props or
   individual projects. Ordinary references use `PrivateAssets="all"`. Preserve or repair
   asset metadata only with conflict approval. Verify effective analyzer and build assets
   in every existing project. Add no duplicate item, manual package import, or new
   package-management system.
4. **Freeze the rule inventory.** Read the rule table in the installed package `README.md`,
   or use official documentation or descriptors matched to that exact version. Save the
   inventory and its source hash under `<results>/tmp/analyzers`. Select all IDs whose
   category is `Usage`, `Performance`, or `Security`, including rules disabled by default,
   except diagnostics covered by the ConfigureAwait Hard Exclusion. Verify IDs against the
   installed analyzer. Do not use the moving `main` documentation to infer an older
   package rule. Repeat inventory verification after an authorized version change or when
   projects resolve different versions.
5. **Check diagnostic conflicts.** Inspect applicable `.editorconfig` and `.globalconfig`
   files, including inherited and nested files, evaluated `GlobalAnalyzerConfigFiles`,
   `MeziantouAnalysisMode`, `NoWarn`, and warning-as-error settings. Search source
   suppression attributes and pragmas for the selected IDs, including blanket
   suppressions. A repository-authored lower severity, suppression, or deliberate
   exclusion needs a decision even when a higher-precedence entry could hide it, except
   for ConfigureAwait diagnostics. Show each other conflict ID, file, scope, and effect.
   Preserve it and ask before changing it. Apply the ConfigureAwait hard exclusion without
   asking, including when it requires a higher-precedence per-ID `none` override. Package
   descriptor defaults and shipped default configuration are not manual conflicts. Preserve
   unrelated rules, generated-code policy, and existing broader enforcement. For other
   known cross-analyzer conflicts, verify installed rules and ask for per-ID decisions
   before edits instead of changing tests.
6. **Set per-ID errors.** Reuse the repository analyzer configuration owner. When a legacy
   hashed `meziantou` block holds lower severities, preserve it and ask before adding
   higher-precedence entries, except per-ID `none` overrides required by the ConfigureAwait
   Hard Exclusion. After approval, add missing entries outside the block through the chosen
   configuration owner. Never extend or rewrite the hashed body. Otherwise create a root
   `.editorconfig` with a `[*.cs]` section, without adding `root=true`. Add only missing
   `dotnet_diagnostic.MAxxxx.severity = error` entries for the version-matched IDs. In an
   existing `.globalconfig`, use its global per-ID form and verify that every affected
   project includes it. Preserve sections, precedence, formatting, and legacy blocks.
   Category-only keys cannot enable disabled rules and can affect other analyzers. An
   explicit `MeziantouAnalysisMode` supplies per-ID global settings that also defeat
   category-only keys. Do not set `all-warnings` or `all-errors` just to cover the selected
   categories. Those modes change unrelated rules.
7. **Verify effective enforcement.** Reevaluate package references, loaded analyzer
   assemblies, and analyzer configuration for each project, framework, and supported
   configuration. Check selected IDs after nested overrides and command-line options. A
   quiet build proves neither analyzer loading nor disabled-rule enablement. When effective
   evidence is uncertain, add a known violation to a disposable target copy. The scratch
   worktree or copy must carry the target props and configuration. Build there and confirm
   that the selected diagnostics fail. Never add the violation to the target. Stop and ask
   when enforcement remains uncertain.

Use the [Meziantou installation and configuration reference](https://github.com/meziantou/Meziantou.Analyzer#configuration),
[Meziantou rule documentation](https://github.com/meziantou/Meziantou.Analyzer/tree/main/docs),
and [Microsoft diagnostic severity scope](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/configuration-options#scope).
The docs link explains rules. The installed version defines the inventory.

## Banned APIs

A banned API list enforces a convention that the compiler cannot know. Suggest it when
legal C# code can break a project rule, such as a direct clock read. Ask before you add
`Microsoft.CodeAnalysis.BannedApiAnalyzers`, because it is not an authorized analyzer
addition.

1. Add the package with `PrivateAssets="all"` through the repository package convention.
2. Add `BannedSymbols.txt` as an `AdditionalFiles` item in the root `Directory.Build.props`.
3. Write one `symbol;message` line per banned call. Use `T:`, `M:`, or `P:` prefixes. Make
   the message name the replacement, such as a `TimeProvider` parameter.
4. List exact symbols only. The analyzer misses overloads and wrappers, such as
   `TimeProvider.System.GetUtcNow()` when the list names `DateTime.UtcNow`.
5. Ask before marking an existing violation with a narrow `[SuppressMessage]`. Record each
   approval under `authorized_suppressions`. Add no global suppression.
6. Verify enforcement with a disposable violation, as the Meziantou verification requires.

## Existing Code Fixes and Verification

1. **Capture findings.** Build with both analyzer policies enabled and the Repository
   Command Contract. A failing production project hides findings in its dependents, so
   capture iteratively: fix, rebuild, and repeat. For a broader inventory, you can add
   `-p:TreatWarningsAsErrors=false` to a diagnostic-only build. Never use it as gate
   evidence. It relaxes warning promotion only. Per-ID `error` severities still stop
   dependents, so keep capturing iteratively. Record diagnostic IDs, source locations,
   project, framework, and severity. Analyzer findings introduced by this policy authorize
   fixes in this step, not weaker gates or a broader product audit.
2. **Fix production first.** Apply deterministic, behavior-preserving code fixes only to
   non-generated production source. Inspect `dotnet format analyzers --help` for the
   installed SDK. Use explicit production `--include` paths, test `--exclude` paths, a
   diagnostic filter, and `--severity info` to cover reported severities. Record a fix
   report under `<results>/tmp` and inspect the diff immediately. Omit `--include-generated`.
   Never run an unrestricted solution-wide fixer over test source. Preserve published API
   contracts and observable behavior. Ask before a fix changes public names, signatures, or
   behavior, even when a code fix provider offers it.
3. **Fix remaining findings.** Review rules without safe code fixes and make the smallest
   behavior-preserving manual corrections. Include SDK and pre-existing third-party
   findings that block the build. Unavailable automatic fixes do not excuse unresolved
   errors. Preserve unrelated code and formatting. Record blockers and stop when a safe fix
   needs an unresolved contract or behavior decision.
4. **Protect existing tests.** Leave test source unchanged by default. When an existing
   test compile or analyzer error requires an edit after production fixes, make only the
   minimal behavior-preserving correction and record its diagnostic and necessity. This
   exception needs no additional approval unless the edit changes behavior or conflicts
   with repository instructions. Keep assertions, expected values, cases, and fixtures
   intact. Never rewrite, delete, skip, or weaken tests to match changed production
   behavior or silence a finding. Build and test each necessary test correction, and
   preserve baseline failures as blockers.
5. **Verify the retained tree.** Rebuild and run the recorded local test scope, and confirm
   actual test execution. Recheck every supported build configuration and target framework
   covered by the command contract. Review source diffs for accidental test or
   generated-code edits, and revalidate after any safe restoration. A formatter exit code
   or an empty fix report does not replace build and test evidence. Stop and report
   unresolved errors or failed required checks.
6. **Record exceptions and evidence.** Ask before adding any suppression, severity
   reduction, or gate exception outside the preauthorized ReferenceTrimmer runtime
   exceptions and the ConfigureAwait hard exclusion. Record each authorization under
   `authorized_suppressions`. Record package version and ownership, rule inventory and
   hash, effective configuration, conflicts, automatic and manual fixes, necessary test
   edits, commands, and results under `steps.analyzers`. Keep performance-analyzer fixes
   separate from benchmark claims. This step runs no benchmarks.
