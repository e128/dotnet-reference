# Analyzer Test Harness
*Updated: 2026-12-23T04:13:08Z*

## Repo Harness

- Every analyzer test routes through `AnalyzerTestRunner.VerifyAsync`. That
  runner owns the test object, the default reference set, and the optional
  files and compilation switches. `AnalyzerTestOptions` carries the non-default
  settings.
- The runner takes one diagnostic, a `DiagnosticResult[]`, or two diagnostics
  as separate arguments. A test names the expected set it has, and the runner
  wraps it.
- Call the runner directly from the test. A private `VerifyAsync` helper earns
  its place only when it injects setup the call cannot express: a stub preamble,
  a reference set, a language version, or an options value tied to a parameter.
  A helper that only renames the call is deleted.
- Set `AnalyzerTestOptions.OutputKind` to `ConsoleApplication` to test valid top-level statements.
- Use the shared runner unless the test needs setup the options do not cover.
  The exceptions include extra projects with separate references and an empty
  metadata reference for the fail-closed path.
- Route a code fix test through `CodeFixTestRunner.RunAsync` for a fix and
  `CodeFixTestRunner.NoFixAsync` for a decline. `CodeFixTestOptions` carries the
  compiler-diagnostics, test-behavior, equivalence-key, action-index,
  unsafe-compilation, markup-handling, and fix-all-iteration settings. It also
  carries `AdditionalReferences`, as `AnalyzerTestOptions` does.
- A fixer that synthesizes code passes `options: CodeFixTestRunner.StrictWarnings`.
  It validates compiler warnings, matching the consumer's `TreatWarningsAsErrors`.
  Keep the input snippet warning-free, so the check lands on the fixed output.
- A snippet declares its own stub for a framework type the analyzer resolves by
  metadata name. The stub keeps the reference set package-free, so no CS1701
  arrives from an older `System.Runtime`. `Xunit.Assert` and `Xunit.FactAttribute`
  are the working example, and the analyzer finds them through
  `Compilation.GetTypesByMetadataName`.
- A snippet that trips a warning by design disables that warning with a
  `#pragma` line inside the snippet. The pragma is fixture text, not a repository
  suppression, so the runner keeps `CompilerDiagnostics.Warnings`. CS4014 on the
  unawaited call under test and CS0649 on an unassigned field are the cases.
- A snippet names only internal types, so no public member needs an XML comment.
  A stub type that must stay public carries a `<summary>` line.
- Two warnings can also come from the snippet's own declaration form. A public
  test class under documentation analysis raises CS1591, and a field that no code
  assigns raises CS0649. Disable them in the same `#pragma` line.
- `StrictWarnings` also sets `ResidualDiagnosticIds`. That option runs every
  E128 analyzer over the source and over the fixed text, then fails on a rule
  that only the fixed text reports. The comparison is by rule ID, so a rule the
  snippet already tripped stays quiet. A fix that clears its own rule and trips
  another one fails here.
- `StrictWarnings` also checks convergence. When the fixed text differs from the
  source, the fixer's own rule must not report there. A fix that leaves its rule
  firing fails. A test that expects a residual diagnostic sets `FixedExpected`
  and skips this check.
- `scripts/internal/fixer-strict-warnings.sh` fails any test file that runs a
  fixer (`RunAsync` or `RunKeepDiagnosticAsync`), whatever its name, without
  `StrictWarnings` or an allowlist entry. The allowlist in
  `scripts/internal/fixer-strict-warnings-allowlist.txt` is a ratchet: its count
  may not rise against the merge base. Convert a file, then delete its line.
- `scripts/internal/fixer-decline-coverage.sh` fails when a fixer has no test
  file that calls `NoFixAsync`. A test file counts when its text names the
  provider and calls `NoFixAsync`, so a provider covered by an analyzer-named
  test file counts as covered. The allowlist in
  `scripts/internal/fixer-decline-allowlist.txt` holds the providers that
  predate the gate. Its count may not rise against the merge base, so a new
  fixer ships with its decline test. See the ratchet in shipping.md.
- A decline test needs a reachable guard. The analyzer must report a diagnostic
  where the guard fails. A guard that only rechecks the reported node type
  cannot fire. Confirm reachability before you author the test. Keep the
  allowlist line and record the reason when no input reaches the guard.
- Every allowlisted line carries one of two reasons. A `defensive guard` line
  means the analyzer reports only where the guard passes. A `no decline branch`
  line means the fixer offers an action for every reported diagnostic.
- A fixer that registers an action and then returns the document unchanged
  fails `NoFixAsync` with "a fix was offered that made no changes". Move the
  unsatisfiable check in front of `CodeFixRegistration.Register`, so the fixer
  declines instead of offering a no-op.
- A reachable decline comes from an analyzer that accepts more shapes than the
  fixer can rewrite. Four shapes recur: a value default, a signature change the
  fixer refuses, syntax the rewrite cannot express, and an unbraced statement
  that the try/finally wrapper cannot wrap.
- A snippet that models analyzer-author code takes `RoslynApiReferences.All`
  as its additional references. The set holds the host `Microsoft.CodeAnalysis`
  and `Microsoft.CodeAnalysis.CSharp` assemblies, so no package restore runs.
- The shared stub types live in `tests/E128.Analyzers.Tests/TestStubs.cs`. The
  shared `ReferenceAssemblies` sets live in `tests/E128.Analyzers.Tests/TestReferences.cs`.
  A test takes its reference set from `TestReferences` instead of declaring a
  package list inline, so one version pin covers every consumer.
- `TestReferences.Net80Consumer` and `TestReferences.Net90Consumer` model a consumer on an
  older target framework. The constructor form stays outside the E128062 pattern, so a test
  passes them as `AnalyzerTestOptions.References` or as the `references` argument of
  `CodeFixTestRunner.RunAsync` with no suppression. `DownlevelConsumerTests` holds the rules that
  suggest an API from a later .NET version. A rule stays silent when the API is absent, and a fix compiles there.
- `AnalyzerTestRunner` runs `MessageCheckedAnalyzerTest`. It formats every message of the rule
  under test and fails when a format argument is missing. Roslyn then returns the raw format
  text with its placeholders.
- A markup expectation carries no message. Set `AnalyzerTestOptions.MessageArguments` to assert
  the message arguments too. The list holds one argument array per diagnostic, in source order:
  `new AnalyzerTestOptions { MessageArguments = [["Mid"], ["Other"]] }`.
  `DiagnosticMessageArgumentTests` holds the sweep.
- Fix All with one diagnostic equals a single fix. A fixer that adds a using, a member, or a
  sibling node needs a case with two diagnostics in one document, so the batch fixer merges two
  edits. `FixAllMultipleDiagnosticsTests` holds those cases.
- A type-level analyzer sees every partial declaration. Add a two-document partial case through
  `AnalyzerTestOptions.Sources` or the `string[]` overload. The `SealedByDefault`,
  `ImplementIDisposable`, and `DuplicateJsonPropertyName` tests hold examples.
- `StubConformanceTests` checks each `System` or `Microsoft` type in `TestStubs.cs` against the
  real reference assemblies: kind, modifiers, and member signatures. Its `KnownDrift` list holds
  the drift that predates the test. Fix a stub, then delete its entry.
- `CorpusDiagnosticsTests` runs every analyzer over `tests/Corpus/` and compares the result with
  `diagnostics.expected.txt`. The snapshot is two-sided: a new report and a lost report both
  fail. `SharedHelpers.cs` holds reporting and silent pairs for rules that lean on the shared
  helpers. Run the class with `UPDATE_CORPUS_SNAPSHOT=1` to rewrite the snapshot, then read the
  diff. The dogfood baseline stays one-sided: a stale row prints a note only.
- `AnalyzerFixtureCoexistenceTests` is the crash net. It runs every base and union analyzer over
  every harvested snippet and fails on an analyzer exception, with the analyzer name.
- `BranchCoverageAssertionGuardTests` fails a test in a `*BranchCoverage*` file that reaches no
  assertion. An `Assert` call or a runner call counts, also through a helper in the same class.
- `TestReferences.Default` is `ReferenceAssemblies.Net.Net100`, because the pinned analyzer
  testing package has no Net110 set. Every runner reads it. The
  `e128_minimum_framework_version` option drives only the stale-reference rule.
- `CompilationSettings` applies the settings the two runners share: the unsafe switch, the
  language version, diagnostic suppressions, extra sources, and extra references. Change one of
  them there, not in a runner.
- Repository-level tests share three helpers. `RepositoryRoot.Path` finds the directory that holds
  `E128.Reference.slnx`. `HostReferences.All` lists the host framework assemblies.
  `FixtureHarvest.ReadSamplesAsync` collects the C# snippets from the analyzer tests and the
  analyzer README.
- `SupportedDiagnosticsCoverageTests` sweeps every analyzer type by reflection
  and asserts that each static `DiagnosticDescriptor` field reaches
  `SupportedDiagnostics`, and that no analyzer ships with an empty set. The
  reflection sits in helper methods because E128090 reports test reflection that asks for a non-public member.
- The analyzer harness enables a descriptor that is disabled by default. To
  test the default, assert `IsEnabledByDefault` on the descriptor.
- xUnit v3 runs on the Microsoft Testing Platform. Only `scripts/test.sh`
  works.

## Test Organization by Behavior

Add a test for a missing branch to the existing analyzer or code fix test class.
If that class spans several files, name each partial file for the behavior it tests.
Keep separate coverage-named files that have not yet moved to a behavior suite.
Assert the diagnostic outcome or the code fix result through the test runner.

A branch that no valid input reaches gets no test. Two examples are the
`context is null` guard in `Initialize` and a null syntax root in a fix
provider. Do not pin a production defect as expected behavior. Report it
instead.

The NuGet package `E128.Analyzers` carries three assemblies: `E128.Analyzers`,
`E128.Analyzers.CodeFixers`, and `E128.Analyzers.Union`. Add their branch totals
to get the package surface. As of 2026-11-16T22:58:32Z, the first two covered
about 91 percent of their branches. See [Code Coverage](../code-coverage.md) for
collection and the CI floors.

## Related

- [Analyzer Testing](testing.md)
