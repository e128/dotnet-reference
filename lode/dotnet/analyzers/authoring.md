# Analyzer Authoring
*Updated: 2026-12-28T23:30:30Z*

Rules for a new or changed rule in `src/E128.Analyzers`. Read
[new-analyzer-checklist.md](new-analyzer-checklist.md) before you write the
first line of a rule. It owns the netstandard2.0 limits, the nullable surprises,
the API gates, the symbol-matching pitfalls, and the generated-code policy. The
test harness lives in [testing.md](testing.md).

## Rule Registration

- Pass a category string of the form `"E128-<Area>"` to the `DiagnosticDescriptor`,
  such as `"E128-Security"`. The prefix lets a consumer select one area with
  `category-E128-Security`. List the same value in
  `AnalyzerReleases.Unshipped.md`.
- Declare `internal const string DiagnosticId = "E128NNN"` in the analyzer
  class. The value is unique and continues the last assigned number.
- Add the rule to `src/E128.Analyzers/AnalyzerReleases.Unshipped.md`. See
  [Release Tracking](../release-tracking.md).
- Add the row to the rule table in `src/E128.Analyzers/README.md`. Verify the
  table with `scripts/readme-table-diff.sh --analyzer`.
- Write the analyzer under `src/E128.Analyzers/<Category>/`. Write its code fix
  under `src/E128.Analyzers.CodeFixers/<Category>/`. Write its tests under
  `tests/E128.Analyzers.Tests/`.
- Add the public type and constructor rows to
  `src/E128.Analyzers/PublicAPI.Unshipped.txt` for a new analyzer, and to
  `src/E128.Analyzers.CodeFixers/PublicAPI.Unshipped.txt` for a new code fix
  provider. RS0016 fails the build until each row exists. See
  [Public API Baseline](../../decisions/public-api-baseline.md).
- Add `[Trait("Category", "CI")]` to every new test method.
- Cover every branch of a new analyzer or code fixer from the first pass. A rule with one firing test fails the changed-file branch floor of 85 percent. Run `scripts/coverage.sh --gate-only` before push. `scripts/check.sh --ship` runs the same gate.
- Name the type after the rule, not after the assembly. The assembly name carries `E128`, so a type such as `GeneratedRegexAnalyzer` needs no infix. A type name with the infix is a public API change to remove.

## Category And Folder

The descriptor category is a function of the namespace, and the namespace
mirrors the source folder. `AnalyzerStructureTests.EveryAnalyzerCategoryMatchesItsFolder`
reads every descriptor in the base and union assemblies and compares its
category with a frozen map. The map is also the category allowlist, so a new
folder or a new category fails the gate. The release metadata gate cannot catch
this shape, because a copy-pasted descriptor and its release row can drift
together.

The map holds two exceptions:

- `FileSystem` maps to `E128-Design`. Both path rules report there.
- One descriptor in `GeneratedRegexAnalyzer` reports in `E128-Security`, because
  a missing match timeout is a denial-of-service risk. Its other five
  descriptors report in `E128-Reliability`.

## Package README

`src/E128.Analyzers/README.md` ships as the NuGet package page
(`PackageReadmeFile`) and appears on nuget.org. Update its rule tables, its
"What each rule catches" sections, and its code examples in the same change as
any rule edit. Cover a new rule, a rename, a category change, a severity change,
and a new or removed code fix. A stale rule table makes the package look
unmaintained.

## Choosing the Analysis API

- Analyze with `IOperation` or `ISymbol`. Fall back to `SyntaxNode` only when
  neither expresses the check.
- Resolve a type with `Compilation.GetTypeByMetadataName` inside
  `RegisterCompilationStartAction`.
- Expect `null` from that call when two references declare the same type.
  `MetadataTypes` wraps the `GetTypesByMetadataName` lookup for that case.

## Generated Code

Most rules pass `GeneratedCodeAnalysisFlags.None`. The policy and the opt-in
cases live in the
[checklist](new-analyzer-checklist.md#generated-code).

## Initialize Prologue

Every analyzer repeats the same prologue: the null guard,
`ConfigureGeneratedCodeAnalysis`, and `EnableConcurrentExecution`. A 2026-11-26
deduplication pass tried to extract the prologue into one shared helper. The
build failed: RS1025 and RS1026 require those two calls inline in the
`Initialize` body, and they do not see through a helper method. Do not extract
the prologue. Copy it, as every shipped rule does.

## Partial Declarations

Probed behavior at the Roslyn version this repository pins (2026-11-12):

- A `SyntaxKind.Attribute` node action fires for an attribute on a partial
  property or partial method declaration, with and without an implementation
  part, in one file or across files, even when the implementation part sits in
  a generated file.
- A symbol action delivers a partial class symbol once, at the first part.
  It delivers a partial property or partial method symbol once per part. A
  rule that reports one diagnostic per member calls
  `PartialMembers.IsImplementationPart` first and skips the implementing
  event, so one logical member reports once. See the helper table in
  [shared-helpers.md](shared-helpers.md).
- A rule that reports on a shape a partial declaration can carry needs one
  partial-shape fixture. The attribute-on-partial-property-without-
  implementation form marks the compiler error CS9248 on the identifier. See
  `GeneratedRegex_PartialPropertyWithoutImplementation_StillFires` in
  `tests/E128.Analyzers.Tests/GeneratedRegexE128AnalyzerTests.cs`.

## Code Fixes

Validate every precondition before you call `RegisterCodeFix`. A registered fix
that returns the document unchanged shows you a code action that does nothing.

Inherit `E128CodeFixProviderBase`. The base owns the fix-all provider and the
syntax root fetch. Override `RegisterFixesAsync(context, root)` for a fix that
reads the root. `AnalyzerStructureTests.EveryFixerDerivesFromTheBase` fails a
fixer outside the base. Its allowlist holds only the additional-file fixer.

Mark the fixer `[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(T))]`
and `[Shared]`. The IDE and `dotnet format` load a fixer through MEF, and the
fixer tests build the type directly. `AnalyzerStructureTests.EveryFixerIsExportedAndShared`
fails a missing attribute or an export name that differs from the type name.

```csharp
protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
{
    var span = context.Diagnostics[0].Location.SourceSpan;
    if (root.FindNode(span, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
    {
        return Task.CompletedTask;
    }

    context.RegisterCodeFix(
        CodeAction.Create(Title, ct => FixAsync(context.Document, invocation, ct), Title),
        context.Diagnostics);

    return Task.CompletedTask;
}
```

For trivia handling and fix-all behavior, see
[code-fix-patterns.md](code-fix-patterns.md). The failure modes found in
practice and the pre-registration checklist live in
[code-fix-failure-modes.md](code-fix-failure-modes.md).

## Tests

- Route code fix tests through `CodeFixTestRunner` in
  `tests/E128.Analyzers.Tests/CodeFixTestRunner.cs`.
- Write the snippet as a raw string literal (`"""`).
- Cut the snippet to the code that reproduces the diagnostic.
- Mark the reported span with `{|E128NNN:code|}`. Do not set line or column.

## Related

- [new-analyzer-checklist.md](new-analyzer-checklist.md): pre-flight checks,
  netstandard2.0 constraints, nullable surprises, and generated-code policy
- [testing.md](testing.md): harness types, markup forms, and option injection
- [shared-helpers.md](shared-helpers.md): helpers to call before you write a copy
- [C# Conventions](../csharp-conventions.md): idioms and constructs to avoid
- [Analyzers](../analyzers.md): main analyzer documentation
