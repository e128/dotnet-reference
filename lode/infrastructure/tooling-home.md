# Tooling Home
*Updated: 2026-12-06T14:00:06Z*

Every repeated action starts as a C# file-based app. A shell script is the fallback.

## Tiers

1. A C# file-based app at `tools/<name>/Program.cs`. The SDK runs it with `dotnet run`, with no project file and no project reference. This is the default home for a parse, a syntax tree, a validation, a report, and git or dotnet orchestration. The app inherits the root `Directory.Build.props`, so it keeps the full analyzer policy.
2. A shell script at `scripts/<name>.sh`. It holds a shim that forwards flags to a tool and returns its exit code. It also holds a text pipeline too small to earn a compile step: one input shape, no parse, no branch.
3. Native AOT, single file. Publish every app a user, a schedule, or a container runs.

## Why the app leads

The order follows measured cost, not taste.

- A Native AOT service observed around 17 MB resident while idle, against about 120 MB on the JIT runtime (as of 2026-12).
- Startup reaches the first output below the JIT warm path, because the native image carries no runtime to initialize.
- Build and deployment size drop with the trim.

The compiler is the other half of the reason. A shell pipeline carries no type system and no analyzer policy. A file-based app fails the build on the same rules as product code.

## Native AOT

- A published app sets `PublishAot`, `PublishSingleFile`, and `OptimizationPreference=Size`.
- `Directory.Build.props` applies the trim, the size preference, and invariant globalization whenever `PublishAot` is true. A project declares the property and inherits the rest.
- A tool that only runs from this repository keeps `PublishAot=false`. A run-only tool pays nothing for a native image, and the ILC step would add minutes to every edit.
- Invariant globalization is on for every Release build. A culture-sensitive API behaves differently there. Verify it before you depend on one.

## Never Rust or Go

Authored automation is C#, Bash, or Nushell.

A rewrite in Rust or Go costs a second toolchain, a slower compile and debug cycle, per-platform setup, and a smaller package ecosystem. It buys nothing the file-based app lacks, and it turns a one-language repository into a multi-language one.

An installed binary stays, and you call it as the rule or skill directs. `rg` and `fd` are Rust, and the shell authoring floor already depends on both.

Do not add another compiled third-party binary without a decision record in `lode/decisions/`. Write no Rust or Go tool of your own.

## Shape of a tool

```csharp
#:property PublishAot=false
#:include Runner.cs

return Runner.Run(args);
```

- `Program.cs` holds the synthesized entry point. Roslynator RCS1060 forbids several types in one file, so every other type lives in an included file.
- A tool writes JSON with `Utf8JsonWriter`. Reflective serialization fights the trim and AOT analyzers.
- A tool takes its own artifacts path when the repository sets `ArtifactsPath`, because every file-based app shares the virtual project name `Program.cs`.

The repository holds one file-based app: `tools/analyzer-rule-count`, exposed as
`scripts/rule-count.sh`. `tools/Directory.Build.props` imports the root props, so
the app keeps the full analyzer policy. `tools/Directory.Packages.props` imports
the root pins and adds the Roslyn references that the app loads at run time. The
app sets `PublishAot=false` and writes its output under `artifacts/tools`.
`scripts/check.sh` runs the app with `--check`, so a broken tool or a stale
snapshot fails the gate before a caller runs it.

## Related

- [shell-authoring.md](shell-authoring.md): tool prerequisites and the shell lint gate
- [script-performance.md](script-performance.md): Bash performance rules and the byte-diff check
- [claude-code-maintenance.md](claude-code-maintenance.md): rule ownership and the harness layout
