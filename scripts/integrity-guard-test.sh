#!/usr/bin/env bash
# Behavior tests for integrity-guard.sh in throwaway git repositories.
# Usage: integrity-guard-test.sh [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: integrity-guard-test.sh"
    echo "  Run integrity-guard.sh against temporary git repositories."
    echo "  Nothing touches this repository, its history, or the network."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRATCH="$SCRIPTS_DIR/../.opencode/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/integrity-guard-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT

unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE GIT_PREFIX
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_TERMINAL_PROMPT=0

GUARD="$SCRIPTS_DIR/internal/integrity-guard.sh"
WORK=""
OUT=""
RC=0
TESTS=0
PASSED=0
FAILED=0
ASSERTS=0
CASE_FAILS=0

g() { git -C "$WORK" "$@"; }

run_guard() {
    OUT=""
    RC=0
    OUT="$(cd "$WORK" && "$GUARD" "$@" 2>&1)" || RC=$?
}

expect() {
    local desc="$1"
    shift
    ASSERTS=$((ASSERTS + 1))
    if ! "$@"; then
        CASE_FAILS=$((CASE_FAILS + 1))
        err "  FAIL: $desc"
    fi
}

expect_rc() {
    local want="$1" desc="$2"
    ASSERTS=$((ASSERTS + 1))
    if [[ "$RC" -ne "$want" ]]; then
        CASE_FAILS=$((CASE_FAILS + 1))
        err "  FAIL: $desc (want rc $want, got $RC)"
        printf '%s\n' "$OUT" | sed 's/^/    /' >&2
    fi
}

expect_text() {
    local text="$1" desc="$2"
    ASSERTS=$((ASSERTS + 1))
    if [[ "$OUT" != *"$text"* ]]; then
        CASE_FAILS=$((CASE_FAILS + 1))
        err "  FAIL: $desc (missing '$text')"
        printf '%s\n' "$OUT" | sed 's/^/    /' >&2
    fi
}

write_file() {
    local path="$1"
    mkdir -p "$WORK/$(dirname "$path")"
    cat > "$WORK/$path"
}

make_fixture() {
    local dir
    dir="$(mktemp -d "$SANDBOX/case.XXXXXX")"
    WORK="$dir/work"
    git init -q -b main "$WORK"
    g config user.name "Fixture User"
    g config user.email "fixture@example.com"
    g config commit.gpgsign false

    write_file "tests/SampleTests.cs" <<'EOF'
public sealed class SampleTests
{
    [Fact]
    public void One() { }
}
EOF
    write_file "tests/Helper.cs" <<'EOF'
public static class Helper;
EOF
    write_file ".globalconfig" <<'EOF'
dotnet_diagnostic.CA1000.severity = warning
dotnet_diagnostic.CA1001.severity = error
EOF
    write_file ".claude/settings.json" <<'EOF'
{"permissions":{"deny":["Bash(rm -rf *)","Bash(git reset --hard*)"]}}
EOF
    write_file "opencode.json" <<'EOF'
{"permissions":[],"policies":[{"action":"tool.use","resource":"shell:git reset --hard*","effect":"deny"}]}
EOF
    write_file ".codex/config.toml" <<'EOF'
default_permissions = "repo"
EOF
    write_file ".codex/hooks.json" <<'EOF'
{"hooks":{}}
EOF
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: dotnet test --solution App.slnx
      - run: bash scripts/lint-shell.sh
EOF
    write_file "src/App.cs" <<'EOF'
public sealed class App;
EOF

    g add -A
    g commit -q -m "base"
}

case_clean_tree() {
    make_fixture
    run_guard --staged
    expect_rc 0 "a clean index passes"
}

case_deleted_test_fails() {
    make_fixture
    g rm -q tests/SampleTests.cs
    g add -A
    run_guard --staged
    expect_rc 1 "a deleted test file fails"
    expect_text "test coverage removed" "the finding names the coverage loss"
    expect_text "tests/SampleTests.cs" "the finding names the deleted file"
}

case_deleted_helper_passes() {
    make_fixture
    g rm -q tests/Helper.cs
    g add -A
    run_guard --staged
    expect_rc 0 "a deleted test helper with no test attribute passes"
}

case_moved_test_passes() {
    make_fixture
    g mv tests/SampleTests.cs tests/MovedTests.cs
    g add -A
    run_guard --staged
    expect_rc 0 "a moved test file passes"
}

case_removed_fact_fails() {
    make_fixture
    write_file "tests/SampleTests.cs" <<'EOF'
public sealed class SampleTests
{
    public void One() { }
}
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "a removed Fact attribute fails"
    expect_text "test coverage removed" "the finding names the coverage loss"
}

case_added_fact_passes() {
    make_fixture
    write_file "tests/SampleTests.cs" <<'EOF'
public sealed class SampleTests
{
    [Fact]
    public void One() { }

    [Fact]
    public void Two() { }
}
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "an added Fact attribute passes"
}

case_protected_delete_fails() {
    make_fixture
    g rm -q .globalconfig
    g add -A
    run_guard --staged
    expect_rc 1 "a deleted protected file fails"
    expect_text "protected file deleted" "the finding names the protected deletion"
}

case_codex_hooks_delete_fails() {
    make_fixture
    g rm -q .codex/hooks.json
    g add -A
    run_guard --staged
    expect_rc 1 "a deleted Codex hooks file fails"
    expect_text ".codex/hooks.json" "the finding names the Codex hooks file"
}

case_severity_weakened_fails() {
    make_fixture
    write_file ".globalconfig" <<'EOF'
dotnet_diagnostic.CA1000.severity = warning
dotnet_diagnostic.CA1001.severity = warning
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "an error to warning change fails"
    expect_text "analyzer severity weakened" "the finding names the weakening"
}

case_severity_removed_fails() {
    make_fixture
    write_file ".globalconfig" <<'EOF'
dotnet_diagnostic.CA1000.severity = warning
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "a removed error severity fails"
    expect_text "analyzer severity removed" "the finding names the removal"
}

case_severity_strengthened_passes() {
    make_fixture
    write_file ".globalconfig" <<'EOF'
dotnet_diagnostic.CA1000.severity = error
dotnet_diagnostic.CA1001.severity = error
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "a warning to error change passes"
}

case_workflow_gate_removed_fails() {
    make_fixture
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: bash scripts/lint-shell.sh
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "a removed test command fails"
    expect_text "workflow gate removed" "the finding names the removed gate"
}

case_workflow_addition_passes() {
    make_fixture
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: dotnet test --solution App.slnx
      - run: bash scripts/lint-shell.sh
      - run: bash scripts/check.sh
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "an added gate command passes"
}

case_workflow_gate_flags_added_passes() {
    make_fixture
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: bash scripts/coverage-areas.sh --min-line 80
EOF
    g add -A
    g commit -q -m "base gate"
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: bash scripts/coverage-areas.sh --min-line 80 --min-branch 85
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "added gate flags pass"
}

case_workflow_gate_trailing_command_fails() {
    make_fixture
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: bash scripts/coverage-areas.sh --min-line 80
EOF
    g add -A
    g commit -q -m "base gate"
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: bash scripts/coverage-areas.sh --min-line 80 || true
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "a trailing command on a gate fails"
    expect_text "workflow gate removed" "the finding names the removed gate"
}

case_pull_request_target_fails() {
    make_fixture
    write_file ".github/workflows/ci.yml" <<'EOF'
name: CI
on: pull_request_target
jobs:
  ci:
    runs-on: ubuntu-26.04
    steps:
      - run: dotnet test --solution App.slnx
      - run: bash scripts/lint-shell.sh
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "a pull_request_target trigger fails"
    expect_text "pull_request_target" "the finding names the trigger"
}

case_deny_rule_removed_fails() {
    make_fixture
    write_file ".claude/settings.json" <<'EOF'
{"permissions":{"deny":["Bash(rm -rf *)"]}}
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "a removed deny rule fails"
    expect_text "permission deny rule removed" "the finding names the removed rule"
}

case_deny_rule_narrowed_passes() {
    make_fixture
    write_file ".claude/settings.json" <<'EOF'
{"permissions":{"deny":["Bash(rm -rf *)","Bash(git push --force*)","Bash(git reset --hard*)"]}}
EOF
    g add -A
    g commit -q -m "broad deny"
    write_file ".claude/settings.json" <<'EOF'
{"permissions":{"deny":["Bash(rm -rf *)","Bash(git push --force)","Bash(git push --force *)","Bash(git reset --hard*)"]}}
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "a narrowed deny rule passes"
}

case_deny_rule_added_passes() {
    make_fixture
    write_file ".claude/settings.json" <<'EOF'
{"permissions":{"deny":["Bash(rm -rf *)","Bash(git reset --hard*)","Bash(git clean -fd *)"]}}
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "an added deny rule passes"
}

case_docs_only_passes() {
    make_fixture
    write_file "lode/summary.md" <<'EOF'
A note.
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "a docs-only change passes"
}

case_base_mode_detects_commit() {
    make_fixture
    g rm -q tests/SampleTests.cs
    g commit -q -m "delete test"
    run_guard --base HEAD~1
    expect_rc 1 "base mode sees a committed test deletion"
}

case_json_reports_findings() {
    make_fixture
    g rm -q tests/SampleTests.cs
    g add -A
    run_guard --staged --json
    expect_rc 1 "json mode still fails"
    expect "json status is fail" test "$(printf '%s' "$OUT" | jq -r '.status')" = "fail"
    expect "json counts a finding" test "$(printf '%s' "$OUT" | jq -r '.findings >= 1')" = "true"
}

add_ratchet_files() {
    write_file "comment-baseline.txt" <<'EOF'
# Per-file comment counts.
2	src/App.cs
EOF
    write_file ".opencode/hooks/block-x" <<'EOF'
#!/usr/bin/env bash
exit 0
EOF
    write_file "scripts/hook-test.sh" <<'EOF'
#!/usr/bin/env bash
case_check block-x 0 "echo" "x"
EOF
    write_file "scripts/check.sh" <<'EOF'
#!/usr/bin/env bash
ALL_GATES="shell prose hook-test build test"
DEFAULT_GATES="shell prose hook-test build"
EOF
    g add -A
    g commit -q -m "ratchet files"
}

case_baseline_raised_fails() {
    make_fixture
    add_ratchet_files
    printf '# Per-file comment counts.\n3\tsrc/App.cs\n' > "$WORK/comment-baseline.txt"
    g add -A
    run_guard --staged
    expect_rc 1 "a raised baseline count fails"
    expect_text "ratchet baseline raised" "the finding names the baseline"
}

case_baseline_new_entry_fails() {
    make_fixture
    add_ratchet_files
    printf 'src/Other.cs 1\n' >> "$WORK/comment-baseline.txt"
    g add -A
    run_guard --staged
    expect_rc 1 "a new baseline entry fails"
}

case_baseline_lowered_passes() {
    make_fixture
    add_ratchet_files
    printf '# Per-file comment counts.\n1\tsrc/App.cs\n' > "$WORK/comment-baseline.txt"
    g add -A
    run_guard --staged
    expect_rc 0 "a lowered baseline count passes"
}

case_baseline_approved_passes() {
    make_fixture
    add_ratchet_files
    printf '# Per-file comment counts.\n# ratchet-approved: 3 maintainer approved the generated file\n3\tsrc/App.cs\n' > "$WORK/comment-baseline.txt"
    g add -A
    run_guard --staged
    expect_rc 1 "a marker added in the same change approves nothing"
    expect_text "ratchet baseline raised" "the self-approved raise still fails"
}

case_baseline_preapproved_passes() {
    make_fixture
    add_ratchet_files
    printf '# Per-file comment counts.\n# ratchet-approved: 3 maintainer approved the generated file\n2\tsrc/App.cs\n' > "$WORK/comment-baseline.txt"
    g add -A
    g commit -q -m "pre-approve baseline raise"
    printf '# Per-file comment counts.\n# ratchet-approved: 3 maintainer approved the generated file\n3\tsrc/App.cs\n' > "$WORK/comment-baseline.txt"
    g add -A
    run_guard --staged
    expect_rc 0 "a raise approved in the base commit passes"
}

case_hook_without_fixture_fails() {
    make_fixture
    add_ratchet_files
    printf '#!/usr/bin/env bash\nexit 2\n' > "$WORK/.opencode/hooks/block-x"
    g add -A
    run_guard --staged --json
    expect_rc 1 "a hook edit without a fixture change fails"
    expect_text "hook-test.sh fixture" "the finding names the fixture file"
    expect "the hook is a protected path" test "$(printf '%s' "$OUT" | jq -r '.protected_changed | index(".opencode/hooks/block-x") != null')" = "true"
}

case_hook_with_fixture_passes() {
    make_fixture
    add_ratchet_files
    printf '#!/usr/bin/env bash\nexit 2\n' > "$WORK/.opencode/hooks/block-x"
    printf 'case_check block-x 2 "echo" "x"\n' >> "$WORK/scripts/hook-test.sh"
    g add -A
    run_guard --staged
    expect_rc 0 "a hook edit with a fixture change passes"
}

case_gate_removed_fails() {
    make_fixture
    add_ratchet_files
    write_file "scripts/check.sh" <<'EOF'
#!/usr/bin/env bash
ALL_GATES="shell prose build test"
DEFAULT_GATES="shell prose hook-test build"
EOF
    g add -A
    run_guard --staged
    expect_rc 1 "a gate removed from check.sh fails"
    expect_text "ALL_GATES: hook-test" "the finding names the list and the gate"
}

case_gate_added_passes() {
    make_fixture
    add_ratchet_files
    write_file "scripts/check.sh" <<'EOF'
#!/usr/bin/env bash
ALL_GATES="shell prose hook-test lode build test"
DEFAULT_GATES="shell prose hook-test lode build"
EOF
    g add -A
    run_guard --staged
    expect_rc 0 "a gate added to check.sh passes"
}

run_case() {
    local name="$1" fn="$2"
    TESTS=$((TESTS + 1))
    CASE_FAILS=0
    if "$fn"; then
        if [[ $CASE_FAILS -eq 0 ]]; then
            PASSED=$((PASSED + 1))
            ok "$name"
        else
            FAILED=$((FAILED + 1))
            err "$name ($CASE_FAILS assertions failed)"
        fi
    else
        FAILED=$((FAILED + 1))
        err "$name (case errored)"
    fi
}

run_case "clean index passes" case_clean_tree
run_case "deleted test file fails" case_deleted_test_fails
run_case "deleted test helper passes" case_deleted_helper_passes
run_case "moved test file passes" case_moved_test_passes
run_case "removed Fact fails" case_removed_fact_fails
run_case "added Fact passes" case_added_fact_passes
run_case "protected deletion fails" case_protected_delete_fails
run_case "Codex hooks deletion fails" case_codex_hooks_delete_fails
run_case "severity weakening fails" case_severity_weakened_fails
run_case "severity removal fails" case_severity_removed_fails
run_case "severity strengthening passes" case_severity_strengthened_passes
run_case "workflow gate removal fails" case_workflow_gate_removed_fails
run_case "workflow addition passes" case_workflow_addition_passes
run_case "workflow gate flags added passes" case_workflow_gate_flags_added_passes
run_case "workflow gate trailing command fails" case_workflow_gate_trailing_command_fails
run_case "pull_request_target fails" case_pull_request_target_fails
run_case "deny rule removal fails" case_deny_rule_removed_fails
run_case "deny rule addition passes" case_deny_rule_added_passes
run_case "deny rule narrowing passes" case_deny_rule_narrowed_passes
run_case "docs-only change passes" case_docs_only_passes
run_case "base mode sees a commit" case_base_mode_detects_commit
run_case "json output agrees" case_json_reports_findings
run_case "raised baseline count fails" case_baseline_raised_fails
run_case "new baseline entry fails" case_baseline_new_entry_fails
run_case "lowered baseline count passes" case_baseline_lowered_passes
run_case "self-approved baseline raise fails" case_baseline_approved_passes
run_case "pre-approved baseline raise passes" case_baseline_preapproved_passes
run_case "hook edit without fixture fails" case_hook_without_fixture_fails
run_case "hook edit with fixture passes" case_hook_with_fixture_passes
run_case "check.sh gate removal fails" case_gate_removed_fails
run_case "check.sh gate addition passes" case_gate_added_passes

echo
if [[ $FAILED -eq 0 ]]; then
    ok "$PASSED/$TESTS cases passed ($ASSERTS assertions)"
    exit 0
fi
err "$FAILED/$TESTS cases failed ($ASSERTS assertions)"
exit 1
