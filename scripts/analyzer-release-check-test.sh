#!/usr/bin/env bash
# Behavior tests for analyzer-release-check.sh in throwaway git repos.
# Usage: analyzer-release-check-test.sh [--help]
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: analyzer-release-check-test.sh"
    echo "  Run analyzer-release-check.sh against temporary git repos."
    echo "  Covers the version gate: rejected, accepted, skipped, and the Union tree."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CHECK="$SCRIPTS_DIR/internal/analyzer-release-check.sh"
SCRATCH="$SCRIPTS_DIR/../.claude/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/analyzer-release-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT

unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE GIT_PREFIX
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_TERMINAL_PROMPT=0

TESTS=0 PASSED=0 FAILED=0
RC=0
OUT=""

write_csproj() {
    local repo="$1" version="$2"
    printf '<Project>\n  <PropertyGroup>\n    <Version>%s</Version>\n  </PropertyGroup>\n</Project>\n' \
        "$version" > "$repo/src/E128.Analyzers/E128.Analyzers.csproj"
}

seed_repo() {
    local repo="$1"
    mkdir -p "$repo/src/E128.Analyzers" "$repo/src/E128.Analyzers.Union" \
        "$repo/src/E128.Analyzers.CodeFixers" "$repo/docs"
    printf '### New Rules\n\nRule ID | Category | Severity | Notes\n' \
        > "$repo/src/E128.Analyzers/AnalyzerReleases.Unshipped.md"
    : > "$repo/src/E128.Analyzers/AnalyzerReleases.Shipped.md"
    write_csproj "$repo" "1.0.0"
    printf 'namespace E128.Analyzers;\n' > "$repo/src/E128.Analyzers/Example.cs"
    printf 'namespace E128.Analyzers.Union;\n' > "$repo/src/E128.Analyzers.Union/UnionExample.cs"
    printf 'namespace E128.Analyzers.CodeFixers;\n' > "$repo/src/E128.Analyzers.CodeFixers/Fixer.cs"
    printf '# docs\n' > "$repo/docs/readme.md"
    git -C "$repo" init -q
    git -C "$repo" config user.email "test@example.com"
    git -C "$repo" config user.name "Test"
    git -C "$repo" config commit.gpgsign false
    git -C "$repo" add -A
    git -C "$repo" commit -q -m "seed"
}

commit_all() {
    local repo="$1" message="$2"
    git -C "$repo" add -A
    git -C "$repo" commit -q -m "$message"
}

run_case() {
    local repo="$1" base="$2"
    if OUT="$(cd "$repo" && bash "$CHECK" --base "$base" --json)"; then
        RC=0
    else
        RC=$?
    fi
}

expect() {
    local desc="$1" want_rc="$2" needle="$3"
    TESTS=$((TESTS + 1))
    if [[ "$RC" -eq "$want_rc" ]] && grep -qF -- "$needle" <<< "$OUT"; then
        PASSED=$((PASSED + 1))
        ok "$desc"
        return
    fi
    FAILED=$((FAILED + 1))
    err "$desc (exit $RC, wanted $want_rc, output: $OUT)"
}

SOURCE_REJECT="$SANDBOX/source-reject"
seed_repo "$SOURCE_REJECT"
printf '\n' >> "$SOURCE_REJECT/src/E128.Analyzers/Example.cs"
commit_all "$SOURCE_REJECT" "source only"
run_case "$SOURCE_REJECT" "$(git -C "$SOURCE_REJECT" rev-parse HEAD~1)"
expect "rejects_a_source_change_with_no_version_bump" 1 '"version_bump":"missing"'

SOURCE_ACCEPT="$SANDBOX/source-accept"
seed_repo "$SOURCE_ACCEPT"
printf '\n' >> "$SOURCE_ACCEPT/src/E128.Analyzers/Example.cs"
write_csproj "$SOURCE_ACCEPT" "1.0.1"
commit_all "$SOURCE_ACCEPT" "source and bump"
run_case "$SOURCE_ACCEPT" "$(git -C "$SOURCE_ACCEPT" rev-parse HEAD~1)"
expect "accepts_a_source_change_with_a_version_bump" 0 '"version_bump":"ok"'

OUTSIDE="$SANDBOX/outside"
seed_repo "$OUTSIDE"
printf 'more docs\n' >> "$OUTSIDE/docs/readme.md"
commit_all "$OUTSIDE" "docs only"
run_case "$OUTSIDE" "$(git -C "$OUTSIDE" rev-parse HEAD~1)"
expect "skips_the_version_check_outside_the_analyzer_tree" 0 '"version_bump":"skipped"'

UNION_REJECT="$SANDBOX/union-reject"
seed_repo "$UNION_REJECT"
printf '\n' >> "$UNION_REJECT/src/E128.Analyzers.Union/UnionExample.cs"
commit_all "$UNION_REJECT" "union source only"
run_case "$UNION_REJECT" "$(git -C "$UNION_REJECT" rev-parse HEAD~1)"
expect "rejects_a_union_source_change_with_no_version_bump" 1 '"version_bump":"missing"'

echo
if [[ $FAILED -eq 0 ]]; then
    ok "$PASSED/$TESTS analyzer release check cases passed"
    exit 0
fi
err "$FAILED/$TESTS analyzer release check cases failed"
exit 1
