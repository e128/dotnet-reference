# Analyzer Rule Counts
*Updated: 2026-12-18T21:49:00Z*

The count of analyzer rules that the repository enables at error, per package in
`Directory.Packages.props`. The table is generated. Regenerate it with
`scripts/rule-count.sh --write` after a package change. `scripts/check.sh` runs
`scripts/rule-count.sh --check` and fails when the snapshot is stale.

The same check fails when a rule from a pinned package resolves to `off`. A
package bump can add an off-by-default rule that no config line reaches. Add
`dotnet_diagnostic.<ID>.severity = error`, or `= none` with a reason.

<!-- rule-count:begin -->
| Package                                    | Version       | Rules | At error | Blanket | Promoted | Below error |
| ------------------------------------------ | ------------- | ----: | -------: | ------: | -------: | ----------: |
| CancelCop.Analyzer                         | 1.52.52       |    50 |       42 |      42 |        0 |           8 |
| CryptoHives.Foundation.Threading.Analyzers | 0.7.79        |    11 |        6 |       6 |        0 |           5 |
| E128.Analyzers                             | 3.38.0        |   405 |      403 |     402 |        1 |           2 |
| HttpClient.Resilience.Analyzers            | 0.1.216       |    27 |       21 |      21 |        0 |           6 |
| Meridian.Analyzer                          | 0.8.0         |    63 |       12 |      12 |        0 |          51 |
| Meziantou.Analyzer                         | 3.0.355       |   245 |      235 |     179 |       56 |          10 |
| Microsoft.CodeAnalysis.Analyzers           | 5.12.0        |    52 |       48 |      48 |        0 |           4 |
| Microsoft.CodeAnalysis.BannedApiAnalyzers  | 5.6.0         |     3 |        3 |       3 |        0 |           0 |
| Microsoft.CodeAnalysis.CSharp.CodeStyle    | 5.12.0        |   119 |      113 |     113 |        0 |           6 |
| Microsoft.CodeAnalysis.PublicApiAnalyzers  | 5.6.0         |    23 |       13 |      10 |        3 |          10 |
| Microsoft.VisualStudio.Threading.Analyzers | 18.13.4       |    28 |       27 |      27 |        0 |           1 |
| PerformanceSharp.Analyzers                 | 5.6.1         |   133 |      117 |     117 |        0 |          16 |
| PolySharp                                  | 1.17.1        |     1 |        1 |       1 |        0 |           0 |
| Roslynator.Analyzers                       | 5.1.0         |   197 |      179 |     152 |       27 |          18 |
| Roslynator.CodeAnalysis.Analyzers          | 5.1.0         |    11 |       11 |      11 |        0 |           0 |
| Roslynator.Formatting.Analyzers            | 5.1.0         |    51 |       37 |       0 |       37 |          14 |
| SecuritySharp.Analyzers                    | 5.6.1         |    67 |       53 |      53 |        0 |          14 |
| SharpSource                                | 1.33.4        |    66 |       65 |      64 |        1 |           1 |
| SonarAnalyzer.CSharp                       | 10.38.0.16364 |   460 |      442 |     314 |      128 |          18 |
| ZeroAlloc.Analyzers                        | 1.13.2        |    64 |       38 |      38 |        0 |          26 |
| **Total**                                  |               |  2076 |     1866 |    1613 |      253 |         210 |
<!-- rule-count:end -->

## Method

The tool loads the analyzer assemblies of every pinned package from the NuGet
cache, or downloads the package when the cache does not hold it. It reads
`SupportedDiagnostics` and `IsEnabledByDefault` for each analyzer. It resolves
the effective severity from the root `.globalconfig` and the `[*.cs]` section of
`.editorconfig`, with `TreatWarningsAsErrors` applied.

`At error` counts a rule whose effective severity is `error` or a promoted
warning. `Blanket` counts enabled-by-default rules that the bulk
`dotnet_analyzer_diagnostic.severity` key reaches. `Promoted` counts
off-by-default rules that a config line sets to `error`. `Below error` counts
the rest.

The `E128.Analyzers` row reads the local build at `artifacts/bin/E128.Analyzers`,
because `Directory.Build.targets` applies that analyzer to every project. Build
the solution before you regenerate the snapshot.

A diagnostic id counts once per package. `ROS0003` ships in both Roslynator
packages, so the total row counts it twice.

## Related

- [analyzers.md](../analyzers.md): the package table
- [rule-details.md](rule-details.md): the rule behavior pages
