#!/usr/bin/env bash
# Behavior tests for analyzer-release-check.sh and version-bump.sh in throwaway git repos.
# Usage: analyzer-release-check-test.sh [--help]
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: analyzer-release-check-test.sh"
    echo "  Run analyzer-release-check.sh against temporary git repos."
    echo "  Covers the version gate (rejected, accepted, skipped, invalid, untracked) and version-bump.sh."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CHECK="$SCRIPTS_DIR/internal/analyzer-release-check.sh"
SCRATCH="$SCRIPTS_DIR/../.opencode/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/analyzer-release-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT

unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE GIT_PREFIX
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_TERMINAL_PROMPT=0
# The sandbox holds no tools/ tree, so the semver comparison runs from the
# repository under test.
export SEMVER_TOOL="$SCRIPTS_DIR/../tools/semver-compare/Program.cs"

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
    git -C "$repo" branch -M main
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

REMOVED_REUSE="$SANDBOX/removed-reuse"
seed_repo "$REMOVED_REUSE"
cat > "$REMOVED_REUSE/src/E128.Analyzers/AnalyzerReleases.Shipped.md" <<'EOF'
## Release 1.0.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-----
E128901 | Design | Warning | Live rule

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-----
E128902 | Design | Warning | Retired rule
EOF
printf 'internal const string DiagnosticId = "E128902";\n' \
    >> "$REMOVED_REUSE/src/E128.Analyzers/Example.cs"
write_csproj "$REMOVED_REUSE" "1.0.1"
commit_all "$REMOVED_REUSE" "reuse a removed id"
run_case "$REMOVED_REUSE" "$(git -C "$REMOVED_REUSE" rev-parse HEAD~1)"
expect "rejects_reuse_of_a_removed_rule_id" 1 '"reused":["E128902"]'

BUMP="$SCRIPTS_DIR/internal/version-bump.sh"

# Run the gate against the working tree: --base names a commit, no new commit is made.
run_case_uncommitted() {
    run_case "$1" "$(git -C "$1" rev-parse HEAD)"
}

# Run the gate without --json so the human-facing error messages land in OUT.
run_case_plain() {
    if OUT="$(cd "$1" && bash "$CHECK" --base "$2" 2>&1)"; then
        RC=0
    else
        RC=$?
    fi
}

# Run the real version-bump.sh inside a repo and capture its output and exit code.
run_bump() {
    local repo="$1"
    shift
    if OUT="$(cd "$repo" && bash "$BUMP" E128.Analyzers "$@" 2>&1)"; then
        RC=0
    else
        RC=$?
    fi
}

csproj_version() {
    rg -o -r '$1' -m1 '<Version>([^<]+)</Version>' "$1/src/E128.Analyzers/E128.Analyzers.csproj"
}

expect_version() {
    local desc="$1" repo="$2" want="$3" got
    TESTS=$((TESTS + 1))
    got="$(csproj_version "$repo")"
    if [[ "$got" == "$want" ]]; then
        PASSED=$((PASSED + 1))
        ok "$desc"
        return
    fi
    FAILED=$((FAILED + 1))
    err "$desc (version $got, wanted $want, output: $OUT)"
}

expect_file_contains() {
    local desc="$1" file="$2" needle="$3"
    TESTS=$((TESTS + 1))
    if grep -qF -- "$needle" "$file"; then
        PASSED=$((PASSED + 1))
        ok "$desc"
        return
    fi
    FAILED=$((FAILED + 1))
    err "$desc (missing '$needle' in $file)"
}

new_feature_repo() {
    seed_repo "$1"
    git -C "$1" checkout -q -b feature
}

# The gate rejects a Version line that changes without a new value.
FORMAT_ONLY="$SANDBOX/format-only"
seed_repo "$FORMAT_ONLY"
printf '\n' >> "$FORMAT_ONLY/src/E128.Analyzers/Example.cs"
printf '<Project>\n  <PropertyGroup>\n      <Version>1.0.0</Version>\n  </PropertyGroup>\n</Project>\n' \
    > "$FORMAT_ONLY/src/E128.Analyzers/E128.Analyzers.csproj"
commit_all "$FORMAT_ONLY" "source and reformatted version"
run_case "$FORMAT_ONLY" "$(git -C "$FORMAT_ONLY" rev-parse HEAD~1)"
expect "rejects_a_reformatted_version_with_the_same_value" 1 '"version_bump":"missing"'

DECREASED="$SANDBOX/decreased"
seed_repo "$DECREASED"
printf '\n' >> "$DECREASED/src/E128.Analyzers/Example.cs"
write_csproj "$DECREASED" "0.9.0"
commit_all "$DECREASED" "source and lower version"
run_case "$DECREASED" "$(git -C "$DECREASED" rev-parse HEAD~1)"
expect "rejects_a_lower_version" 1 '"version_bump":"decreased"'

PRERELEASE_LOWER="$SANDBOX/prerelease-lower"
seed_repo "$PRERELEASE_LOWER"
printf '\n' >> "$PRERELEASE_LOWER/src/E128.Analyzers/Example.cs"
write_csproj "$PRERELEASE_LOWER" "1.0.0-rc.1"
commit_all "$PRERELEASE_LOWER" "source and prerelease of the base"
run_case "$PRERELEASE_LOWER" "$(git -C "$PRERELEASE_LOWER" rev-parse HEAD~1)"
expect "rejects_a_prerelease_of_the_base_version" 1 '"version_bump":"decreased"'

PRERELEASE_RELEASE="$SANDBOX/prerelease-release"
seed_repo "$PRERELEASE_RELEASE"
write_csproj "$PRERELEASE_RELEASE" "1.0.1-rc.1"
commit_all "$PRERELEASE_RELEASE" "move the base to a prerelease"
printf '\n' >> "$PRERELEASE_RELEASE/src/E128.Analyzers/Example.cs"
write_csproj "$PRERELEASE_RELEASE" "1.0.1"
commit_all "$PRERELEASE_RELEASE" "source and release of the prerelease"
run_case "$PRERELEASE_RELEASE" "$(git -C "$PRERELEASE_RELEASE" rev-parse HEAD~1)"
expect "accepts_a_release_after_its_prerelease" 0 '"version_bump":"ok"'

INVALID_CURRENT="$SANDBOX/invalid-current"
seed_repo "$INVALID_CURRENT"
printf '\n' >> "$INVALID_CURRENT/src/E128.Analyzers/Example.cs"
write_csproj "$INVALID_CURRENT" "banana"
commit_all "$INVALID_CURRENT" "source and invalid version"
run_case "$INVALID_CURRENT" "$(git -C "$INVALID_CURRENT" rev-parse HEAD~1)"
expect "rejects_an_invalid_version" 1 '"version_bump":"invalid"'

MISSING_CURRENT="$SANDBOX/missing-current"
seed_repo "$MISSING_CURRENT"
printf '\n' >> "$MISSING_CURRENT/src/E128.Analyzers/Example.cs"
printf '<Project>\n</Project>\n' > "$MISSING_CURRENT/src/E128.Analyzers/E128.Analyzers.csproj"
commit_all "$MISSING_CURRENT" "source and no version"
run_case "$MISSING_CURRENT" "$(git -C "$MISSING_CURRENT" rev-parse HEAD~1)"
expect "rejects_a_missing_version" 1 '"version_bump":"invalid"'

INVALID_BASE_VERSION="$SANDBOX/invalid-base-version"
seed_repo "$INVALID_BASE_VERSION"
write_csproj "$INVALID_BASE_VERSION" "not-semver"
commit_all "$INVALID_BASE_VERSION" "base with an invalid version"
printf '\n' >> "$INVALID_BASE_VERSION/src/E128.Analyzers/Example.cs"
write_csproj "$INVALID_BASE_VERSION" "1.0.1"
commit_all "$INVALID_BASE_VERSION" "source and valid version"
run_case "$INVALID_BASE_VERSION" "$(git -C "$INVALID_BASE_VERSION" rev-parse HEAD~1)"
expect "rejects_an_invalid_base_version" 1 '"version_bump":"invalid"'

# Reject malformed identifiers and compare long numeric prerelease identifiers.
for invalid in 01.0.1 1.0.1-01 1.0.1+foo..bar; do
    repo="$SANDBOX/invalid-${invalid//./_}"
    seed_repo "$repo"
    write_csproj "$repo" "$invalid"
    run_case_uncommitted "$repo"
    expect "rejects_invalid_semver_$invalid" 1 '"version_bump":"invalid"'
done

LONG_PRE="$SANDBOX/long-prerelease"
seed_repo "$LONG_PRE"
write_csproj "$LONG_PRE" "1.0.1-1"
commit_all "$LONG_PRE" "base with numeric prerelease"
write_csproj "$LONG_PRE" "1.0.1-18446744073709551616"
run_case_uncommitted "$LONG_PRE"
expect "compares_large_numeric_prerelease_identifiers" 0 '"version_bump":"ok"'

BUILD_METADATA="$SANDBOX/build-metadata"
seed_repo "$BUILD_METADATA"
write_csproj "$BUILD_METADATA" "1.0.0+new"
run_case_uncommitted "$BUILD_METADATA"
expect "build_metadata_does_not_increase_precedence" 1 '"version_bump":"missing"'

# A semver tool that cannot run must fail closed as an environment error. The
# gate once swallowed the tool's stderr and reported a missing SDK as "not semver".
run_case_with_tool() {
    local repo="$1" base="$2" tool="$3"
    if OUT="$(cd "$repo" && SEMVER_TOOL="$tool" bash "$CHECK" --base "$base" --json)"; then
        RC=0
    else
        RC=$?
    fi
}

MISSING_TOOL="$SANDBOX/missing-tool"
seed_repo "$MISSING_TOOL"
printf '\n' >> "$MISSING_TOOL/src/E128.Analyzers/Example.cs"
write_csproj "$MISSING_TOOL" "1.0.1"
commit_all "$MISSING_TOOL" "source and bump"
run_case_with_tool "$MISSING_TOOL" "$(git -C "$MISSING_TOOL" rev-parse HEAD~1)" "$SANDBOX/no-such-tool/Program.cs"
expect "reports_a_semver_tool_failure_as_an_environment_error" 1 'semver compare tool failed'

# An unresolvable base ref must fail closed, not skip the gate.
BAD_BASE="$SANDBOX/bad-base"
seed_repo "$BAD_BASE"
printf '\n' >> "$BAD_BASE/src/E128.Analyzers/Example.cs"
commit_all "$BAD_BASE" "source only"
run_case "$BAD_BASE" "0000000000000000000000000000000000000000"
expect "rejects_an_unresolvable_base_ref" 1 '"status":"error"'
run_case "$BAD_BASE" ""
expect "rejects_an_empty_base_ref" 1 '"status":"error"'

# A new file that no commit holds yet still counts as a source change.
UNTRACKED="$SANDBOX/untracked"
seed_repo "$UNTRACKED"
printf 'namespace E128.Analyzers.Union;\n' > "$UNTRACKED/src/E128.Analyzers.Union/Fresh.cs"
run_case_uncommitted "$UNTRACKED"
expect "rejects_an_untracked_source_file_with_no_version_bump" 1 '"version_bump":"missing"'

STAGED_ONLY="$SANDBOX/staged-only"
seed_repo "$STAGED_ONLY"
printf '\n' >> "$STAGED_ONLY/src/E128.Analyzers.Union/UnionExample.cs"
git -C "$STAGED_ONLY" add src/E128.Analyzers.Union/UnionExample.cs
git -C "$STAGED_ONLY" show HEAD:src/E128.Analyzers.Union/UnionExample.cs > "$STAGED_ONLY/src/E128.Analyzers.Union/UnionExample.cs"
run_case_uncommitted "$STAGED_ONLY"
expect "rejects_a_staged_change_reverted_in_the_worktree" 1 '"version_bump":"missing"'
run_bump "$STAGED_ONLY" patch
expect_version "bumps_a_staged_change_reverted_in_the_worktree" "$STAGED_ONLY" "1.0.1"

CODEFIXERS_REJECT="$SANDBOX/codefixers-reject"
seed_repo "$CODEFIXERS_REJECT"
printf '\n' >> "$CODEFIXERS_REJECT/src/E128.Analyzers.CodeFixers/Fixer.cs"
commit_all "$CODEFIXERS_REJECT" "code fixer source only"
run_case "$CODEFIXERS_REJECT" "$(git -C "$CODEFIXERS_REJECT" rev-parse HEAD~1)"
expect "rejects_a_codefixers_source_change_with_no_version_bump" 1 '"version_bump":"missing"'

# Shipped IDs come from the first column. A Notes cell that names an ID releases nothing.
SHIPPED_NOTES="$SANDBOX/shipped-notes"
seed_repo "$SHIPPED_NOTES"
printf 'class Ids { const string A = "E128001"; const string B = "E128999"; }\n' \
    > "$SHIPPED_NOTES/src/E128.Analyzers/Ids.cs"
printf '## Release 1.0.0\n\n### New Rules\n\nRule ID | Category | Severity | Notes\n--------|----------|----------|------\nE128001 | E128-Design | Warning | Supersedes E128999 in the next release.\n' \
    > "$SHIPPED_NOTES/src/E128.Analyzers/AnalyzerReleases.Shipped.md"
commit_all "$SHIPPED_NOTES" "ids and shipped notes"
run_case_uncommitted "$SHIPPED_NOTES"
expect "reports_an_id_named_only_in_a_shipped_notes_cell_as_missing" 1 '"missing":["E128999"]'

SHIPPED_FIRST="$SANDBOX/shipped-first"
seed_repo "$SHIPPED_FIRST"
printf 'class Ids { const string A = "E128001"; }\n' > "$SHIPPED_FIRST/src/E128.Analyzers/Ids.cs"
printf '## Release 1.0.0\n\n### New Rules\n\nRule ID | Category | Severity | Notes\n--------|----------|----------|------\nE128001|E128-Design|Warning|Plain row with no padding.\n' \
    > "$SHIPPED_FIRST/src/E128.Analyzers/AnalyzerReleases.Shipped.md"
commit_all "$SHIPPED_FIRST" "ids and shipped rows"
run_case_uncommitted "$SHIPPED_FIRST"
expect "reads_the_first_column_of_an_unpadded_shipped_row" 0 '"status":"clean"'

# version-bump.sh and the gate share one source scope.
SCOPE_LINE_BUMP="$(rg -F 'ANALYZER_SOURCE_PATHS=(' "$BUMP" | head -1 || true)"
SCOPE_LINE_CHECK="$(rg -F 'ANALYZER_SOURCE_PATHS=(' "$CHECK" | head -1 || true)"
TESTS=$((TESTS + 1))
if [[ -n "$SCOPE_LINE_BUMP" && "$SCOPE_LINE_BUMP" == "$SCOPE_LINE_CHECK" ]]; then
    PASSED=$((PASSED + 1))
    ok "the_bump_script_and_the_gate_share_one_source_scope"
else
    FAILED=$((FAILED + 1))
    err "the_bump_script_and_the_gate_share_one_source_scope (bump: '$SCOPE_LINE_BUMP', gate: '$SCOPE_LINE_CHECK')"
fi

# A bump that the script makes must satisfy the gate, whichever tree changed.
for tree in E128.Analyzers E128.Analyzers.CodeFixers E128.Analyzers.Union; do
    repo="$SANDBOX/bump-$tree"
    new_feature_repo "$repo"
    printf 'namespace %s;\nclass Added { }\n' "$tree" > "$repo/src/$tree/Added.cs"
    commit_all "$repo" "add a class to $tree"
    run_bump "$repo"
    expect_version "bumps_the_version_for_a_$tree-source_change" "$repo" "1.0.1"
    run_case "$repo" "$(git -C "$repo" merge-base main HEAD)"
    expect "the_gate_accepts_the_bump_for_$tree" 0 '"version_bump":"ok"'
done

BUMP_UNTRACKED="$SANDBOX/bump-untracked"
new_feature_repo "$BUMP_UNTRACKED"
printf 'namespace E128.Analyzers.CodeFixers;\nclass Fresh { }\n' > "$BUMP_UNTRACKED/src/E128.Analyzers.CodeFixers/Fresh.cs"
run_bump "$BUMP_UNTRACKED"
expect_version "bumps_the_version_for_an_untracked_codefixers_file" "$BUMP_UNTRACKED" "1.0.1"

BUMP_METADATA_AUTO="$SANDBOX/bump-metadata-auto"
new_feature_repo "$BUMP_METADATA_AUTO"
printf 'E128.Analyzers.Example\n' > "$BUMP_METADATA_AUTO/src/E128.Analyzers/PublicAPI.Unshipped.txt"
commit_all "$BUMP_METADATA_AUTO" "add a public API baseline row"
run_bump "$BUMP_METADATA_AUTO"
expect_version "bumps_the_version_for_a_package_metadata_change" "$BUMP_METADATA_AUTO" "1.0.1"
run_case "$BUMP_METADATA_AUTO" "$(git -C "$BUMP_METADATA_AUTO" merge-base main HEAD)"
expect "the_gate_accepts_the_bump_for_a_metadata_change" 0 '"version_bump":"ok"'

BUMP_METADATA_PATCH="$SANDBOX/bump-metadata-patch"
new_feature_repo "$BUMP_METADATA_PATCH"
printf 'E128.Analyzers.Example\n' > "$BUMP_METADATA_PATCH/src/E128.Analyzers/PublicAPI.Unshipped.txt"
commit_all "$BUMP_METADATA_PATCH" "add a public API baseline row"
run_bump "$BUMP_METADATA_PATCH" patch
expect_version "bumps_the_version_for_an_explicit_patch_on_a_metadata_change" "$BUMP_METADATA_PATCH" "1.0.1"

BUMP_README_ONLY="$SANDBOX/bump-readme-only"
new_feature_repo "$BUMP_README_ONLY"
printf '# package readme\n' > "$BUMP_README_ONLY/src/E128.Analyzers/README.md"
commit_all "$BUMP_README_ONLY" "edit the package readme"
run_bump "$BUMP_README_ONLY"
expect_version "skips_the_bump_for_an_analyzer_readme_change" "$BUMP_README_ONLY" "1.0.0"
run_case "$BUMP_README_ONLY" "$(git -C "$BUMP_README_ONLY" rev-parse HEAD~1)"
expect "accepts_an_analyzer_readme_change_without_a_bump" 0 '"version_bump":"skipped"'

BUMP_README_SYNC="$SANDBOX/bump-readme-sync"
new_feature_repo "$BUMP_README_SYNC"
printf 'Install: `Include="E128.Analyzers" Version="1.0.0"`\n' \
    > "$BUMP_README_SYNC/src/E128.Analyzers/README.md"
commit_all "$BUMP_README_SYNC" "add the package readme"
printf '\n' >> "$BUMP_README_SYNC/src/E128.Analyzers/Example.cs"
run_bump "$BUMP_README_SYNC"
expect_version "bumps_the_version_for_a_code_change" "$BUMP_README_SYNC" "1.0.1"
expect_file_contains "the_bump_updates_the_readme_install_version" \
    "$BUMP_README_SYNC/src/E128.Analyzers/README.md" 'Include="E128.Analyzers" Version="1.0.1"'

BUMP_TWICE="$SANDBOX/bump-twice"
new_feature_repo "$BUMP_TWICE"
printf 'namespace E128.Analyzers.Union;\nclass Added { }\n' > "$BUMP_TWICE/src/E128.Analyzers.Union/Added.cs"
run_bump "$BUMP_TWICE"
run_bump "$BUMP_TWICE"
expect_version "a_second_bump_run_changes_nothing" "$BUMP_TWICE" "1.0.1"

BUMP_OUTSIDE="$SANDBOX/bump-outside"
new_feature_repo "$BUMP_OUTSIDE"
printf 'more docs\n' >> "$BUMP_OUTSIDE/docs/readme.md"
commit_all "$BUMP_OUTSIDE" "docs only"
run_bump "$BUMP_OUTSIDE"
expect_version "skips_the_bump_outside_the_package_trees" "$BUMP_OUTSIDE" "1.0.0"

# On the default branch the merge base with main is HEAD itself, so the plain
# bump command sees no change. The gate names --base so a post-merge run works.
run_case_plain "$SOURCE_REJECT" "$(git -C "$SOURCE_REJECT" rev-parse HEAD~1)"
expect "the_gate_message_names_a_base_aware_bump_command" 1 'version-bump.sh E128.Analyzers --base'

BUMP_ON_MAIN="$SANDBOX/bump-on-main"
seed_repo "$BUMP_ON_MAIN"
printf '\n' >> "$BUMP_ON_MAIN/src/E128.Analyzers/Example.cs"
commit_all "$BUMP_ON_MAIN" "feat: port a rule"
run_bump "$BUMP_ON_MAIN"
expect_version "the_plain_bump_on_main_sees_no_change" "$BUMP_ON_MAIN" "1.0.0"
run_bump "$BUMP_ON_MAIN" --base "$(git -C "$BUMP_ON_MAIN" rev-parse HEAD~1)"
expect_version "a_base_bump_rises_one_minor_for_a_feat_on_main" "$BUMP_ON_MAIN" "1.1.0"
run_case "$BUMP_ON_MAIN" "$(git -C "$BUMP_ON_MAIN" rev-parse HEAD~1)"
expect "the_gate_accepts_a_base_bump_on_main" 0 '"version_bump":"ok"'

BUMP_ON_MAIN_TWICE="$SANDBOX/bump-on-main-twice"
seed_repo "$BUMP_ON_MAIN_TWICE"
printf '\n' >> "$BUMP_ON_MAIN_TWICE/src/E128.Analyzers/Example.cs"
write_csproj "$BUMP_ON_MAIN_TWICE" "1.0.1"
commit_all "$BUMP_ON_MAIN_TWICE" "source and bump"
run_bump "$BUMP_ON_MAIN_TWICE" --base "$(git -C "$BUMP_ON_MAIN_TWICE" rev-parse HEAD~1)"
expect_version "a_base_bump_that_already_meets_the_target_changes_nothing" "$BUMP_ON_MAIN_TWICE" "1.0.1"

echo
if [[ $FAILED -eq 0 ]]; then
    ok "$PASSED/$TESTS analyzer release check cases passed"
    exit 0
fi
err "$FAILED/$TESTS analyzer release check cases failed"
exit 1
