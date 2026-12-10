# Analyzer Package Adoption
*Updated: 2026-12-10T14:48:17Z*

Eight third-party packages are adopted across three batches. Each entry records
the version, the license, and the decision. `.globalconfig` holds the active
severity of every adopted rule.
Every adopted third-party package is pinned and carried with
`PrivateAssets="all"`. Every overlap names one owner. The new rule is `none`
when an installed rule owns the shape.

## E128.Analyzers (self)

- The repository applies its own rules through the local projects
  `src/E128.Analyzers` and `src/E128.Analyzers.Union`. `Directory.Build.targets`
  adds both as analyzer project references.
- The repository does not reference the published `E128.Analyzers` package. A
  package reference loads a second copy of the same analyzer DLLs. The compiler
  load context then resolves one copy against the other copy's assembly
  version, and the main build failed with `AD0001`.
- `Directory.Build.targets` imports the local
  `src/E128.Analyzers/build/E128.Analyzers.targets`. That import supplies the
  compiler host guard and the `Directory.Packages.props` additional file for
  E128326.
- `scripts/analyzer-package-test.sh` packs the analyzer and builds fixture
  consumers from a local feed. That path tests the package that consumers
  restore.
- The root `.editorconfig` sets the eight E128 categories to `error` and sets
  `e128_max_complexity = linear` under `[*.cs]`.
- The package carries `PrivateAssets="all"` for a consumer, so it never
  propagates into a packed consumer.

## Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0

- License: MIT. Repository: https://github.com/dotnet/roslyn
- The root `BannedSymbols.txt` holds the policy list. `Directory.Build.props`
  adds it once as an `AdditionalFiles` item.
- RS0030, RS0031, and RS0035 stay at `error`.
- `Activator.CreateInstance(Type)` is not banned. The benchmark and test
  projects create analyzer instances from compile-time types.

## SecuritySharp.Analyzers 5.3.1

- License: MIT. Repository: https://github.com/glennawatson/RoslynCommonAnalyzers
- Thirteen rules duplicate an E128 or RS0030 owner and are `none`. The reasons
  sit beside each `.globalconfig` line.
- SES1508 stays enabled for the open fail-open guard candidate.
- The package ships five Roslyn slots. The base build loads the 5.9 slot and
  the union build loads the 5.12 slot.

## DotnetSecurityAnalyzers 0.3.0 (removed)

- License: MIT. Repository: https://github.com/abdulrahman-haroon/dotnet-security-analyzers
- The package is no longer referenced. Five unowned shapes are E128 rules:
  E128281 (endpoint without authorization), E128282 (hardcoded JWT signing
  key), E128283 (weakened security cookie), E128284 (secret in appsettings),
  and E128285 (hardcoded password argument). See
  [Analyzer Package Ports](analyzer-package-ports.md).
- DSA002 maps to E128241, which also reports `SetIsOriginAllowed` with an
  always-true lambda beside `AllowCredentials`. DSA004 stays declined, because
  SES1506 and SES1512 own the shape. DSA008 stays declined, because E128166
  owns the shape and includes `cvv`.
- Directory.Build.props and Directory.Packages.props carry no
  DotnetSecurityAnalyzers entry.

## Meridian.Analyzer 0.8.0

- License: MIT. Repository: https://github.com/the-erratic-ensemble/Meridian.Analyzer
- The trial keeps the reliability and performance rules. The release ships 63.
- The controller, Serilog, Redis, EF, architecture, and readability rules are
  `none`.
- Fourteen ported shapes are `none` with an E128 owner from E128327 to E128344.
  The current at-error count lives in
  [rule-counts.md](../dotnet/analyzers/rule-counts.md).

## PerformanceSharp.Analyzers 5.3.1

- License: MIT. Repository: https://github.com/glennawatson/RoslynCommonAnalyzers
- The release ships 133 rules across six families. The package uses five Roslyn
  slots, so the 5.9 slot runs the base build and the 5.12 slot runs the union
  build.
- The batch keeps the allocation, collection, string, and API selection rules.
  Ten rules duplicate an E128, Roslynator, or Meziantou owner and are `none`.
- PSH1007 is kept. The `in_parameter_excluded_types` option excludes the Roslyn
  analysis context structs, which the host passes by value.

## ZeroAlloc.Analyzers 1.13.2

- License: MIT. Repository: https://analyzers.zeroalloc.net/
- The release ships 64 rules. The batch keeps the memory, LINQ, boxing, value
  type, data layout, and AOT rules.
- Six ported shapes are `none` with an E128 owner: ZA0108, ZA0110, ZA0111,
  ZA0301, ZA0302, ZA0803. The sealing rule defers to E128005. ZA0801 applies
  only below `net7.0`, so it is inert on `net11.0`. The rest duplicate E128, PSH,
  or Roslynator.
- Three allocation rules are `none` in `tests/.globalconfig`, because they
  measure test fixtures.

## CancelCop.Analyzer 1.52.52

- License: MIT. Repository: https://github.com/georgepwall1991/CancelCop.Analyzer
- The release ships 53 diagnostics. The batch keeps cancellation propagation,
  CTS lifetime, async stream, `BackgroundService`, and sync-over-async rules.
- Eight rules duplicate CA2016, E128, or VSTHRD and are `none`.
- CC009 is `none` in the two analyzer-project `.editorconfig` files, because
  their loops walk one compilation. App, library, and test code keep the rule.
- CC001, CC009, and CC053 are `none` in test and benchmark projects at
  `global_level = 101`. The xUnit runner and BenchmarkDotNet own the run loop.
- The release ships no `ConfigureAwait` rule, so the section needs no entry.

## HttpClient.Resilience.Analyzers 0.1.216

- License: MIT. Repository: https://github.com/georgepwall1991/HttpClient.Resilience.Analyzers
- The release ships 27 rules. The batch keeps the lifetime, handler,
  resilience, response lifetime, cancellation, and typed-client rules.
- HCR041, HCR042, and HCR043 own unsafe-method retries and hedging. No installed
  rule owns that shape.
- Six rules are `none`. HCR087 defers to E128277, the ported rule.
- HCR061 reported two benchmark reads. Each one calls
  `EnsureSuccessStatusCode()` before it reads the body.

## CryptoHives.Foundation.Threading.Analyzers 0.7.79

- License: MIT OR Apache-2.0. Repository: https://github.com/CryptoHives/Foundation
- The release ships 11 rules for `ValueTask` misuse. The batch keeps the field,
  closure, and async-lock shapes.
- Five rules are `none`. CHT001 and CHT008 defer to CA2012. CHT002 and CHT005
  defer to E128008. CHT011 defers to RCS1174.
- The package targets `netstandard2.0` and has no dependencies.

## AsyncFixer 2.1.0 (removed)

- License: Apache-2.0. Repository: https://github.com/semihokur/AsyncFixer
- The package is no longer referenced. Its three unowned shapes are E128 rules:
  E128278 (unawaited async call in a using block), E128279 (nested task from
  `TaskFactory.StartNew`), and E128280 (task result discarded by a delegate
  conversion). See [Analyzer Package Ports](analyzer-package-ports.md).
- AsyncFixer01, AsyncFixer02, and AsyncFixer03 were declined, because installed
  rules already own the shapes: RCS1174 and VSTHRD202 for redundant async/await,
  MA0042 and S4462 for blocking calls, and E128007, S3168, MA0147, VSTHRD101,
  and MER0051 for async-void methods and delegates.
- Directory.Build.props and Directory.Packages.props carry no AsyncFixer entry.

## IDisposableAnalyzers 4.0.8 (removed)

- License: MIT. Repository: https://github.com/DotNetAnalyzers/IDisposableAnalyzers
- The package is no longer referenced. Six ownership shapes are E128 rules:
  E128286 (created disposable not disposed), E128287 (discarded creation),
  E128288 (injected parameter disposed), E128289 (returned disposed instance),
  E128290 (task returned from a using scope), and E128291 (reference type in
  finalizer context). See [Analyzer Package Ports](analyzer-package-ports.md).
- The other 20 rules were declined. Fourteen have an E128, CA, or S owner, and
  six are design or style heuristics.
- Directory.Build.props and Directory.Packages.props carry no
  IDisposableAnalyzers entry.

## HotPathGuard.Analyzers 0.2.0

- Dropped. The only candidate hot paths are Roslyn callbacks in the shipped
  analyzer. Marking one adds a public attribute reference to the package. No
  rule covers a shape that E128 does not already own.

## Build Cost

The analyzer packages raise the clean build to a median of 80.24 seconds on an idle
machine (three runs, 2026-12-05). The baseline was 81.54 seconds. A mixed-load
sample measured 108.79 seconds and is not comparable. Repeat the idle
measurement after a later package change because the spread is wide.

## Related

- [Decision Records](summary.md): how to use this page
- [Analyzer Packages](../dotnet/analyzers.md): the package table
- [Analyzer Package Ports](analyzer-package-ports.md): the three ported rules
- [Skipped Decisions](../dotnet/analyzer-candidates/skipped-decisions.md): the declined packages
