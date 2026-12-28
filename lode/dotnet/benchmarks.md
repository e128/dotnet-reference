# Benchmarks
*Updated: 2026-12-28T16:30:39Z*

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

The local gate uses the podman SDK container and the committed baseline. See [performance-gate.md](../infrastructure/performance-gate.md) for the gate contract. The analyzer package baseline is `benchmarks/baselines/package-analyzers.json`. The reference app baseline is `benchmarks/baselines/reference-app.json`.

## Candidate Capture

The session policy in `AGENTS.md` treats every code change that improves a
benchmark as an analyzer and code-fixer candidate. Record the changed shape, the
benchmark evidence, the score, and the existing owner in
[analyzer-candidates/index.md](analyzer-candidates/index.md). A mechanical
rewrite carries a code-fixer candidate beside its analyzer row.

## Profile Findings

A Linux container run on 2026-12-22 compared base commit `b8ccce7f` with the branch over one sample compilation. Each side used three short runs in the same container. The base measured 23.1 ms mean and 4.83 MB allocation per compile. The branch measured 20.8 ms mean and 4.34 MB allocation per compile. That is a reduction of about 10 percent for both time and allocation.

- Compilation-wide identifier token prefilters in `SyntaxTokenScan` skip action registration when an analyzer's required identifier token is absent from every syntax tree. The branch adds these gates to analyzers that resolved types or registered operation block actions for every compilation.
- Operation block actions in `UnzeroedSecretBufferAnalyzer` and `WallClockElapsedAnalyzer` are skipped when the required identifier tokens are absent. This avoids building the operation tree for those rules.
- `XunitTestHelper.IsTestCompilation` and `MetadataTypes.Find` cache per-compilation results in `ConditionalWeakTable` and `ConcurrentDictionary` instances.
- The committed baseline records the lowest-allocation sample from three short runs. The in-process toolchain shows occasional allocation outliers, so a single run is not reliable.
- The base commit baseline was stale at 3.60 MB from 2026-12-15. The current base commit measured 4.83 MB, so the recorded baseline reflects the branch state.

A 2026-12-23 rerun of `MultiStringEqualsOrChainAsync` compared `5b0c5100` with the hardening defect follow-up branch. The container used 4 CPUs and 4 GB, and seven base and branch runs alternated. The one-minute load average read 4.6 to 8.7, so the host was not quiet. The base mean was 741 us and the branch mean was 771 us, a difference inside the run noise. Allocation per operation stayed between 102,294 and 102,794 bytes, and Gen0 and Gen1 collected zero times. A sampled thread-time profile puts 0.15 percent inclusive time in `MultiStringEqualsOrChainAnalyzer.AnalyzeNode`. The branch changes no MultiString analyzer code.

The web endpoints show 10 to 17 KB per request in the test server. The framework
and the test client own most of that. The provider-free host in `Program.cs`
lowered endpoint allocations by about 2.3 KB per request. `GetRecentTenAsync`
copies the ring buffer with `List<T>.CopyTo` and `Array.Reverse`, which measured
42.31 ns against 48.67 ns for the old per-element loop on a default job. The
reference-app baseline stays at its Linux arm64 capture and was not regenerated
on macOS arm64.

## Related

- [performance.md](performance.md): runtime knobs and the profiling ladder
- [performance-gate.md](../infrastructure/performance-gate.md): baseline gate and weekly workflow
- [project-structure.md](project-structure.md): solution layout
