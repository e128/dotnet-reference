# Licensing
*Updated: 2026-12-26T18:51:58Z*

The repository uses a split license. The analyzer projects and their tests are
MIT. Every other file is MITNC-1.0.

| Path                                  | License   |
| ------------------------------------- | --------- |
| `src/E128.Analyzers/`                 | MIT       |
| `src/E128.Analyzers.CodeFixers/`      | MIT       |
| `src/E128.Analyzers.Union/`           | MIT       |
| `tests/E128.Analyzers.Tests/`         | MIT       |
| `tests/Corpus/`                       | MIT       |
| Every other file                      | MITNC-1.0 |

The root [LICENSE](../../LICENSE) states the scope. The analyzer and test paths
use [src/E128.Analyzers/LICENSE](../../src/E128.Analyzers/LICENSE).

## Package Metadata

`src/E128.Analyzers/E128.Analyzers.csproj` declares the MIT license with a
SPDX expression:

```xml
<PackageLicenseExpression>MIT</PackageLicenseExpression>
<None Include="LICENSE" Pack="true" PackagePath="" Visible="false" />
```

`PackageLicenseExpression` and `PackageLicenseFile` are mutually exclusive.
The package packs the local MIT `LICENSE`, not the root MITNC-1.0 file.

## Rationale

License scanners read the nuspec SPDX expression. A custom license file needs
text matching and cannot enter an OSI or GPL-3.0-compatible allowlist. MITNC-1.0
is not OSI-approved and is not GPL-3.0-compatible. The split gives consumers a
recognized MIT package while the rest of the repository stays MITNC-1.0.
The split addresses [issue #328](https://github.com/e128/dotnet-reference/issues/328),
which requested MIT for the NuGet package.

## Invariants

- `scripts/analyzer-package-test.sh` asserts the nuspec expression `MIT` and
  the MIT text at the package `LICENSE`.
- The package must not pack the root `LICENSE`.
- The root README and the analyzer README state the split scope.
- The documentation site links the analyzer MIT license.

## Related

- [Summary](../summary.md): repository snapshot and license scope.
- [Analyzer Package Layout](../dotnet/analyzers/package-layout.md): package metadata and assets.
