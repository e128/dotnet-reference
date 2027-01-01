#!/usr/bin/env bash
# Prove that a fix's regression tests fail on the source before the fix.
# Usage: fix-replay.sh [--commit SHA | --message MSG] [--force] [--keep] [--json] [--help]
#
# A fix(analyzers) commit adds or changes tests. A test that passes on both sides
# of the fix proves nothing. This script builds a scratch git worktree outside the
# checkout at the source before the fix, lays the fix's test files
# over it, runs the changed test classes, and requires at least one failure. A
# build failure counts as red too, because the tests then need the fix to compile.
#
# --commit SHA  replays a commit: base src is SHA^, tests come from SHA.
# --message MSG replays the working tree for a ship: base src is the merge base,
#               tests come from the working tree. Without --commit this is the mode.
# A change whose subject is not fix(analyzers) exits 0 unless --force is given.
# The regular test gate proves the tests pass on the fixed source, so this script
# runs only the red side. The ship runs it with verify-and-ship.sh --replay.
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

COMMIT=""
MESSAGE=""
FORCE=false
KEEP=false
JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --commit) COMMIT="${2:?--commit requires a SHA}"; shift ;;
        --message) MESSAGE="${2:?--message requires a value}"; shift ;;
        --force) FORCE=true ;;
        --keep) KEEP=true ;;
        --json) JSON=true ;;
        --help) sed -n '2,3p' "${BASH_SOURCE[0]}" | sed 's/^# //'; exit 0 ;;
        *) err "Unknown argument: $1"; exit 1 ;;
    esac
    shift
done

ROOT="$(find_repo_root)"
SCRIPTS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$ROOT" || exit 1

report() {
    local status="$1" detail="$2"
    if [[ "$JSON" == true ]]; then
        jq -nc --arg status "$status" --arg detail "$detail" --arg classes "${CLASSES[*]:-}" \
            '{status: $status, detail: $detail, classes: ($classes | split(" ") | map(select(length > 0)))}'
    elif [[ "$status" == red || "$status" == skipped ]]; then
        ok "$detail"
    else
        err "$detail"
    fi
}

CLASSES=()
if [[ -n "$COMMIT" ]]; then
    FIX="$(git rev-parse --verify "$COMMIT^{commit}")"
    BASE="$(git rev-parse --verify "$FIX^")"
    SUBJECT="$(git log -1 --format=%s "$FIX")"
    mapfile -t TEST_FILES < <(git diff --name-only --diff-filter=AM "$BASE" "$FIX" -- 'tests/*.cs')
else
    BASE="$(merge_base_or_head "$(default_base_ref)")"
    SUBJECT="$(printf '%s\n' "$MESSAGE" | head -1)"
    mapfile -t TEST_FILES < <(
        {
            git diff --name-only --diff-filter=AM "$BASE" -- 'tests/*.cs'
            git ls-files --others --exclude-standard -- 'tests/*.cs'
        } | sort -u
    )
fi

if [[ "$FORCE" == false ]] && ! printf '%s\n' "$SUBJECT" | rg -q '^fix\(analyzers\)!?:'; then
    report skipped "Not a fix(analyzers) change: nothing to replay."
    exit 0
fi

for file in ${TEST_FILES[@]+"${TEST_FILES[@]}"}; do
    if [[ -n "$COMMIT" ]]; then
        git show "$FIX:$file" | rg -q '\[(Fact|Theory)\b' || continue
    else
        rg -q '\[(Fact|Theory)\b' "$file" || continue
    fi
    CLASSES+=("$(basename "$file" .cs)")
done

if [[ ${#CLASSES[@]} -eq 0 ]]; then
    report no-tests "The fix adds or changes no test class. A fix needs a regression test."
    exit 1
fi

# The worktree must sit outside this checkout. The SDK reads every .globalconfig
# in the ancestor directories, and two global configs that set one key cancel
# it, so a worktree under .opencode/tmp/ builds with a broken analyzer policy.
REPLAY_DIR="${FIX_REPLAY_DIR:-${TMPDIR:-/tmp}/e128-fix-replay}"
mkdir -p "$REPLAY_DIR"
WT="$(mktemp -d "$REPLAY_DIR/replay.XXXXXX")"
rmdir "$WT"
cleanup() {
    if [[ "$KEEP" == false ]]; then
        git -C "$ROOT" worktree remove --force "$WT" > /dev/null 2>&1 || true
    else
        warn "Kept the replay worktree: $WT"
    fi
}
trap cleanup EXIT
git worktree add -q --detach "$WT" "$BASE"

# Lay the fix's test files over the base tree. Every changed file under tests/
# comes along, so a new stub or helper the tests need is present.
if [[ -n "$COMMIT" ]]; then
    while IFS= read -r file; do
        mkdir -p "$WT/$(dirname "$file")"
        git show "$FIX:$file" > "$WT/$file"
    done < <(git diff --name-only --diff-filter=AM "$BASE" "$FIX" -- tests)
else
    while IFS= read -r file; do
        mkdir -p "$WT/$(dirname "$file")"
        cp "$ROOT/$file" "$WT/$file"
    done < <(
        {
            git diff --name-only --diff-filter=AM "$BASE" -- tests
            git ls-files --others --exclude-standard -- tests
        } | sort -u
    )
fi

info "Replaying ${#CLASSES[@]} test class(es) on the source at $(git rev-parse --short "$BASE")"
rc=0
out="$(cd "$WT" && "$SCRIPTS/build.sh" 2>&1)" || rc=$?
if [[ "$rc" -eq 0 ]]; then
    out="$(cd "$WT" && "$SCRIPTS/test.sh" "${CLASSES[@]}" 2>&1)" || rc=$?
else
    out+=$'\nBuild failed'
fi

if [[ "$rc" -eq 3 ]]; then
    printf '%s\n' "$out" | tail -15 >&2
    report error "No replayed test ran. Check the class names: ${CLASSES[*]}"
    exit 1
fi
if [[ "$rc" -eq 0 ]]; then
    printf '%s\n' "$out" | tail -15 >&2
    report green "Every replayed test passes on the source before the fix. The tests do not prove the fix."
    exit 1
fi
if printf '%s\n' "$out" | rg -q 'Build failed'; then
    # Only a compile error inside a test file is red. Any other build error is the
    # environment (restore, SDK, analyzer), which proves nothing about the tests.
    if printf '%s\n' "$out" | rg -q '/tests/[^:]*\.cs\(\d+,\d+\): error CS'; then
        printf '%s\n' "$out" | rg ': error ' | sort -u | head -10
        report red "Red: the tests do not compile against the source before the fix."
    else
        printf '%s\n' "$out" | rg -i 'error' | sort -u | head -20 >&2
        report error "The replay build failed outside the test files. Fix the environment, then rerun."
        exit 2
    fi
else
    printf '%s\n' "$out" | rg -i 'failed|error' | head -20
    report red "Red: at least one replayed test fails on the source before the fix."
fi
