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

ROOT="$(find_repo_root)"
LOCK="$ROOT/.claude/tmp/check.lock"
mkdir -p "$ROOT/.claude/tmp"

# Two runs share the artifacts tree, so a second run corrupts the first build.
# Reclaim a lock whose owner is gone, so a killed run cannot block later runs.
# Shape and rationale copy lock_ledger in scripts/tdd-track.sh.
if ! mkdir "$LOCK" 2> /dev/null; then
    owner="$(cat "$LOCK/pid" 2> /dev/null || true)"
    if [[ -z "$owner" ]]; then
        sleep 0.2
        owner="$(cat "$LOCK/pid" 2> /dev/null || true)"
    fi
    if [[ -n "$owner" ]] && ps -p "$owner" > /dev/null 2>&1; then
        err "check.sh is already running as pid $owner. Wait for it, then retry."
        exit 1
    fi
    rm -f "$LOCK/pid"
    rmdir "$LOCK" 2> /dev/null || true
    if ! mkdir "$LOCK" 2> /dev/null; then
        err "check.sh is already running: $LOCK"
        exit 1
    fi
fi
printf '%s\n' "$$" > "$LOCK/pid"
trap 'rm -f "$LOCK/pid"; rmdir "$LOCK" 2> /dev/null || true' EXIT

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

# Step 1a0: Commit author and committer identity
STEPS+=("commit-identity")
if "$SCRIPTS/internal/commit-identity-check.sh" > /dev/null 2>&1; then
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

# Step 1a1: Analyzer README drift
STEPS+=("readme-diff")
if "$SCRIPTS/readme-table-diff.sh" --analyzer > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1a2: Instruction tier prose gate
STEPS+=("prose")
if "$SCRIPTS/prose-gate.sh" --max-lines 530 > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1a3: Every severity none carries a written reason.
STEPS+=("severity-reason")
if "$SCRIPTS/internal/severity-reason-check.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1a3a: The severity-reason gate's own fixtures.
STEPS+=("severity-reason-test")
if "$SCRIPTS/internal/severity-reason-check.sh" --self-test > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1a4: SDK, TFM, and container alignment.
STEPS+=("runtime-matrix")
if "$SCRIPTS/runtime-matrix.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1a5: YAML syntax.
STEPS+=("lint-yaml")
if "$SCRIPTS/lint-yaml.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

base="$(git -C "$ROOT" merge-base origin/main HEAD 2> /dev/null || git -C "$ROOT" rev-parse HEAD)"

# Step 1b: Shipping tests, analyzer release fixtures, and TDD tracking fixtures.
# CI runs these on every push, so --all runs them too. A change outside the
# scripts they cover (global.json, a workflow, an SDK bump) still breaks them,
# and a conditional run let that failure reach CI green-locally.
if [[ "$ALL" == true ]]; then
    for suite in verify-and-ship-test.sh analyzer-release-check-test.sh tdd-track-test.sh; do
        STEPS+=("$suite")
        if suite_out="$(bash "$SCRIPTS/$suite" 2>&1)"; then
            RESULTS+=("ok")
        else
            RESULTS+=("fail")
            EXIT=1
            printf '%s\n' "$suite_out" >&2
        fi
    done
fi

# Step 1b2: Guard hook behavior
STEPS+=("hook-test")
if "$SCRIPTS/hook-test.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1b2a: Harness permission parity
STEPS+=("permission-parity")
if "$SCRIPTS/permission-parity.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1b2b: Every code fixer has a decline test or an allowlist entry
STEPS+=("fixer-decline")
if "$SCRIPTS/internal/fixer-decline-coverage.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1b2c: Every new fixer test uses StrictWarnings or an allowlist entry.
STEPS+=("fixer-strict")
if "$SCRIPTS/internal/fixer-strict-warnings.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1b3: Coverage gate fixtures
STEPS+=("coverage-fixtures")
if "$SCRIPTS/coverage-areas.sh" --self-test > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

# Step 1b4: Analyzer metadata gate fixtures and the generated agent mirror.
STEPS+=("analyzer-metadata-test")
if "$SCRIPTS/internal/analyzer-metadata-check.sh" --self-test > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    EXIT=1
fi

STEPS+=("opencode-mirror")
if "$SCRIPTS/internal/opencode-agents.sh" check > /dev/null 2>&1; then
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

# Step 3: Build. Debug and Release compile different paths, so the local gate
# checks both. CI validates Release separately.
STEPS+=("build")
if "$SCRIPTS/build.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    [[ $EXIT -eq 0 ]] && EXIT=1
fi

# Step 3a: Release build. A Release-only diagnostic must fail before the push.
STEPS+=("build-release")
if "$SCRIPTS/build.sh" --configuration Release > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    [[ $EXIT -eq 0 ]] && EXIT=1
fi

# Step 3b: Analyzer rule-count snapshot. Runs after the build, because the
# E128.Analyzers row reads the local analyzer assembly.
STEPS+=("rule-count")
if "$SCRIPTS/rule-count.sh" --check > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    [[ $EXIT -eq 0 ]] && EXIT=1
fi

# Step 3b: Rule category and severity against the release rows. Reads the built assemblies.
STEPS+=("release-metadata")
if "$SCRIPTS/internal/analyzer-metadata-check.sh" > /dev/null 2>&1; then
    RESULTS+=("ok")
else
    RESULTS+=("fail")
    [[ $EXIT -eq 0 ]] && EXIT=1
fi

# Step 4: Test. --all runs the CI test run with coverage and its floors, so the
# ship gate exercises exactly the suite and coverage gate that CI gates on.
STEPS+=("test")
TEST_ARGS=()
TEST_SCRIPT="$SCRIPTS/test.sh"
if [[ "$ALL" == true ]]; then
    TEST_ARGS+=(--gate-only)
    TEST_SCRIPT="$SCRIPTS/coverage.sh"
fi
if "$TEST_SCRIPT" "${TEST_ARGS[@]}" > /dev/null 2>&1; then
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
