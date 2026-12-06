# EventArgsEmptyAllocation Port Record
*Updated: 2026-12-05T18:45:03Z*

## Source

- Package: PerformanceSharp.Analyzers 5.3.1
- Rule: PSH1022
- Docs: https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/PSH1022.md
- License: MIT
- Original severity: Warning

## Target

- Rule ID: E128276
- Category: E128-Performance
- Severity: Warning
- Code fix: yes
- Analyzer: `src/E128.Analyzers/Performance/EventArgsEmptyAllocationAnalyzer.cs`
- Fixer: `src/E128.Analyzers.CodeFixers/Performance/EventArgsEmptyCodeFixProvider.cs`
- Tests: `tests/E128.Analyzers.Tests/EventArgsEmptyAllocationAnalyzerTests.cs`
- Fix tests: `tests/E128.Analyzers.Tests/EventArgsEmptyCodeFixTests.cs`

## Clean-Room Checklist

- [x] Read the source rule docs, not the source implementation.
- [x] Wrote the tests from the documented cases.
- [x] Implemented the detector with the E128 helpers and symbol checks.
- [x] Compared the report span with the source rule.
- [x] Recorded every intentional divergence.
- [x] Confirmed that the source package is not installed, so no `none` entry is needed.
- [x] Added the README rule row and section.
- [x] Recorded the source package, version, license, and URL in
      [analyzer-package-ports.md](../../../lode/decisions/analyzer-package-ports.md).

## Source Examples

The source doc reports `new EventArgs()`, a qualified `new System.EventArgs()`,
and a target-typed `new()`. It stays silent for a derived type, a construction
with an initializer, and a differently named type alias.

## Parity Matrix

| Source case | E128 test | Result |
| ----------- | --------- | ------ |
| Parameterless constructor | `Reports_WhenTheParameterlessConstructorIsUsed` | pass |
| Qualified constructor | `Reports_WhenTheQualifiedConstructorIsUsed` | pass |
| Target-typed constructor | `Reports_WhenTheTargetTypedConstructorIsUsed` | pass |
| Derived type | `Silent_WhenTheTypeIsDerived` | pass |
| Initializer | `Silent_WhenTheCreationCarriesAnInitializer` | pass |
| Type alias | `Silent_WhenATypeAliasNamesTheType` | pass |
| Fix the unqualified form | `CodeFix_ReplacesTheUnqualifiedConstructor` | pass |
| Fix the qualified form | `CodeFix_KeepsTheQualifiedType` | pass |
| Fix the target-typed form | `CodeFix_ReplacesTheTargetTypedConstructor` | pass |

## Divergences

- None. The fix keeps a written type qualification. For a target-typed `new()`,
  the fix writes `EventArgs.Empty` and adds `using System;` when it is absent.
- The source package is not installed. If it lands later, set PSH1022 to `none`
  with E128276 as the owner.
