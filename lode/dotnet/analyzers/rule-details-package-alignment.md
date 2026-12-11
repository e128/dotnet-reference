# Rule Details: Package Version Alignment
*Updated: 2026-12-10T21:30:10Z*

E128326 reports a `PackageVersion` in `Directory.Packages.props` that sits below
the highest patch of its .NET major and minor line. The code fix raises the pin
to that version. See
[package-version-alignment.md](../../infrastructure/package-version-alignment.md).

## Input

The analyzer registers `RegisterAdditionalFileAction`. It reads only a file
named `Directory.Packages.props`, without case sensitivity. The package ships
`build/E128.Analyzers.targets`, which adds `$(DirectoryPackagesPropsPath)` to
`AdditionalFiles` when `ManagePackageVersionsCentrally` is true. A consumer
without central package management adds the file by hand.

## Membership

`CorePackageTrain` owns two explicit lists. `Families` holds the prefixes that
one servicing build publishes together. `Independent` holds packages under those
prefixes that version on their own cadence, for example
`Microsoft.Extensions.AI` and `Microsoft.Extensions.Http.Resilience`. The list
also covers packages that publish `major.minor.0` on their own feature cadence,
such as `Microsoft.Extensions.AmbientMetadata.Application` and
`Microsoft.Extensions.StaticAnalysis`. `Contains` requires a family match and no
independent match. A prefix matches only at a dot boundary, so
`Microsoft.ExtensionsExtra` stays out.

## Grouping

A group key is the major and minor version plus the chain of `Condition`
attributes on the element and its ancestors. A `net9.0` pin does not compare
with a `net10.0` pin, and a `10.0` pin does not compare with a `10.1` pin. A pin
with no condition compares only with other unconditional pins.

## Eligibility

`TryParseVersion` accepts a plain three-part version of .NET 9 or later. A
prerelease, a range, a floating version, a property reference, a two-part
version, a four-part version, and a 4.x or 2.x line stay out. Malformed XML
stays silent. Each accepted pin is recorded with the exact span of its version
value.

## Report And Fix

The rule reports every pin below the group maximum. It never asks for a
downgrade. The diagnostic carries the target in `TargetVersion`. The fix
replaces the value span and nothing else, so comments, attribute order,
indentation, and line endings stay. Fix All covers Project and Solution, and it
edits a props file shared by several projects once.

## Tests

`CorePackageVersionAlignmentAnalyzerTests` covers membership, cross-family
alignment, numeric ordering, condition chains, unsupported shapes, and malformed
XML. `CorePackageVersionAlignmentCodeFixTests` drives the provider through an
`AdhocWorkspace`, because the Roslyn test harness applies fixes only to source
documents. It covers a single fix, Fix All across groups, out-of-order
diagnostics, and one shared file.

## Limits

The rule never reads a NuGet feed. The target is the highest pin in the file,
not a value that NuGet publishes. A restore reports NU1102 when the target does
not exist for a package. The rule reads `Directory.Packages.props` only, so a
`VersionOverride` in a project file is outside it. Each project that reads the
file reports its own copy, so a build log can list one finding once per project.

## Related

- [rule-details-reliability.md](rule-details-reliability.md): other reliability rules
- [package-layout.md](package-layout.md): the package build asset
- [../analyzer-candidates/catalog.md](../analyzer-candidates/catalog.md): the shipped rule table
