# Benchmarks
*Updated: 2026-12-18T13:00:23Z*

## Overview

`benchmarks/E128.Benchmarks` is an executable project that holds BenchmarkDotNet starter benchmarks. A human must review the cases. They cover the public surface, not a measured hot path. The solution file lists the project in its `/benchmarks/` folder.

| Class                       | Subject                                                                    |
| --------------------------- | -------------------------------------------------------------------------- |
| `CoreBenchmarks`            | `Greeter`, `GreetingService`, and `InMemoryGreetingRepository`             |
| `WebEndpointBenchmarks`     | `GET /`, `POST /greetings`, and `GET /greetings` of the Web project        |
| `AnalyzerBenchmarks`        | Three E128 analyzers, each alone and together, over one sample compilation |
| `PackageAnalyzerBenchmarks` | Every analyzer in the `E128.Analyzers` assembly over one sample service    |

Each class uses `[MemoryDiagnoser]`. The packages are in [dep-map.md](../dotnet-reference/dep-map.md).

## Invariants

- BenchmarkDotNet rejects a sealed benchmark class. Each class is public and unsealed. A doc comment on the class states this.
- E128005 skips a class whose base type is `object`. `SealedClassTests` loads only the Core assembly. Neither gate covers this project. See [architecture-testing.md](architecture-testing.md).
- `benchmarks/.globalconfig` sets CA1515 to `none` at `global_level = 101`. BenchmarkDotNet needs public types. It also sets E128227 to `none` for the fixed in-process response and CC001 to `none` because BenchmarkDotNet owns the run loop. See [analyzers.md](analyzers.md).
- `EntryPoint` replaces a top-level `Program`. The Web project exposes `Program` through `InternalsVisibleTo`, and a second `Program` causes CS0436.
- `EntryPoint.Main` sets the working directory to `AppContext.BaseDirectory`. `WebApplicationFactory` reads `MvcTestingAppManifest.json` from the working directory. A relative path in a command-line argument resolves against that folder, so pass absolute paths.
- `EntryPoint.Main` adds `InProcessEmitToolchain` to the default config, so the benchmarks run in the host process. JIT and tiering state carries over between cases.
- `EntryPoint.Main` recognizes `--gate` and selects `Job.ShortRun` with 32 invocations and 8 warmups. The performance gate passes this flag.
- `AnalyzerBenchmarks` builds the sample compilation once, so the numbers show warm analyzer cost. It throws when the sample has a compile error. `GlobalSetup` throws when an analyzer reports no diagnostic.
- `PackageAnalyzerBenchmarks` measures the consumer build path. It finds each `[DiagnosticAnalyzer]` type in the analyzer assembly by reflection, so a new rule joins the run without an edit.
- `PackageAnalyzerBenchmarks` runs `CompilationWithAnalyzers` with `concurrentAnalysis: false` so allocation is deterministic.
- `PackageAnalyzerBenchmarks` references every trusted platform assembly of the host runtime. `GlobalSetup` throws when it finds no analyzer or the run reports no diagnostic. The code fixers are not measured.
- `CoreBenchmarks` uses a `FixedGreetingRepository` with no greetings for the save benchmark, and a seeded in-memory repository for the read benchmark.

## Running

Run the project in Release. The `EntryPoint` doc comment holds the command line. Prefer a Linux container, because production runs on Linux. Treat a macOS run as a reference only. Build the project alone with `scripts/build.sh --project E128.Benchmarks`.

The local gate uses the podman SDK container and the committed baseline. See [performance-gate.md](../infrastructure/performance-gate.md) for the gate contract.

## Candidate Capture

The session policy in `AGENTS.md` treats every code change that improves a
benchmark as an analyzer and code-fixer candidate. Record the changed shape, the
benchmark evidence, the score, and the existing owner in
[analyzer-candidates/index.md](analyzer-candidates/index.md). A mechanical
rewrite carries a code-fixer candidate beside its analyzer row.

## Profile Findings

A Linux container run on 2026-12-15 measured the whole analyzer package at about 20.9 ms and 3.60 MB of allocation for one sample compilation. The cost is spread across the rules, not concentrated in one rule. The largest shares come from Roslyn binding inside `GetSymbolInfo` and from syntax action registration.

- Compilation-wide identifier token prefilters in `SyntaxTokenScan` skip action registration when an analyzer's required identifier token is absent from every syntax tree.
- `XunitTestHelper.IsTestCompilation` and `MetadataTypes.Find` cache per-compilation results in `ConditionalWeakTable` and `ConcurrentDictionary` instances.
- The committed baseline records the lowest-allocation sample from three short runs. The in-process toolchain shows occasional allocation outliers, so a single run is not reliable.

The web endpoints show 12 to 17 KB per request in the test server. The framework and the test client own most of that. The `CoreBenchmarks` cases run in tens of nanoseconds. The app code holds no measured hot path.

## Related

- [performance.md](performance.md): runtime knobs and the profiling ladder
- [performance-gate.md](../infrastructure/performance-gate.md): baseline gate and weekly workflow
- [project-structure.md](project-structure.md): solution layout
