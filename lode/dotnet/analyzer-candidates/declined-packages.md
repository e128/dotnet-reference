# Declined Analyzer Packages
*Updated: 2026-12-06T00:46:04Z*

The 2026-12-05 package review checked each package below and declined it. A
package passes only with a release inside the six-month window, a permissive
license, public rule evidence, and analyzer-only assets. The adopted packages
and the license evidence live in the
[adoption decision](../../decisions/analyzer-package-adoption.md).

| Package | Version | Reason |
| ------- | ------- | ------ |
| Dotnetarium.Analyzers.SCS | 1.4.0 | LGPL-3.0-or-later. The repository allows MIT, Apache-2.0, or BSD. |
| SecurityCodeScan | 3.5.4 | LGPL-3.0, and outside the maintenance window |
| ErrorProne.NET.CoreAnalyzers | 0.1.2 | Outside the maintenance window |
| ErrorProne.NET.Structs | 0.1.2 | Outside the maintenance window |
| NetFabric.Hyperlinq.Analyzer | 2.3.0 | Outside the maintenance window |
| NonCopyableAnalyzer | 0.7.0 | Outside the maintenance window |
| Microsoft.CodeAnalysis.PerformanceSensitiveAnalyzers | 3.3.1 | Outside the maintenance window |
| ClrHeapAllocationAnalyzer | 3.0.0 | Outside the maintenance window |
| SmartAnalyzers.MultithreadingAnalyzer | 1.1.31 | Outside the maintenance window |
| StructuredLogging.Analyzers | 0.2.0 | Outside the maintenance window |
| ReflectionAnalyzers | 0.3.1 | Outside the maintenance window |
| ExhaustiveMatching.Analyzer | 0.5.0 | Outside the maintenance window |
| RuntimeContracts.Analyzer | 0.4.3 | Outside the maintenance window |
| SerilogAnalyzer | 0.15.0 | Outside the maintenance window, and the repository uses `Microsoft.Extensions.Logging` |
| Lindhart.Analyser.MissingAwaitWarning | 3.2.0 | Outside the window, and it duplicates AsyncFixer and CS4014 |
| Nullable.Extended.Analyzer | 1.19.0 | Four rules that duplicate E128043 and MA0191 |
| Menees.Analyzers | 4.0.2 | Style-heavy rules that conflict with the repository conventions |
| Philips.CodeAnalysis.MaintainabilityAnalyzers | 2.2.0 | More than 80 rules with conflicts on static methods, headers, and naming |
| Qowaiv.Analyzers.CSharp | 2.9.0 | Rules for Qowaiv library conventions |
| Faithlife.Analyzers | 1.8.2 | Rules for Faithlife libraries |
| CSharpIsNullAnalyzer | 0.2.19 | Null-test syntax is style, not security, performance, or reliability |
| Philips.CodeAnalysis.SecurityAnalyzers | Not published | NuGet has no package |
| Octopus.Nevermore.Analyzers | 25.0.2840 | Rules for the Nevermore ORM |
| Swevo.PollyAnalyzers | 1.0.1 | Rules for Polly, which the repository does not use |
| Swevo.AutoBus.Analyzers | 1.3.0 | Rules for AutoBus, which the repository does not use |
| LinqContraband | 5.18.0 | Rules for EF Core, which the repository does not use |
| AutoMapperAnalyzer.Analyzers | 2.30.110 | Rules for AutoMapper, which the repository does not use |
| Reins.Analyzers | 0.1.1 | Rules for AI application guardrails |
| ANcpLua.Analyzers | 3.0.0 | Deferred. The helper-API band does not apply. Revisit for the AOT and trim rules. |
| Microsoft.CodeAnalysis.Analyzers | 5.12.0 | Deferred. The rules govern analyzer authoring, not app code. |
| Trax.Analyzers | 1.72.0 | Deferred. Broad package, mostly cultural rules. |
| HotPathGuard.Analyzers | 0.2.0 | Dropped after the trial. The candidate hot paths are analyzer callbacks, and a marker adds a public attribute to the analyzer package. |

## Related

- [Skipped Decisions](skipped-decisions.md): declined rule shapes
- [Adoption Decision](../../decisions/analyzer-package-adoption.md): the adopted packages
- [Analyzer Packages](../analyzers.md): the installed package table
