#!/usr/bin/env bash
# Verify format, build, tests, and repository gates.
# Usage: check.sh [--all | --ship] [--no-build-test] [--no-format] [--no-reuse] [--json]
# A green run stamps the change-set hash. A later run on the same tree reuses it
# until a file changes, so the ship does not repeat a check that already passed.
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

SCRIPTS="$(dirname "${BASH_SOURCE[0]}")"
MODE=default; NO_BUILD_TEST=false; NO_FORMAT=false; NO_REUSE=false; JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --all)           MODE=all ;;
        --ship)          MODE=ship ;;
        --no-build-test) NO_BUILD_TEST=true ;;
        --no-format)     NO_FORMAT=true ;;
        --no-reuse)      NO_REUSE=true ;;
        --json)          JSON=true ;;
        *)               err "Unknown flag: $1"; exit 1 ;;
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

# --all is the full superset: every local gate, including the fixture suites
# and the package tests. --ship asks gate-plan.sh which gates the change set
# needs, so a docs change runs no build and a script change runs no analyzer
# gate. CI runs each script directly, so a gate left out of a ship still runs.
ALL_GATES="shell commit-identity integrity comment-scan readme-diff prose severity-reason severity-reason-test runtime-matrix lint-yaml verify-and-ship-test analyzer-release-check-test tdd-track-test gate-plan-test integrity-guard-test test-affected-test pr-body-test hook-test permission-parity harness-parity fixer-decline fixer-strict fixer-await fixer-await-test coverage-fixtures analyzer-metadata-test dogfood-test renumber-test rule-count-test opencode-mirror codex-mirror analyzer-release package-tests dogfood format build build-release rule-count release-metadata test"
DEFAULT_GATES="shell commit-identity integrity comment-scan readme-diff prose severity-reason severity-reason-test runtime-matrix lint-yaml integrity-guard-test test-affected-test pr-body-test hook-test permission-parity harness-parity fixer-decline fixer-strict fixer-await fixer-await-test coverage-fixtures analyzer-metadata-test dogfood-test renumber-test rule-count-test opencode-mirror codex-mirror analyzer-release format build build-release rule-count release-metadata test"

case "$MODE" in
    all)  GATES=" $ALL_GATES " ;;
    ship) GATES=" $("$SCRIPTS/internal/gate-plan.sh" --list | tr '\n' ' ') " ;;
    *)    GATES=" $DEFAULT_GATES " ;;
esac

if [[ "$NO_FORMAT" == true ]]; then
    GATES="${GATES/ format / }"
fi
if [[ "$NO_BUILD_TEST" == true ]]; then
    for gate in build build-release test; do
        GATES="${GATES/ "$gate" / }"
    done
fi

base="$(git -C "$ROOT" merge-base origin/main HEAD 2> /dev/null || git -C "$ROOT" rev-parse HEAD)"
STAMP="$ROOT/.claude/tmp/check-pass"

stamp_hash=""
stamp_gates=""
if [[ -f "$STAMP" ]]; then
    while read -r key value; do
        case "$key" in
            hash) stamp_hash="$value" ;;
            gates) stamp_gates=" $value " ;;
        esac
    done < "$STAMP"
fi

stamp_has() {
    [[ "$stamp_gates" == *" $1 "* ]] && return 0
    [[ "$1" == test && "$stamp_gates" == *" test+coverage "* ]]
}

read -r -a REQUESTED <<< "$GATES"
REQUESTED_TOKENS=()
for gate in "${REQUESTED[@]}"; do
    if [[ "$MODE" == all && "$gate" == test ]]; then
        REQUESTED_TOKENS+=("test+coverage")
    else
        REQUESTED_TOKENS+=("$gate")
    fi
done

REUSED=false
if [[ "$NO_REUSE" == false && -n "$stamp_hash" ]] && [[ "$stamp_hash" == "$(change_set_hash "$base")" ]]; then
    REUSED=true
    for token in "${REQUESTED_TOKENS[@]}"; do
        if ! stamp_has "$token"; then
            REUSED=false
            break
        fi
    done
fi

want() { [[ "$REUSED" == false && "$GATES" == *" $1 "* ]]; }

STEPS=()
RESULTS=()
EXIT=0

step_ok() { STEPS+=("$1"); RESULTS+=("ok"); }
step_fail() { STEPS+=("$1"); RESULTS+=("fail"); EXIT=1; }

# Run a gate and discard its output. The gate reports its own failure.
gate_quiet() {
    local name="$1"
    shift
    want "$name" || return 0
    if "$@" > /dev/null 2>&1; then step_ok "$name"; else step_fail "$name"; fi
}

# Run a gate and print its output when it fails, because the detail is the report.
gate_loud() {
    local name="$1"
    shift
    want "$name" || return 0
    local out
    if out="$("$@" 2>&1)"; then
        step_ok "$name"
    else
        step_fail "$name"
        printf '%s\n' "$out" >&2
    fi
}

gate_quiet shell "$SCRIPTS/lint-shell.sh"

gate_quiet commit-identity "$SCRIPTS/internal/commit-identity-check.sh"

gate_quiet comment-scan "$SCRIPTS/comment-scan.sh"

gate_quiet readme-diff "$SCRIPTS/readme-table-diff.sh" --analyzer

gate_quiet prose "$SCRIPTS/prose-gate.sh" --max-lines 530

gate_quiet severity-reason "$SCRIPTS/internal/severity-reason-check.sh"

gate_quiet severity-reason-test "$SCRIPTS/internal/severity-reason-check.sh" --self-test

gate_quiet runtime-matrix "$SCRIPTS/runtime-matrix.sh"

gate_quiet lint-yaml "$SCRIPTS/lint-yaml.sh"

# The fixture suites cover the shipping path and the release checkers. Only
# --all runs them, because a change outside their subjects (a workflow, an SDK
# pin) can still break them, and CI runs them on every push.
for suite in verify-and-ship-test analyzer-release-check-test tdd-track-test gate-plan-test integrity-guard-test; do
    gate_loud "$suite" bash "$SCRIPTS/$suite.sh"
done

gate_loud test-affected-test "$SCRIPTS/test-affected.sh" --self-test
gate_loud pr-body-test "$SCRIPTS/pr-body.sh" --self-test

gate_quiet hook-test "$SCRIPTS/hook-test.sh"

gate_quiet permission-parity "$SCRIPTS/permission-parity.sh"

gate_quiet harness-parity "$SCRIPTS/harness-parity.sh"

gate_quiet fixer-decline "$SCRIPTS/internal/fixer-decline-coverage.sh"

gate_quiet fixer-strict "$SCRIPTS/internal/fixer-strict-warnings.sh"

gate_quiet fixer-await "$SCRIPTS/internal/fixer-await-guard.sh"

gate_quiet fixer-await-test "$SCRIPTS/internal/fixer-await-guard.sh" --self-test

gate_quiet coverage-fixtures "$SCRIPTS/coverage-areas.sh" --self-test

gate_quiet analyzer-metadata-test "$SCRIPTS/internal/analyzer-metadata-check.sh" --self-test

gate_quiet dogfood-test "$SCRIPTS/internal/dogfood-check.sh" --self-test

gate_quiet renumber-test "$SCRIPTS/internal/renumber-rule.sh" --self-test

gate_quiet rule-count-test "$SCRIPTS/rule-count.sh" --self-test

gate_quiet opencode-mirror "$SCRIPTS/internal/opencode-agents.sh" check

gate_quiet codex-mirror "$SCRIPTS/internal/codex-agents.sh" check

gate_loud integrity "$SCRIPTS/internal/integrity-guard.sh" --base "$base"

gate_quiet analyzer-release "$SCRIPTS/internal/analyzer-release-check.sh" --base "$base"

gate_quiet package-tests "$SCRIPTS/analyzer-package-test.sh"

if want format; then
    gate_quiet format "$SCRIPTS/format.sh" --check
fi

gate_quiet build "$SCRIPTS/build.sh"

gate_quiet build-release "$SCRIPTS/build.sh" --configuration Release

gate_loud dogfood "$SCRIPTS/internal/dogfood-check.sh"

gate_loud rule-count "$SCRIPTS/rule-count.sh" --check

gate_quiet release-metadata "$SCRIPTS/internal/analyzer-metadata-check.sh"

# --all runs the CI test run with coverage and its floors. --ship and a bare
# check run the same full suite without instrumentation, so a green check is
# reusable by the ship. CI still gates on the coverage floors.
if want test; then
    if [[ "$MODE" == all ]]; then
        gate_loud test "$SCRIPTS/coverage.sh" --gate-only
    else
        gate_loud test "$SCRIPTS/test.sh"
    fi
fi

if [[ "$REUSED" == true ]]; then
    for gate in "${REQUESTED[@]}"; do
        STEPS+=("$gate")
        RESULTS+=("reused")
    done
elif [[ $EXIT -eq 0 ]]; then
    stamp_tmp="$STAMP.$$"
    {
        printf 'hash %s\n' "$(change_set_hash "$base")"
        printf 'gates %s\n' "${REQUESTED_TOKENS[*]}"
    } > "$stamp_tmp" && mv "$stamp_tmp" "$STAMP"
fi

if [[ "$JSON" == true ]]; then
    printf '{"status":"%s","mode":"%s","steps":{' "$([ $EXIT -eq 0 ] && echo ok || echo fail)" "$MODE"
    for i in "${!STEPS[@]}"; do
        [[ $i -gt 0 ]] && printf ','
        printf '"%s":"%s"' "${STEPS[$i]}" "${RESULTS[$i]}"
    done
    printf '}}\n'
else
    for i in "${!STEPS[@]}"; do
        if [[ "${RESULTS[$i]}" == "ok" ]]; then
            ok "${STEPS[$i]}"
        elif [[ "${RESULTS[$i]}" == "reused" ]]; then
            ok "${STEPS[$i]} (reused)"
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
