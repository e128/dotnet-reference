# Tooling Home
*Updated: 2026-12-29T16:21:37Z*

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
- `tools/Directory.Build.props` sets one artifacts path per app, keyed by the app directory name. Every file-based app shares the virtual project name, so a shared path makes `dotnet run` reuse the wrong binary.

The repository holds nine file-based apps. `tools/analyzer-rule-count` is
exposed as `scripts/rule-count.sh`. `tools/tdd-track` holds the TDD failure
classifier, which `scripts/tdd-track.sh` calls for `classify` and `analyze`.
`tools/comment-scan` holds the non-doc comment line rule, which
`scripts/comment-scan.sh` calls for `count` and `list`. `tools/semver-compare`
holds semver precedence, which `scripts/internal/analyzer-release-check.sh`
calls for a version comparison. `tools/package-align` holds version drift
detection and repair for `Directory.Packages.props`, which
`scripts/package-align.sh` calls for `check` and `fix`. `tools/test-affected`
holds the change-to-test mapping, which `scripts/test-affected.sh` calls.
`tools/pr-body` holds the pull request body renderer, which
`scripts/pr-body.sh` calls. `tools/clone-scan` holds the duplicate method body
gate, which `scripts/clone-scan.sh` calls. `tools/candidate-register` searches
and appends rows in the analyzer candidate register through
`scripts/candidate-register.sh`. Both `search` and `add` accept `--root DIR`.
A recognized flag cannot supply a missing option value. See [Clone Scan](#clone-scan). See
[Package Version Alignment](package-version-alignment.md) and
[Agent Workflow Scripts](agent-workflow-scripts.md). The comment and
semver apps carry `self-test` and `prop-test` modes, and the property mode uses
CsCheck.
`tools/Directory.Build.props` imports the root props, so each app keeps the full
analyzer policy. `tools/Directory.Packages.props` imports the root pins and adds
the Roslyn references that the analyzer app loads at run time. Each app sets
`PublishAot=false`, and the analyzer app writes its output under `artifacts/tools`.
`scripts/check.sh` runs the analyzer app with `--check`, so a broken tool or an
off-by-default rule with no severity line fails the gate before a caller runs it. The classifier app outputs
JSON through `JsonNode`, which needs no reflective serializer.

## Clone Scan

`tools/clone-scan` parses every C# file under `src/` and `tests/`. It hashes each method, constructor, accessor, and local function body of 40 tokens or more. A name that the body declares becomes a numbered placeholder. A copy with new names or a new access modifier keeps its hash. A different call or a different literal changes the hash.

`tools/clone-scan/baseline.txt` holds the accepted groups as a hash and a member count. The baseline only shrinks:

1. Run `scripts/clone-scan.sh --check` to fail on a new group or a grown group. The output names every member.
2. Run `scripts/clone-scan.sh --update` after you remove a copy. It drops or lowers baseline lines and never adds one.
3. `--init` writes the first baseline and refuses when one exists. `--self-test` runs the seeded rename and access-modifier cases.

The 2026-12-22 baseline holds 57 groups. Most are analyzer `Initialize` bodies, which RS1025 and RS1026 keep inline.

## Related

- [shell-authoring.md](shell-authoring.md): tool prerequisites and the shell lint gate
- [script-performance.md](script-performance.md): Bash performance rules and the byte-diff check
- [claude-code-maintenance.md](claude-code-maintenance.md): rule ownership and the harness layout
