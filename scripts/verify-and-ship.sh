#!/usr/bin/env bash
# Verify, squash, commit, and push a feature branch: format → bump → check → perf gate → stage → squash → scan and commit → push.
# The check is proportional to the change set. The version bump runs only when the change touches analyzer source.
# Usage: verify-and-ship.sh --message MSG [--no-version-bump] [--skip-tests] [--perf] [--json] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
cd "$ROOT" || exit 1
JSON=false
VERSION_BUMP=true
SKIP_TESTS=false
PERF=false
MESSAGE=""

while [[ $# -gt 0 ]]; do
    case "$1" in
        --json)             JSON=true ;;
        --no-version-bump)  VERSION_BUMP=false ;;
        --skip-tests)       SKIP_TESTS=true ;;
        --perf)             PERF=true ;;
        --message|-m)       shift; MESSAGE="${1:?--message requires a value}" ;;
        --help)
            echo "Usage: verify-and-ship.sh --message MSG [--no-version-bump] [--skip-tests] [--perf] [--json]"
            echo "  Ship the current feature branch as one commit."
            echo "  Pipeline: format → bump → check → perf gate → stage → squash → scan and commit → push."
            echo "  The script squashes only commits that no remote has seen and never force-pushes."
            echo ""
            echo "Options:"
            echo "  --message, -m MSG    Commit message (required)"
            echo "  --no-version-bump    Skip version-bump.sh"
            echo "  --skip-tests         Skip the build and test half of the check"
            echo "  --perf               Run scripts/perf-gate.sh before staging (blocks allocation regressions)"
            echo "  --json               Print one JSON object"
            echo "  --help               Show this help"
            exit 0
            ;;
        *) err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

if [[ -z "$MESSAGE" ]]; then
    err "Commit message required: --message \"...\""
    exit 1
fi
if [[ "$MESSAGE" =~ $EMAIL_REGEX ]]; then
    err "The commit message contains an email address. Remove every address, placeholders included."
    exit 1
fi

# ── Validate before any mutation ──────────────────
BRANCH="$(git branch --show-current)"
if [[ -z "$BRANCH" ]]; then
    err "Detached HEAD. Check out a feature branch first."
    exit 1
fi

default_ref="$(git symbolic-ref -q --short refs/remotes/origin/HEAD || true)"
DEFAULT_BRANCH="${default_ref#origin/}"
DEFAULT_BRANCH="${DEFAULT_BRANCH:-main}"
if [[ "$BRANCH" == "$DEFAULT_BRANCH" || "$BRANCH" == main ]]; then
    err "Refusing to ship the default branch ($BRANCH). Check out a feature branch."
    exit 1
fi

BASE_REF="refs/remotes/origin/$DEFAULT_BRANCH"
if ! git rev-parse --verify -q "$BASE_REF^{commit}" > /dev/null; then
    err "Cannot find origin/$DEFAULT_BRANCH. Fetch it, then retry."
    exit 1
fi

# SQUASH_BASE is the newest commit that a remote already has, or the merge base for a first push.
if git config --get "branch.$BRANCH.merge" > /dev/null; then
    upstream_remote="$(git config --get "branch.$BRANCH.remote" || true)"
    upstream_merge="$(git config --get "branch.$BRANCH.merge" || true)"
    if [[ "$upstream_remote" != origin || "$upstream_merge" != "refs/heads/$BRANCH" ]]; then
        err "The upstream of $BRANCH must be origin/$BRANCH. Found ${upstream_remote:-none} ${upstream_merge:-none}."
        exit 1
    fi
    if ! SQUASH_BASE="$(git rev-parse --verify -q '@{upstream}^{commit}')"; then
        err "The upstream of $BRANCH is configured but cannot be resolved."
        exit 1
    fi
    if ! git merge-base --is-ancestor "$SQUASH_BASE" HEAD; then
        err "$BRANCH has diverged from its upstream. Shipping would need a force push."
        exit 1
    fi
else
    if git rev-parse --verify -q "refs/remotes/origin/$BRANCH" > /dev/null; then
        err "origin/$BRANCH exists but $BRANCH has no upstream. Set the upstream, then retry."
        exit 1
    fi
    if ! SQUASH_BASE="$(git merge-base "$BASE_REF" HEAD)"; then
        err "$BRANCH shares no history with origin/$DEFAULT_BRANCH."
        exit 1
    fi
fi

if [[ "$(git rev-parse HEAD)" == "$SQUASH_BASE" && -z "$(git status --porcelain)" ]]; then
    err "Nothing to ship on $BRANCH."
    exit 1
fi

# ── Change plan ───────────────────────────────────
# gate-plan.sh reads the merge base to the working tree, so the plan covers
# unpushed commits, staged edits, and untracked files.
PLAN="$("$ROOT/scripts/internal/gate-plan.sh")"
plan_field() { printf '%s\n' "$PLAN" | sed -n "s/^$1=//p"; }
plan_has_gate() { [[ " $(plan_field gates) " == *" $1 "* ]]; }

# ── Pipeline ──────────────────────────────────────
step=0
total=7
report_step() {
    step=$((step + 1))
    if [[ "$JSON" != true ]]; then
        info "[$step/$total] $1"
    fi
}

# Run a gate. A failure prints the gate output and stops the run.
run_gate() {
    local label="$1"
    shift
    report_step "$label"
    local out
    if ! out="$("$@" 2>&1)"; then
        err "$label failed"
        printf '%s\n' "$out" >&2
        exit 1
    fi
    if [[ "$JSON" != true && -n "$out" ]]; then
        printf '%s\n' "$out"
    fi
}

FORMAT_ARGS=(--changed)
if [[ "${E128_NO_JB:-0}" == "1" ]]; then
    FORMAT_ARGS+=(--no-jb)
fi
run_gate "Formatting changed files" "$ROOT/scripts/format.sh" "${FORMAT_ARGS[@]}"

if [[ "$VERSION_BUMP" == true && "$(plan_field version_bump)" == true ]]; then
    run_gate "Bumping version" "$ROOT/scripts/internal/version-bump.sh" E128.Analyzers --message "$MESSAGE"
else
    report_step "Skipping version bump"
fi

# The generated snapshot table carries the package version, so a bump or a rule
# change makes it stale. Check first, regenerate only on drift, so a clean ship
# adds no diff. The check step stays inside the bump section and keeps the
# seven-step numbering stable.
if plan_has_gate rule-count && ! "$ROOT/scripts/rule-count.sh" --check > /dev/null 2>&1; then
    run_gate "Regenerating rule-count snapshot" "$ROOT/scripts/rule-count.sh" --write
fi

CHECK_ARGS=(--ship)
if [[ "$SKIP_TESTS" == true ]]; then
    CHECK_ARGS+=(--no-build-test)
fi
run_gate "Running check (gates for the changed paths)" "$ROOT/scripts/check.sh" "${CHECK_ARGS[@]}"
if [[ "$PERF" == true ]]; then
    run_gate "Running performance gate" "$ROOT/scripts/perf-gate.sh"
else
    report_step "Skipping performance gate"
fi
run_gate "Staging all changes" "$ROOT/scripts/internal/stage.sh" --include-new

report_step "Squashing unpushed commits"
PRE_SQUASH_HEAD="$(git rev-parse HEAD)"
git reset --soft "$SQUASH_BASE"

# commit.sh runs the precommit scan over the whole squashed index, then commits.
report_step "Scanning and committing"
if ! commit_out="$("$ROOT/scripts/internal/commit.sh" --checked "$MESSAGE" 2>&1)"; then
    git reset --soft "$PRE_SQUASH_HEAD"
    err "Scan or commit failed. History is restored."
    printf '%s\n' "$commit_out" >&2
    exit 1
fi

report_step "Pushing $BRANCH"
if ! push_out="$(git push -u origin "$BRANCH" 2>&1)"; then
    err "Push failed. The result on origin may be unknown."
    printf '%s\n' "$push_out" >&2
    err "The squashed commit stays on $BRANCH. Run git fetch origin and compare origin/$BRANCH before you retry."
    err "To restore the original commits, run: git reset --soft $PRE_SQUASH_HEAD"
    exit 1
fi

if [[ "$JSON" == true ]]; then
    json_object status=ok branch="$BRANCH" commit="$(git rev-parse HEAD)" message="$MESSAGE" version_bumped="$VERSION_BUMP" tests_skipped="$SKIP_TESTS" perf_checked="$PERF"
else
    ok "Shipped $BRANCH"
fi
