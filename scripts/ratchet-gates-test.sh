#!/usr/bin/env bash
# Test the allowlist ratchet gates against fixture git repositories.
# Usage: ratchet-gates-test.sh [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: ratchet-gates-test.sh"
    echo "  Run fixer-strict-warnings.sh, fixer-decline-coverage.sh, and ci-category-guard.sh"
    echo "  in fixture repositories."
    echo "  Nothing touches this repository or its history."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRATCH="$SCRIPTS_DIR/../.opencode/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/ratchet-gates-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT

unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE GIT_PREFIX
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_TERMINAL_PROMPT=0

FAILED=0 PASSED=0 WORK="" RC=0 OUT=""

g() { git -C "$WORK" "$@"; }

new_repo() {
    WORK="$SANDBOX/$1"
    mkdir -p "$WORK/scripts/internal" "$WORK/tests/E128.Analyzers.Tests" "$WORK/src/E128.Analyzers.CodeFixers"
    g init -q -b main
    g config user.name "Fixture User"
    g config user.email ""
}

commit_all() {
    g add --all
    g commit -q -m "$1"
}

run_gate() {
    local gate="$1"
    shift
    RC=0
    OUT="$(cd "$WORK" && "$SCRIPTS_DIR/internal/$gate" "$@" 2>&1)" || RC=$?
}

expect_rc() {
    local desc="$1" want="$2"
    if [[ "$RC" -eq "$want" ]]; then
        PASSED=$((PASSED + 1))
        ok "$desc"
    else
        FAILED=$((FAILED + 1))
        err "$desc: expected exit $want, got $RC"
        printf '%s\n' "$OUT" | awk '{print "    | " $0}' >&2
    fi
}

STRICT_ALLOW=scripts/internal/fixer-strict-warnings-allowlist.txt
DECLINE_ALLOW=scripts/internal/fixer-decline-allowlist.txt

case_strict() {
    new_repo strict
    local t="$WORK/tests/E128.Analyzers.Tests"
    printf '# header\ntests/E128.Analyzers.Tests/OldCodeFixTests.cs\n' > "$WORK/$STRICT_ALLOW"
    printf 'await CodeFixTestRunner.RunAsync(a, b);\n' > "$t/OldCodeFixTests.cs"
    printf 'await CodeFixTestRunner.RunAsync(a, b, CodeFixTestRunner.StrictWarnings);\n' > "$t/NewCodeFixTests.cs"
    commit_all base
    run_gate fixer-strict-warnings.sh
    expect_rc "strict: the base tree passes" 0

    printf 'await CodeFixTestRunner.RunAsync(a, b);\n' > "$t/FooBranchCoverageTests.cs"
    run_gate fixer-strict-warnings.sh
    expect_rc "strict: a branch coverage file that runs a fixer without StrictWarnings fails" 1

    printf 'tests/E128.Analyzers.Tests/FooBranchCoverageTests.cs\n' >> "$WORK/$STRICT_ALLOW"
    run_gate fixer-strict-warnings.sh
    expect_rc "strict: a new allowlist line fails the ratchet" 1

    printf '# ratchet-approved: 2 maintainer accepted the fixture\n' >> "$WORK/$STRICT_ALLOW"
    run_gate fixer-strict-warnings.sh
    expect_rc "strict: a marker added in the same change approves nothing" 1

    g checkout -q -- "$STRICT_ALLOW"
    rm "$t/FooBranchCoverageTests.cs"
    printf '# header\n# ratchet-approved: 2 maintainer accepted the fixture\ntests/E128.Analyzers.Tests/OldCodeFixTests.cs\n' > "$WORK/$STRICT_ALLOW"
    commit_all "pre-approved count"
    printf 'tests/E128.Analyzers.Tests/FooBranchCoverageTests.cs\n' >> "$WORK/$STRICT_ALLOW"
    printf 'await CodeFixTestRunner.RunAsync(a, b);\n' > "$t/FooBranchCoverageTests.cs"
    run_gate fixer-strict-warnings.sh
    expect_rc "strict: a marker in the merge base approves the growth" 0

    printf 'tests/E128.Analyzers.Tests/BarBranchCoverageTests.cs\n' >> "$WORK/$STRICT_ALLOW"
    printf 'await CodeFixTestRunner.RunAsync(a, b);\n' > "$t/BarBranchCoverageTests.cs"
    run_gate fixer-strict-warnings.sh
    expect_rc "strict: a marker below the new count approves nothing" 1

    printf '# header\n' > "$WORK/$STRICT_ALLOW"
    rm "$t/FooBranchCoverageTests.cs" "$t/BarBranchCoverageTests.cs"
    printf 'await CodeFixTestRunner.RunAsync(a, b, CodeFixTestRunner.StrictWarnings);\n' > "$t/OldCodeFixTests.cs"
    run_gate fixer-strict-warnings.sh
    expect_rc "strict: deleting a line passes" 0
}

case_decline() {
    new_repo decline
    local s="$WORK/src/E128.Analyzers.CodeFixers" t="$WORK/tests/E128.Analyzers.Tests"
    printf '[ExportCodeFixProvider]\n' > "$s/AlphaCodeFixProvider.cs"
    printf '[ExportCodeFixProvider]\n' > "$s/BetaCodeFixProvider.cs"
    printf 'await CodeFixTestRunner.NoFixAsync<AlphaAnalyzer, AlphaCodeFixProvider>(a);\n' > "$t/AlphaCodeFixTests.cs"
    printf '# header\nBeta  # defensive guard\n' > "$WORK/$DECLINE_ALLOW"
    commit_all base
    run_gate fixer-decline-coverage.sh
    expect_rc "decline: the base tree passes" 0

    printf '[ExportCodeFixProvider]\n' > "$s/GammaCodeFixProvider.cs"
    run_gate fixer-decline-coverage.sh
    expect_rc "decline: a provider with no decline test fails" 1

    printf 'Gamma  # no decline branch\n' >> "$WORK/$DECLINE_ALLOW"
    run_gate fixer-decline-coverage.sh
    expect_rc "decline: a new allowlist line fails the ratchet" 1

    printf '# ratchet-approved: 2 maintainer accepted the fixture\n' >> "$WORK/$DECLINE_ALLOW"
    run_gate fixer-decline-coverage.sh
    expect_rc "decline: a marker added in the same change approves nothing" 1

    printf '# ratchet-approved: 1 an old count\n' > "$WORK/$DECLINE_ALLOW"
    printf 'Beta  # defensive guard\nGamma  # no decline branch\n' >> "$WORK/$DECLINE_ALLOW"
    run_gate fixer-decline-coverage.sh
    expect_rc "decline: a marker below the new count approves nothing" 1
}

case_ci_category() {
    new_repo category
    local t="$WORK/tests/E128.Analyzers.Tests" allow="$WORK/scripts/internal/non-ci-test-allowlist.txt"
    local floor="$WORK/scripts/internal/ci-test-floor.txt" trx="$WORK/trx"
    printf '[Trait("Category", "CI")]\n[Trait("Category", "Manual")]\n' > "$t/ATests.cs"
    printf '[Trait("Category", "CI")]\n' > "$t/BTests.cs"
    printf '# header\ntests/E128.Analyzers.Tests/ATests.cs  # needs a package\n' > "$allow"
    printf '# header\nE128.Analyzers.Tests 3\n' > "$floor"
    commit_all base
    run_gate ci-category-guard.sh
    expect_rc "category: the base tree passes" 0

    printf '[Trait("Category",  "Manual")]\n' > "$t/BTests.cs"
    run_gate ci-category-guard.sh
    expect_rc "category: retagging a test out of CI fails" 1

    printf 'tests/E128.Analyzers.Tests/BTests.cs  # moved\n' >> "$allow"
    run_gate ci-category-guard.sh
    expect_rc "category: allowlisting the retag fails the ratchet" 1

    printf '[Trait("Category", "CI")]\n' > "$t/BTests.cs"
    g checkout -q -- "$allow"
    mkdir -p "$trx"
    printf '<TestRun><ResultSummary><Counters total="3" executed="3" passed="3" /></ResultSummary></TestRun>\n' \
        > "$trx/E128.Analyzers.Tests_net11.0_arm64.trx"
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "category: a run at the floor passes" 0

    printf '<TestRun><ResultSummary><Counters total="2" executed="2" passed="2" /></ResultSummary></TestRun>\n' \
        > "$trx/E128.Analyzers.Tests_net11.0_arm64.trx"
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "category: a run below the floor fails" 1

    rm "$trx"/*.trx
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "category: an assembly with no TRX fails" 1

    printf '<TestRun><ResultSummary><Counters total="2" executed="2" passed="2" /></ResultSummary></TestRun>\n' \
        > "$trx/E128.Analyzers.Tests_net11.0_arm64.trx"
    printf '# header\nE128.Analyzers.Tests 2\n' > "$floor"
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "category: lowering a floor without approval fails" 1

    printf '# header\n# ratchet-approved: 2 maintainer accepted the fixture\nE128.Analyzers.Tests 2\n' > "$floor"
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "category: a marker added in the same change approves nothing" 1

    g checkout -q -- "$floor"
    rm -rf "$trx"
    mkdir -p "$trx"
    printf '# header\n# ratchet-approved: 2 maintainer accepted the fixture\nE128.Analyzers.Tests 3\n' > "$floor"
    commit_all "pre-approve floor"
    printf '# header\n# ratchet-approved: 2 maintainer accepted the fixture\nE128.Analyzers.Tests 2\n' > "$floor"
    printf '<TestRun><ResultSummary><Counters total="2" executed="2" passed="2" /></ResultSummary></TestRun>\n' \
        > "$trx/E128.Analyzers.Tests_net11.0_arm64.trx"
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "category: a marker in the merge base approves the lowered floor" 0
}

write_trx() {
    printf '<TestRun><ResultSummary><Counters total="%s" executed="%s" passed="%s" /></ResultSummary></TestRun>\n' "$1" "$1" "$1"
}

case_ci_trx_merged() {
    new_repo trxmerged
    local floor="$WORK/scripts/internal/ci-test-floor.txt" trx="$WORK/trx"
    printf '# header\nE128.Analyzers.Tests 5\n' > "$floor"
    commit_all base
    mkdir -p "$trx/merged"

    write_trx 3 > "$trx/E128.Analyzers.Tests_net11.0_arm64.trx"
    write_trx 3 > "$trx/merged/E128.Analyzers.Tests_net11.0_arm64.trx"
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "trx: a merged duplicate does not lift a below-floor count over the floor" 1

    write_trx 5 > "$trx/E128.Analyzers.Tests_net11.0_arm64.trx"
    write_trx 5 > "$trx/merged/E128.Analyzers.Tests_net11.0_arm64.trx"
    run_gate ci-category-guard.sh --trx "$trx" --json
    expect_rc "trx: a per-assembly count at the floor passes beside a merged duplicate" 0
    if [[ "$OUT" == *'"executed":5,'* || "$OUT" == *'"executed":5}'* ]]; then
        PASSED=$((PASSED + 1))
        ok "trx: the merged duplicate is not added to the executed count"
    else
        FAILED=$((FAILED + 1))
        err "trx: expected executed 5 in the JSON rows, got: $OUT"
    fi

    rm "$trx/E128.Analyzers.Tests_net11.0_arm64.trx"
    run_gate ci-category-guard.sh --trx "$trx"
    expect_rc "trx: a merged report alone does not satisfy a missing assembly" 1
}

case_strict
case_decline
case_ci_category
case_ci_trx_merged

echo
echo "passed=$PASSED failed=$FAILED"
[[ "$FAILED" -eq 0 ]]
