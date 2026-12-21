# Analyzer Testing
*Updated: 2026-12-21T16:37:45Z*

How a test drives an analyzer and a code fix. The harness types live in
`Microsoft.CodeAnalysis.CSharp.Testing`. The repo wrapper lives in
`tests/E128.Analyzers.Tests/CodeFixTestRunner.cs`.

Run the suite with `scripts/test.sh ClassName` or `scripts/test.sh --all`.
Never run raw `dotnet test`. See [.NET Testing](../testing.md).

## Markup Forms

The verifier reads the expected diagnostic from the source text. Each form
answers a different question.

| Form          | Use                                                  |
| ------------- | ---------------------------------------------------- |
| `[|code|]`    | An analyzer that declares exactly one descriptor      |
| `{\|E128NNN:code\|}` | A named diagnostic, for any analyzer           |
| `{\|#0:code\|}`     | A keyed location, paired with `.WithLocation(0)` |
| `$$`          | A bare position, paired with `.WithLocation(line, column)` |

`[|code|]` misbehaves on a multi-descriptor analyzer, and most E128 analyzers
declare one descriptor per rule. Write the named form
`{|E128NNN:code|}`.

Two diagnostics on one line need the full closing form `|#1}`. The short form
cannot resolve which marker closes which span.

`.WithSpan(new FileLinePositionSpan(...))` checks the span and its length.
`.WithLocation(...)` checks the start position only.

## Expected Compiler Diagnostics

An analyzer runs on a buffer that can fail to compile. A test source that does
not compile needs the compiler diagnostic marked in the source, or the verifier
reports an unexpected diagnostic:

```csharp
int x = {|CS0029:"abc"|};
```

Marking the compiler error is the test of a guard path. A rule that reads a
symbol with no binding must stay silent, and the test proves it.

## What a Code Fix Test Asserts

`VerifyCodeFixAsync` runs four checks:

1. The expected diagnostics are reported.
2. The fixed result holds no diagnostic that a fix can still repair.
3. Applying one fix at a time produces the expected output.
4. Fix All produces the expected output, when the provider offers one.

Check 4 means every code fix test exercises the fix-all provider. A provider
that returns a broken `FixAllProvider` fails a test that never mentions fix-all.

Set the fixed text equal to the input text to assert that a diagnostic is
reported with no fix offered.

Keep the analyzer and the fix in one test. A split test loses checks 3 and 4
and duplicates the source text.

### A CompilationEnd Rule Needs SkipLocalDiagnosticCheck

A rule that tags its diagnostic with `WellKnownDiagnosticTags.CompilationEnd`
reports a non-local diagnostic. The code fix harness refuses it by default with
"Code fix is attempting to provide a fix for a non-local analyzer diagnostic".
Set `CodeFixTestBehaviors = CodeFixTestBehaviors.SkipLocalDiagnosticCheck` and
the harness drives the provider. `SealedByDefaultCodeFixTests` and
`ImmutableArrayDefaultCodeFixTests` follow this shape.

A fix that adds a using directive lands with a blank line between the last
directive and the first member. Write the source and the fixed text with that
blank line in place, or the diff fails on whitespace alone.

## Supply a Configuration Option

`TestState.AnalyzerConfigFiles` holds a global config. Add it before the run:

```csharp
test.TestState.AnalyzerConfigFiles.Add(
    ("/.globalconfig", "is_global = true\ne128_minimum_framework_version = 100"));
```

`is_global = true` is the header that makes the file global. Without it, the
keys do not reach `GlobalOptions`.

`TestState.AdditionalFiles` takes `(filename, content)` tuples, for a rule that
reads a structured file. See [configuration.md](configuration.md).

## Roslyn Version Alignment

The testing packages depend on an older Roslyn than the analyzer may use. When a
rule uses a language feature that the pinned testing Roslyn lacks, override the
Workspaces package in the test project to match the analyzer version.

```xml
<PackageReference Include="Microsoft.CodeAnalysis.CSharp.Workspaces"
                  Version="$(RoslynVersion)" />
```

The misalignment surfaces either as a parse failure in the test source or as a
load exception. Both read like an analyzer defect.

## Obsolete Package Surface

The framework-suffixed packages (`.MSTest`, `.NUnit`, `.XUnit`) are obsolete.
Use the generic verifiers. The migration changes three things:

- Drop the suffix from the package name.
- Import `Microsoft.CodeAnalysis.CSharp.Testing` instead of the framework
  sub-namespace.
- Add the verifier type argument:
  `CSharpAnalyzerVerifier<TAnalyzer, DefaultVerifier>`.

No package declares xUnit v3 support. Treat that combination as unverified, and
confirm the test count in the run output.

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
- `scripts/internal/fixer-strict-warnings.sh` fails a fixer test that omits
  `StrictWarnings` and has no allowlist entry. The allowlist in
  `scripts/internal/fixer-strict-warnings-allowlist.txt` holds the files that
  predate the gate. Each line is a ratchet target: convert the file, then delete
  the line. A new fixer test uses `StrictWarnings`.
- `scripts/internal/fixer-decline-coverage.sh` fails when a fixer has no test
  file that calls `NoFixAsync`. A test file counts when its text names the
  provider and calls `NoFixAsync`, so a provider covered by an analyzer-named
  test file counts as covered. The allowlist in
  `scripts/internal/fixer-decline-allowlist.txt` holds the providers that
  predate the gate. Each line is a ratchet target: add the decline case, then
  delete the line. A new fixer ships with its decline test.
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
- `ReferenceAssemblies` default to the version in `tests/.globalconfig` through
  `e128_minimum_framework_version`.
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

- [New Analyzer Checklist](new-analyzer-checklist.md): pitfalls and gates
- [Analyzer Configuration](configuration.md): the option the test supplies
- [Code Fix Patterns](code-fix-patterns.md): the fix a test drives
- [.NET Testing](../testing.md): runner, categories, conventions
