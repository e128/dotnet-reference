#!/usr/bin/env bash
# Behavior tests for gate-plan.sh path classification.
# Usage: gate-plan-test.sh [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: gate-plan-test.sh"
    echo "  Run gate-plan.sh against temporary git repos with a local bare remote."
    echo "  Nothing touches this repository, its history, or the network."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRATCH="$SCRIPTS_DIR/../.claude/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/gate-plan-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT

unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE GIT_PREFIX
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_TERMINAL_PROMPT=0

ORIGIN="" WORK="" PLAN=""
TESTS=0 PASSED=0 FAILED=0 ASSERTS=0 CASE_FAILS=0

g() { git -C "$WORK" "$@"; }
plan() { PLAN="$(cd "$WORK" && "$SCRIPTS_DIR/internal/gate-plan.sh" "$@" 2>&1)"; }
field() { printf '%s\n' "$PLAN" | sed -n "s/^$1=//p"; }
has_gate() { printf '%s\n' "$PLAN" | sed -n 's/^gates=//p' | tr ' ' '\n' | grep -qx "$1"; }
lacks_gate() { ! has_gate "$1"; }

expect() {
    local desc="$1"
    shift
    ASSERTS=$((ASSERTS + 1))
    if ! "$@"; then
        CASE_FAILS=$((CASE_FAILS + 1))
        err "  FAIL: $desc"
    fi
}

make_fixture() {
    local dir
    dir="$(mktemp -d "$SANDBOX/case.XXXXXX")"
    ORIGIN="$dir/origin.git"
    WORK="$dir/work"
    PLAN=""
    git init -q --bare -b main "$ORIGIN"
    git init -q -b main "$WORK"
    g config user.name "Fixture User"
    g config user.email "fixture@example.com"
    g config commit.gpgsign false
    g remote add origin "$ORIGIN"
    mkdir -p "$WORK/scripts/internal"
    cp "$SCRIPTS_DIR/lib.sh" "$WORK/scripts/"
    cp "$SCRIPTS_DIR/internal/gate-plan.sh" "$WORK/scripts/internal/"
    printf 'base\n' > "$WORK/README.txt"
    g add -A
    g commit -q -m "base"
    g push -q origin main
    g symbolic-ref refs/remotes/origin/HEAD refs/remotes/origin/main
    g checkout -q -b feature/x
}

commit_file() {
    local path="$1" text="$2"
    mkdir -p "$WORK/$(dirname "$path")"
    printf '%s\n' "$text" > "$WORK/$path"
    g add "$path"
    g commit -q -m "change $path"
}

case_docs_only() {
    make_fixture
    commit_file lode/summary.md "docs"
    plan
    expect "docs only" test "$(field docs_only)" = "true"
    expect "no version bump" test "$(field version_bump)" = "false"
    expect "format is present" has_gate format
    expect "integrity is present" has_gate integrity
    expect "build is absent" lacks_gate build
    expect "test is absent" lacks_gate test
    expect "release build is absent" lacks_gate build-release
}

case_analyzer_source() {
    make_fixture
    commit_file src/E128.Analyzers/Rule.cs "class Rule;"
    plan
    expect "not docs only" test "$(field docs_only)" = "false"
    expect "bumps the version" test "$(field version_bump)" = "true"
    for gate in format commit-identity integrity build test build-release comment-scan severity-reason \
        severity-reason-test analyzer-release analyzer-metadata-test release-metadata rule-count readme-diff; do
        expect "gate $gate is present" has_gate "$gate"
    done
}

case_analyzer_readme_only() {
    make_fixture
    commit_file src/E128.Analyzers/README.md "readme"
    plan
    expect "no version bump for the README" test "$(field version_bump)" = "false"
    expect "refreshes the table snapshot" has_gate readme-diff
}

case_script_change() {
    make_fixture
    commit_file scripts/probe.sh "echo hi"
    plan
    expect "not docs only" test "$(field docs_only)" = "false"
    expect "shell lint runs" has_gate shell
    expect "build stays off" lacks_gate build
    expect "test stays off" lacks_gate test
    expect "analyzer gates stay off" lacks_gate analyzer-release
    expect "no version bump" test "$(field version_bump)" = "false"
}

case_agent_definition() {
    make_fixture
    commit_file .claude/agents/probe.md "agent"
    plan
    expect "agent prose is docs only" test "$(field docs_only)" = "true"
    expect "mirror check runs" has_gate opencode-mirror
    expect "Codex mirror check runs" has_gate codex-mirror
    expect "build is absent" lacks_gate build
}

case_instruction_rule() {
    make_fixture
    commit_file .claude/rules/probe.md "rule"
    plan
    expect "prose gate runs" has_gate prose
    expect "docs only" test "$(field docs_only)" = "true"
}

case_tool_change() {
    make_fixture
    commit_file tools/pr-body/Program.cs "app"
    plan
    expect "tool self-test runs" has_gate pr-body-test
    expect "affected-test self-test runs" has_gate test-affected-test
    expect "the full tool suite stays out of ship" lacks_gate tool-self-tests
}

case_deep_checks_stay_out_of_ship() {
    make_fixture
    commit_file scripts/internal/fixer-decline-allowlist.txt "Foo  # reason"
    commit_file Directory.Packages.props "<Project />"
    commit_file tests/Demo/DemoTests.cs "class DemoTests { }"
    plan
    expect "an allowlist edit runs the fixer gates" has_gate fixer-decline
    for gate in ratchet-gates-test roslyn-band ci-category lode frontmatter suppression clone-scan; do
        expect "the $gate check stays out of the ship" lacks_gate "$gate"
    done
}

case_untracked_file() {
    make_fixture
    mkdir -p "$WORK/src/E128.Reference.Core"
    printf 'class New;\n' > "$WORK/src/E128.Reference.Core/New.cs"
    plan
    expect "untracked source counts" test "$(field docs_only)" = "false"
    expect "comment scan runs" has_gate comment-scan
    expect "build runs" has_gate build
}

case_clean_tree() {
    make_fixture
    plan
    expect "no change reports zero" test "$(field changed)" = "0"
    expect "an empty set runs the floor" test "$(field docs_only)" = "false"
    expect "build runs" has_gate build
}

case_base_override() {
    make_fixture
    commit_file lode/a.md "a"
    commit_file src/E128.Reference.Core/B.cs "class B;"
    plan --base HEAD~1
    expect "only the last commit counts" test "$(field docs_only)" = "false"
    expect "no analyzer bump" test "$(field version_bump)" = "false"
    expect "no analyzer gate" lacks_gate analyzer-release
    expect "the script path still builds" has_gate build
}

case_json_and_list() {
    make_fixture
    commit_file src/E128.Analyzers/Rule.cs "class Rule;"
    plan --json
    expect "json reports the bump" \
        test "$(printf '%s' "$PLAN" | jq -r '.version_bump')" = "true"
    expect "json lists analyzer release" \
        test "$(printf '%s' "$PLAN" | jq -r '.gates | index("analyzer-release") != null')" = "true"
    plan --list
    expect "list prints one gate per line" test "$(printf '%s\n' "$PLAN" | grep -cx build)" = "1"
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

run_case "docs-only change runs no build" case_docs_only
run_case "analyzer source triggers every analyzer gate" case_analyzer_source
run_case "analyzer README skips the version bump" case_analyzer_readme_only
run_case "script change runs shell lint" case_script_change
run_case "agent definition checks the mirror" case_agent_definition
run_case "instruction rule runs the prose gate" case_instruction_rule
run_case "tool change runs only its own self-tests" case_tool_change
run_case "deep checks stay out of the ship" case_deep_checks_stay_out_of_ship
run_case "untracked file joins the change set" case_untracked_file
run_case "clean tree runs the floor" case_clean_tree
run_case "explicit base narrows the change set" case_base_override
run_case "json and list output agree" case_json_and_list

echo
if [[ $FAILED -eq 0 ]]; then
    ok "$PASSED/$TESTS cases passed ($ASSERTS assertions)"
    exit 0
fi
err "$FAILED/$TESTS cases failed ($ASSERTS assertions)"
exit 1
