#!/usr/bin/env bash
# Verify format, build, tests, and repository gates.
# Usage: check.sh [--all] [--no-format] [--json]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

SCRIPTS="$(dirname "${BASH_SOURCE[0]}")"
ALL=false; NO_FORMAT=false; JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --all)       ALL=true ;;
        --no-format) NO_FORMAT=true ;;
        --json)      JSON=true ;;
        *)           err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

STEPS=()
RESULTS=()
EXIT=0

# Step 1: Shell lint
STEPS+=("shell")
if "$SCRIPTS/lint-shell.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1a: Source comment ban
STEPS+=("comment-scan")
if "$SCRIPTS/comment-scan.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1a2: Instruction tier prose gate
STEPS+=("prose")
if "$SCRIPTS/prose-gate.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

ROOT="$(find_repo_root)"
base="$(git -C "$ROOT" merge-base origin/main HEAD 2> /dev/null || git -C "$ROOT" rev-parse HEAD)"

# Step 1b: Shipping tests. The suite takes about a minute, so --all runs it only
# when a script it covers differs from the merge base with main.
if [[ "$ALL" == true ]]; then
    SHIP_FILES=(
        scripts/verify-and-ship.sh scripts/verify-and-ship-test.sh scripts/lib.sh
        scripts/internal/version-bump.sh scripts/internal/commit.sh
        scripts/internal/stage.sh scripts/internal/precommit.sh
    )
    if [[ -n "$(git -C "$ROOT" diff --name-only "$base" -- "${SHIP_FILES[@]}")" ]]; then
        STEPS+=("shell-tests")
        if "$SCRIPTS/verify-and-ship-test.sh" > /dev/null 2>&1; then
            RESULTS+=("ok")
        else
            RESULTS+=("fail")
            EXIT=1
        fi
    fi
fi

# Step 1b2: Guard hook behavior
STEPS+=("hook-test")
if "$SCRIPTS/hook-test.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1c: Analyzer release files and version bump. The check owns the analyzer
# directory list and the base ref, so this step holds no copy of either.
STEPS+=("analyzer-release")
if "$SCRIPTS/internal/analyzer-release-check.sh" --base "$base" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1d: Package compatibility and guidance before shipping.
if [[ "$ALL" == true ]]; then
    STEPS+=("package-tests")
    if "$SCRIPTS/analyzer-package-test.sh" > /dev/null 2>&1; then
        RESULTS+=("ok")
    else
        RESULTS+=("fail")
        EXIT=1
    fi
fi

# Step 2: Format check
if [[ "$NO_FORMAT" == false ]]; then
    STEPS+=("format")
    if "$SCRIPTS/format.sh" --check > /dev/null 2>&1; then
        RESULTS+=("ok")
    else
        RESULTS+=("fail")
        EXIT=1
    fi
fi

# Step 3: Build
STEPS+=("build")
if "$SCRIPTS/build.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    [[ $EXIT -eq 0 ]] && EXIT=1
fi

# Step 3a: Analyzer rule-count snapshot. Runs after the build, because the
# E128.Analyzers row reads the local analyzer assembly.
STEPS+=("rule-count")
if "$SCRIPTS/rule-count.sh" --check > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    [[ $EXIT -eq 0 ]] && EXIT=1
fi

# Step 4: Test
STEPS+=("test")
TEST_ARGS=()
[[ "$ALL" == true ]] && TEST_ARGS+=(--all)
if "$SCRIPTS/test.sh" "${TEST_ARGS[@]}" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    [[ $EXIT -eq 0 ]] && EXIT=1
fi

if [[ "$JSON" == true ]]; then
    # Build JSON manually
    printf '{"status":"%s","steps":{' "$([ $EXIT -eq 0 ] && echo ok || echo fail)"
    for i in "${!STEPS[@]}"; do
        [[ $i -gt 0 ]] && printf ','
        printf '"%s":"%s"' "${STEPS[$i]}" "${RESULTS[$i]}"
    done
    printf '}}\n'
else
    for i in "${!STEPS[@]}"; do
        if [[ "${RESULTS[$i]}" == "ok" ]]; then
            ok "${STEPS[$i]}"
        else
            err "${STEPS[$i]}"
        fi
    done
    echo
    if [[ $EXIT -eq 0 ]]; then
        ok "All checks passed"
    else
        err "Some checks failed"
    fi
fi

exit $EXIT
