# Foundation

Setup branch, baseline check, and legacy setup markers. Run this step first.

## Setup Branch

1. Identify the target repository root. It must be the root of a git work tree
   (`git rev-parse --show-toplevel` equals the target path). Stop when it is not.
2. Require a clean working tree:
   `git status --porcelain=v1 --untracked-files=all --ignore-submodules=none` prints
   nothing. Stop and list the changes when it prints anything. Do not stash, reset, or
   clean.
3. Find the default branch with `git symbolic-ref --short refs/remotes/origin/HEAD` and
   strip `origin/`. When that is unset, use `main` or `master`, whichever exists as a
   remote-tracking or local ref, in that order. Stop when none exists.
4. Check for `origin` with `git remote get-url origin`.
   - When it exists, infer the host. `github.com` is GitHub. `dev.azure.com` or
     `visualstudio.com` is Azure DevOps. Anything else is unknown. Record the host. Run
     `git fetch --quiet origin <default>`. A failed fetch is a note, not a stop. Say the
     base may be stale.
   - When it does not exist, record the host as unknown, skip the fetch and the remote
     branch check, and note that remote freshness is unverified.
5. The setup branch is `ai-sdlc-readier/setup`. Stop when it exists locally
   (`refs/heads/ai-sdlc-readier/setup`) or as a remote-tracking ref. Also stop when a
   local branch named `ai-sdlc-readier` blocks the nested ref. When `origin` exists, run
   `git ls-remote --exit-code --heads origin refs/heads/ai-sdlc-readier/setup`. Exit code
   0 means the branch exists on `origin`. Exit code 2 means it does not. Record any other
   failure, such as being offline, as unverified. A prior run can have an open pull
   request. Ask the developer whether to reuse or delete the branch. Do neither without
   explicit direction. To resume an authorized branch, verify the branch, working-tree
   changes, setup-file versions, and evidence for each completed step. Revalidate stale
   checks and preserve the working tree.
6. Record the base revision (`git rev-parse` of the base ref). Create the branch from the
   remote-tracking default ref when it exists, else from the local default branch, with
   `git switch --no-track -c ai-sdlc-readier/setup <base>`. The `--no-track` flag keeps a
   plain push from targeting the default branch.

Record the host, default branch, base revision, branch, outcome, and any error or
stale-base note.

## Baseline Check

Run this on the setup branch before any setup edit.

1. Enumerate the tracked `.csproj` files and the root `.sln` and `.slnx` files with
   `git ls-files`. Stop when there is no `.csproj`. Read each project as XML. Stop on a
   project that is not SDK-style: no `Sdk` attribute and no `Sdk` import.
2. Record each project's declared `TargetFramework` and `TargetFrameworks` as raw text.
   Mark a project as inherited or unknown when it declares none, or when the declaration
   is conditional or contains a `$(property)` reference. Preserve every declared
   framework in all later steps, including multi-targeting. Do not add, remove, or change
   one.
3. Detect the test framework from `PackageReference` entries. `xunit*` is xUnit
   (`xunit.v3*` is xUnit v3). `NUnit*` is NUnit. `MSTest*` or the `MSTest.Sdk` project SDK
   is MSTest. Packages can also come from `Directory.Build.props` or
   `Directory.Packages.props`, so look there before reporting that the repository has
   none. Preserve the repository framework. Add no test framework when none exists.
4. Choose the target. Use an explicit developer selection, or the solution named by
   repository build instructions, otherwise the single root solution, else the only
   `.csproj`. Verify the target exists. A documented nested solution is eligible. Stop
   and ask when evidence conflicts, several candidates remain, or several projects exist
   with no selection. Record the choice as `target`.
5. Check the SDK with `dotnet --version` from the repository root. This flow requires .NET
   SDK 10 or 11. Stop with a clear message when the major version is outside that range
   or `global.json` selects a missing SDK. Stop when `global.json` exists and cannot be
   parsed.
6. Detect the test runner. Find the `global.json` that `dotnet` resolves, the nearest one
   at or above the repository root. When its `test.runner` is
   `Microsoft.Testing.Platform`, the repository uses MTP.
7. Record the revision (`git rev-parse HEAD`), branch, SDK version, and the finalized
   Repository Command Contract. Take the pre-build process and local Git configuration
   snapshots. Preserve the first-build snapshots across revalidation.
8. Build with the recorded command contract, otherwise
   `dotnet build '<target>' -nodeReuse:false -p:UseSharedCompilation=false`. Prefix a
   target that starts with `-` with `./`.
9. Test with the recorded command contract, otherwise
   `dotnet test '<target>' --no-build`. Under MTP, use `dotnet test --solution '<target>'
   --no-build` for a solution and `--project` for a project. Keep the selected
   configuration and test scope.
10. Stop and report the failure when the build or tests fail, with the last 200 lines of
    output. A failed baseline stops setup. Do not edit the repository to make it pass.
11. Verify HEAD and the branch are unchanged and `git status --porcelain=v1
    --untracked-files=all` still prints nothing. For authorized revalidation, compare
    before-and-after snapshots of existing edits instead of requiring a clean tree.
    Compare local Git configuration with the pre-build snapshot. Report changes without
    exposing secrets. Stop and preserve evidence when shared worktree configuration
    changed. Do not undo it automatically. Stop when build output appears unignored under
    `bin/` or `obj/`, and ask the developer to extend `.gitignore`.
12. Report the revision, branch, SDK version, discovered projects, declared frameworks,
    detected test frameworks, and each command result. A successful `dotnet test` exit
    code does not prove that tests ran. Confirm the output reports at least one executed
    test, and warn when it does not.

Record the project inventory, target, commands, exit codes, test count, and warnings as
`baseline`.

## Legacy Setup Markers

Earlier runs of this skill wrote two kinds of markers. This flow writes neither, and no
script enforces them. Respect them when you find them, and verify them by hand before you
edit the file that holds them.

- **Generated file header.** The first line is
  `<!-- repository-setup:generated sha256=<64 lowercase hex> -->` in a Markdown or XML
  file, or `// repository-setup:generated sha256=<hash>` in a C# file. The hash covers the
  exact body: every byte after the header line's newline, with CRLF changed to LF, as
  UTF-8 without a byte order mark. Earlier runs wrote the generated `Architecture.Tests`
  files this way.
- **Fenced block.** A block opens with
  `<!-- repository-setup:begin <id> sha256=<64 lowercase hex> -->` on its own line and
  closes with `<!-- repository-setup:end <id> -->`. The hash covers the exact body
  between those two lines. Known ids: `analyzer-policy`, `cpm-hardening`,
  `archunit-adapter`, `analysis-modes`, `analyzer-packages`, and `meziantou`.

To verify a hash, extract the body and convert CRLF pairs to LF. Strip the file's byte
order mark, then hash the exact UTF-8 bytes with the platform SHA-256 command. For a
generated file, skip the header and its newline. For a fenced block, extract the bytes
between the begin and end marker lines. Compare the result with the stored value. Do this
before you change a file that holds a block or header, even when your change lies outside
the block. A matching hash only shows that the body matches its stored hash. It says
nothing about the rest of the file, the effective policy, or later changes.

Stop and ask the developer when the hash does not match or you cannot extract the body
unambiguously. Duplicate blocks, missing end markers, and unreadable markers need a
decision. Also stop when you cannot determine whether the block is safe to leave alone.
Show the diff or the markers you found. Never edit a hash to hide a change. Never remove a
marker, change its identifier, or add a new marker or hash in new content.
