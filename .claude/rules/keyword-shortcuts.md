# Keyword Shortcuts

These phrases invoke the matching script or skill. Run `scripts/help.sh` for the script list and `scripts/README.md` for the flags. A guard hook blocks a raw command.

| User says                                                           | Invokes                                      |
| ------------------------------------------------------------------- | -------------------------------------------- |
| `run tests` / `test this` / `run targeted tests` / `build and test` | `scripts/test.sh <ClassName>`                |
| `run all tests` / `full test suite` / `test --all`                  | `scripts/test.sh --all`                      |
| `test affected` / `affected tests` / `run affected tests`            | `scripts/test-affected.sh`                   |
| `tdd analyze` / `attribute test failures` / `regression check`      | `scripts/tdd-track.sh analyze`               |
| `regression report` / `past regressions`                            | `scripts/tdd-track.sh report --markdown`     |
| `build` / `compile` / `run build` / `build project`                 | `scripts/build.sh [--project <name>] [--configuration <cfg>]` |
| `am I good` / `check this` / `verify changes`                       | `scripts/check.sh`                           |
| `what changed` / `show status`                                      | `scripts/status.sh`                          |
| `show diff` / `diff summary`                                        | `scripts/diff.sh`                            |
| `recent commits` / `show log` / `commit log`                        | `scripts/log.sh`                             |
| `pr body` / `build pr body` / `pr description`                      | `scripts/pr-body.sh`                         |
| `next task` / `task progress`                                       | `scripts/task.sh next`                       |
| `format check` / `check format`                                     | `scripts/format.sh --check`                  |
| `fix format` / `apply format`                                       | `scripts/format.sh --changed`                |
| `get timestamp` / `iso timestamp`                                   | `scripts/ts.sh`                              |
| `run ci` / `full ci`                                                | `scripts/ci.sh`                              |
| `preflight` / `ready to commit`                                     | `/yeet --dry-run`                            |
| `coverage areas` / `coverage heuristic`                             | `scripts/coverage-areas.sh`                  |
| `podman build` / `podman test` / `podman run`                       | `scripts/podman.sh`                          |
| `check actions` / `outdated actions`                                | `scripts/gh-actions-update.sh`               |
| `lint yaml` / `check yaml`                                          | `scripts/lint-yaml.sh`                       |
| `lint shell` / `check shell` / `shellcheck`                         | `scripts/lint-shell.sh`                      |
| `comment scan` / `check comments` / `ban comments`                  | `scripts/comment-scan.sh`                    |
| `delete comments` / `remove comments` / `comment cleanup`           | `/delete-comment`                            |
| `lode summary` / `lode section`                                     | `scripts/lode-summary.sh`                    |
| `apply updates` / `update packages` / `bump deps`                   | `scripts/update.sh [--apply]`                |
| `poll until` / `wait for build` / `loop until` / `wait for pid`      | `scripts/loop.sh`                            |
| `candidate search` / `record candidate`                             | `scripts/candidate-register.sh`              |
| `analyzer context` / `analyzer status`                              | `scripts/analyzer-context.sh`                |
| `verify and ship` / `ship this branch`                              | `/yeet`                                      |
| `full yeet` / `ship with perf gate`                                 | `/yeet --perf`                               |
| `perf gate` / `check performance`                                   | `scripts/perf-gate.sh`                       |
| `lode guard` / `check lode size`                                    | `scripts/lode-guard.sh <file>`               |
| `lode check` / `check lode files` / `lint lode`                     | `scripts/lode-check.sh --changed`            |
| `analyzer stats` / `rule count`                                     | `scripts/analyzer-stats.sh`                  |
| `port rule` / `scaffold analyzer` / `scaffold fixer`                | `scripts/internal/port-rule.sh`              |
| `codebase stats` / `file counts` / `largest files`                  | `scripts/codebase-stats.sh`                  |
| `session mine` / `transcript analysis` / `session patterns`         | `scripts/session-mine.sh all`                |
| `session health` / `error trends` / `what keeps failing`            | `scripts/session-health.sh`                  |
| `catalog stats` / `skill count` / `agent count`                     | `scripts/catalog-stats.sh`                   |
| `check releases` / `analyzer releases` / `release check`            | `scripts/internal/analyzer-release-check.sh` |
| `dep check` / `vulnerable packages` / `outdated packages`           | `scripts/dep-check.sh --json`                |
| `align package versions` / `package version drift`                  | `scripts/package-align.sh check`             |
| `file outline` / `outline this file` / `show structure`             | `scripts/file-outline.sh <path>`             |
| `type deps` / `who calls this type`                                 | `scripts/deps.sh <Type>`                     |
| `bump lode timestamps` / `stale lode`                               | `scripts/lode-ts.sh --changed`               |
| `capture to lode` / `save this to lode`                             | `/lode-capture`                              |
| `mr sparkle` / `code review` / `review this pr` / `review branch`   | `/mr-sparkle`                                |
| `apply review findings` / `fix all findings`                        | `/review-apply`                              |
| `sparklify` / `review and fix` / `review then fix everything`       | `/sparklify`                                 |
| `ai sdlc readier` / `prepare repo for agents` / `harden repo`       | `/ai-sdlc-readier` (configure and apply)     |
| `hardening audit` / `agent mistake audit` (audit only)              | `hardening-auditor` agent                    |
| `consolidate tests` / `organize tests` / `test cleanup`             | `/test-consolidation`                        |
