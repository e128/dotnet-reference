# Change Integrity Guard
*Updated: 2027-01-01T17:03:03Z*

`scripts/internal/integrity-guard.sh` blocks a change that removes test coverage or weakens a guardrail. It runs in the precommit scan, in `scripts/check.sh`, in the ship gate plan, and in CI.

## Checks

| Check                    | Failure shape                                                        | Owner reason                                  |
| ------------------------ | -------------------------------------------------------------------- | --------------------------------------------- |
| Test coverage loss       | A net decrease in test attribute lines                               | The change removes tests without a replacement |
| Protected file deletion  | A protected path with git status `D`                                 | The repository loses a policy file            |
| Analyzer severity        | A `.globalconfig` or `.editorconfig` line removed or lowered         | The analyzer policy becomes weaker            |
| Workflow gate removal    | A critical command line removed with no identical added line         | A pipeline step silently disappears           |
| Unsafe workflow trigger  | Added `pull_request_target` or `permissions: write-all`              | A workflow gains a dangerous capability       |
| Deny rule removal        | A `.claude/settings.json` or `opencode.json` deny entry is missing   | A guardrail loses a hard block                |
| Baseline growth          | A raised or new count in a comment or suppression baseline           | A ratchet loosens without approval            |
| Hook without fixture     | A changed hook file and no `scripts/hook-test.sh` change             | A guard changes with no test                  |
| Gate list removal        | A name gone from a gate list in `scripts/check.sh`                   | A local gate disappears silently              |

## Modes

`--staged` reads the index against `HEAD`. The precommit scan uses this mode.

`--base REF` reads the working tree against `REF`. It includes untracked files. The local check and CI use this mode.

`--json` prints one object with `status`, `findings`, `protected_changed`, and `details`.

The exit code is 0 for a clean change, 1 for a finding, and 2 for a usage error.

## Test Attribute Rule

A test attribute line matches `[Fact]`, `[Theory]`, `[Test]`, `[TestCase]`, `[TestCaseSource]`, `[InlineData]`, `[MemberData]`, or `[ClassData]`. The guard counts added and removed lines in the test paths.

A net decrease fails. A moved test file keeps the count, so it passes. A deleted test helper with no test attribute passes, and the build catches a real break. The rule accepts a replacement test. A pure deletion fails.

A test path sits under `tests/` or `test/`, or the file name ends in `Tests.cs`.

## Protected Paths

The list holds `.agents/skills`, `.claude/agents`, `.claude/rules`, `.claude/settings.json`, `.claude/skills`, `.codex/config.toml`,
`.codex/hooks.json`, `.codex/rules/ask.rules`, `.editorconfig`, `.globalconfig`,
`.gitleaks.toml`, `.mcp.json`, `BannedSymbols.txt`, `Directory.Build.props`,
`Directory.Build.targets`, `E128.Reference.slnx`, `coverage.config.xml`,
`global.json`, `nuget.config`, and `opencode.json`. It also holds the ratchet
files (`comment-baseline.txt`, `suppression-baseline.txt`, and the three
allowlists under `scripts/internal/`) and the gate owners (`scripts/check.sh`,
`scripts/hook-test.sh`, and `scripts/internal/integrity-guard.sh`). Every file
under `.github/workflows/`, `.opencode/hooks/`, and `.codex/hooks/` is protected
too. A protected edit shows in `protected_changed`, so the review guide names it.

## Ratchet Rule

A count baseline holds one `COUNT<TAB>PATH` line per file. A count may fall.
A raised count or a new entry fails unless the base commit already holds a
`# ratchet-approved: TOTAL REASON` line whose TOTAL covers the new sum. The
marker follows the `allowlist_ratchet` contract in `scripts/lib.sh`, which the
allowlist gates use. A marker added in the proposed change approves nothing, so
the change cannot approve its own growth. Only the maintainer adds a marker,
and the marker lands before the growth.

The Codex `block-denied` hook reads the Bash deny list from `opencode.json`.
A removed Codex hook therefore fails the permission parity gate, and the shared
deny rule stays in one file.

The guard blocks deletion and the named weakening shapes. A normal edit stays allowed, because the owning gate decides whether the new content is valid. The analyzer metadata check, the severity reason check, the YAML lint, and the build each own their part.

## Workflow Rule

The critical command list holds `dotnet test`, `scripts/check.sh`, `scripts/ci.sh`, `gitleaks`, `coverage-areas.sh`, `analyzer-release-check.sh`, `rule-count.sh`, `prose-gate.sh`, `lint-shell.sh`, `hook-test.sh`, `permission-parity.sh`, `harness-parity.sh`, `opencode-agents.sh`, `codex-agents.sh`, and `integrity-guard.sh`.

A removed line fails when the same text is not added in the same workflow file. A step move keeps the text, so it passes. A move to another workflow file fails and needs review. A changed line keeps the gate when it keeps the old line and adds only long flags. Any other suffix fails. The list includes the guard name, so a change cannot delete the gate from CI silently.

A narrower glob that keeps the removed rule's literal prefix counts as present. A policy can therefore split `git push --force*` into `git push --force` and `git push --force *`, which lets a `--force-with-lease` squash push pass the deny. A rule that vanishes with no prefix left still fails.

## Integration

```mermaid
flowchart LR
    P[precommit.sh] --> S[integrity-guard.sh --staged]
    C[check.sh] --> B[integrity-guard.sh --base merge-base]
    G[gate-plan.sh] --> D[check.sh --ship]
    W[CI ci job] --> R[integrity-guard.sh --base BASE_SHA]
```

The gate plan floor holds `integrity`, so every ship runs it, including a docs-only change. `scripts/check.sh` runs it in every mode. CI runs it on a push to main.

`scripts/integrity-guard-test.sh` covers each check in a throwaway git repository. `scripts/check.sh` and the CI lint job run the suite.

## Invariants

- The guard is the only owner of the deleted-test and protected-path decision.
- The guard never edits a file. It reports a finding and exits nonzero.
- A test removal needs a replacement test in the same change set. The guard has no bypass flag.
- A protected path edit stays allowed. Its owning gate decides whether the new content is valid.
- The protected path list is explicit. A new protected file needs an entry in the script.
- The critical command list holds the guard name, so the gate protects itself.

## Limits

- The guard reads the diff, not the build. A renamed test that no longer runs still passes when the attribute count holds. The test run and the TDD tracker own that failure.
- The guard does not judge whether a new test is useful. It prevents a silent loss only.
- A raw `git commit` can skip the precommit path. `block-raw-git` blocks that command, and CI still runs the guard on the push.
- A normal protected-path edit still needs review. The guard blocks deletion and the named weakening shapes only.

## Related

- [Shipping](shipping.md): the ship pipeline and the gate plan.
- [Secret Scanning](secret-scanning.md): the precommit secret check.
- [TDD Regression Tracking](tdd-regression-tracking.md): test provenance and regression attribution.
- [Auto Approvals](../../rules/auto-approvals.md): the approval tiers that a deny rule protects.
- [Quality Gates](../../rules/quality-gates.md): the verification gate contract.
