#!/usr/bin/env bash
# Verify format, build, tests, and repository gates.
# Usage: check.sh [--all | --ship] [--base REF] [--no-build-test] [--no-format] [--no-reuse] [--json]
# A green run stamps the change-set hash. A later run on the same tree reuses it
# until a file changes, so the ship does not repeat a check that already passed.
# --base REF replaces the default merge base for gate selection and hashing.
# The stamp also holds a code hash that ignores lode/ and plans/, so a Lode edit
# reuses the build, format, dogfood, and test results and reruns the rest.
# A failing gate prints the tail of its output. --json adds the seconds per gate.
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

SCRIPTS="$(dirname "${BASH_SOURCE[0]}")"
MODE=default; NO_BUILD_TEST=false; NO_FORMAT=false; NO_REUSE=false; JSON=false; BASE_REF=""

while [[ $# -gt 0 ]]; do
    case "$1" in
        --all)           MODE=all ;;
        --ship)          MODE=ship ;;
        --base)          BASE_REF="$2"; shift ;;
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
lock_status=0
acquire_dir_lock "$LOCK" || lock_status=$?
case "$lock_status" in
    0) ;;
    1) err "check.sh is already running as pid $DIR_LOCK_OWNER. Wait for it, then retry."; exit 1 ;;
    *) err "check.sh is already running: $LOCK"; exit 1 ;;
esac
trap 'release_dir_lock "$LOCK"' EXIT

# --all is the full superset: every local gate, including the fixture suites
# and the package tests. --ship asks gate-plan.sh which gates the change set
# needs, so a docs change runs no build and a script change runs no analyzer
# gate. CI runs each script directly, so a gate left out of a ship still runs.
ALL_GATES="shell commit-identity integrity comment-scan suppression suppression-test lode frontmatter clone-scan readme-diff prose severity-reason severity-reason-test runtime-matrix lint-yaml roslyn-band ci-category verify-and-ship-test analyzer-release-check-test tdd-track-test gate-plan-test integrity-guard-test ratchet-gates-test tool-self-tests test-affected-test pr-body-test hook-test permission-parity harness-parity fixer-decline fixer-strict fixer-await fixer-await-test coverage-fixtures analyzer-metadata-test dogfood-test renumber-test rule-count-test opencode-mirror codex-mirror analyzer-release package-tests dogfood format build build-release rule-count release-metadata test"
DEFAULT_GATES="shell commit-identity integrity comment-scan suppression suppression-test lode frontmatter clone-scan readme-diff prose severity-reason severity-reason-test runtime-matrix lint-yaml roslyn-band ci-category integrity-guard-test ratchet-gates-test test-affected-test pr-body-test hook-test permission-parity harness-parity fixer-decline fixer-strict fixer-await fixer-await-test coverage-fixtures analyzer-metadata-test dogfood-test renumber-test rule-count-test opencode-mirror codex-mirror analyzer-release format build build-release rule-count release-metadata test"

# Gates whose result depends only on the code hash. Every other gate reads the
# Lode, the plans, or the full tree, so it reruns on any change.
CODE_GATES=" format build build-release dogfood test test+coverage "

case "$MODE" in
    all)  GATES=" $ALL_GATES " ;;
    ship)
        if [[ -n "$BASE_REF" ]]; then
            GATES=" $("$SCRIPTS/internal/gate-plan.sh" --base "$BASE_REF" --list | tr '\n' ' ') "
        else
            GATES=" $("$SCRIPTS/internal/gate-plan.sh" --list | tr '\n' ' ') "
        fi
        ;;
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

base="$(merge_base_or_head "${BASE_REF:-$(default_base_ref)}")"

# The start hashes decide reuse. The stamp takes fresh hashes after the run.
full_hash="$(change_set_hash "$base")"
code_hash="$(code_change_set_hash "$base")"

read_check_stamp "$ROOT"
stamp_gates="$CHECK_STAMP_GATES"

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
CODE_REUSED=" "
if [[ "$NO_REUSE" == false && -n "$CHECK_STAMP_HASH" ]]; then
    if [[ "$CHECK_STAMP_HASH" == "$full_hash" ]]; then
        REUSED=true
        for token in "${REQUESTED_TOKENS[@]}"; do
            if ! stamp_has "$token"; then
                REUSED=false
                break
            fi
        done
    fi
    if [[ "$REUSED" == false ]] && [[ "$CHECK_STAMP_HASH" == "$full_hash" || "$CHECK_STAMP_CODE_HASH" == "$code_hash" ]]; then
        for i in "${!REQUESTED[@]}"; do
            if [[ "$CODE_GATES" == *" ${REQUESTED_TOKENS[$i]} "* ]] && stamp_has "${REQUESTED_TOKENS[$i]}"; then
                CODE_REUSED+="${REQUESTED[$i]} "
            fi
        done
    fi
fi

STOP=false
want() { [[ "$STOP" == false && "$REUSED" == false && "$GATES" == *" $1 "* && "$CODE_REUSED" != *" $1 "* ]]; }

STEPS=()
RESULTS=()
DURATIONS=()
EXIT=0

step_ok() { STEPS+=("$1"); RESULTS+=("ok"); DURATIONS+=("$2"); }
step_fail() { STEPS+=("$1"); RESULTS+=("fail"); DURATIONS+=("$2"); EXIT=1; }

# Run a gate. On failure print the last 30 lines of its output, so the cause
# shows without a second run.
gate_quiet() {
    local name="$1" out start
    shift
    want "$name" || return 0
    start=$SECONDS
    if out="$("$@" 2>&1)"; then
        step_ok "$name" $((SECONDS - start))
    else
        step_fail "$name" $((SECONDS - start))
        err "$name failed. Last 30 lines:"
        printf '%s\n' "$out" | tail -30 >&2
    fi
}

# Run a gate and print all of its output when it fails, because the detail is the report.
gate_loud() {
    local name="$1" out start
    shift
    want "$name" || return 0
    start=$SECONDS
    if out="$("$@" 2>&1)"; then
        step_ok "$name" $((SECONDS - start))
    else
        step_fail "$name" $((SECONDS - start))
        printf '%s\n' "$out" >&2
    fi
}

# A compile error makes most later results noise, so the build runs first and
# a failed build stops the run.
gate_quiet build "$SCRIPTS/build.sh"
if [[ $EXIT -ne 0 ]]; then
    STOP=true
fi

gate_quiet shell "$SCRIPTS/lint-shell.sh"

gate_quiet commit-identity "$SCRIPTS/internal/commit-identity-check.sh"

gate_quiet comment-scan "$SCRIPTS/comment-scan.sh"

gate_loud suppression "$SCRIPTS/suppression-scan.sh" --check
gate_loud suppression-test "$SCRIPTS/suppression-scan-test.sh"
gate_loud lode "$SCRIPTS/lode-gate.sh"
gate_loud frontmatter bash "$ROOT/.claude/hooks/validate-agent-frontmatter" --strict --all
gate_loud clone-scan "$SCRIPTS/clone-scan.sh" --check

gate_quiet readme-diff "$SCRIPTS/readme-table-diff.sh" --analyzer

gate_quiet prose "$SCRIPTS/prose-gate.sh"

gate_quiet severity-reason "$SCRIPTS/internal/severity-reason-check.sh"

gate_quiet severity-reason-test "$SCRIPTS/internal/severity-reason-check.sh" --self-test

gate_quiet runtime-matrix "$SCRIPTS/runtime-matrix.sh"

gate_quiet lint-yaml "$SCRIPTS/lint-yaml.sh"

gate_quiet roslyn-band "$SCRIPTS/internal/roslyn-band-check.sh"

gate_quiet ci-category "$SCRIPTS/internal/ci-category-guard.sh"

# The fixture suites cover the shipping path and the release checkers. Only
# --all runs most of them, because a change outside their subjects (a workflow,
# an SDK pin) can still break them, and CI runs them on every push.
for suite in verify-and-ship-test analyzer-release-check-test tdd-track-test gate-plan-test integrity-guard-test ratchet-gates-test; do
    gate_loud "$suite" bash "$SCRIPTS/$suite.sh"
done

gate_loud tool-self-tests "$SCRIPTS/tool-self-tests.sh"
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

gate_quiet format "$SCRIPTS/format.sh" --check

gate_quiet build-release "$SCRIPTS/build.sh" --configuration Release

gate_loud dogfood "$SCRIPTS/internal/dogfood-check.sh"

gate_loud rule-count "$SCRIPTS/rule-count.sh" --check

gate_quiet release-metadata "$SCRIPTS/internal/analyzer-metadata-check.sh"

# --all and --ship run the CI test run with coverage and its floors, including
# the changed-file branch floors, so a coverage failure stops before push. A
# bare check runs the same full suite without instrumentation for fast feedback.
if [[ "$MODE" == all || "$MODE" == ship ]]; then
    gate_loud test "$SCRIPTS/coverage.sh" --gate-only --base "$base"
else
    gate_loud test "$SCRIPTS/test.sh"
fi

if [[ "$STOP" == true ]]; then
    err "The build failed, so the other gates did not run."
fi

if [[ "$REUSED" == true ]]; then
    for gate in "${REQUESTED[@]}"; do
        STEPS+=("$gate")
        RESULTS+=("reused")
        DURATIONS+=(0)
    done
else
    for gate in $CODE_REUSED; do
        STEPS+=("$gate")
        RESULTS+=("reused")
        DURATIONS+=(0)
    done
    if [[ $EXIT -eq 0 ]]; then
        write_check_stamp "$ROOT" "$(change_set_hash "$base")" "${REQUESTED_TOKENS[*]}" "$(code_change_set_hash "$base")"
    fi
fi

# Ratchet trend: the allowlists that freeze existing debt, against the merge base.
TRENDS=()
for allow in fixer-strict-warnings-allowlist.txt fixer-decline-allowlist.txt non-ci-test-allowlist.txt; do
    if [[ -f "$ROOT/scripts/internal/$allow" ]]; then
        allowlist_ratchet "$ROOT/scripts/internal/$allow" "$base" || true
        TRENDS+=("$RATCHET_TREND")
    fi
done

if [[ "$JSON" == true ]]; then
    printf '{"status":"%s","mode":"%s","steps":{' "$([ $EXIT -eq 0 ] && echo ok || echo fail)" "$MODE"
    for i in "${!STEPS[@]}"; do
        [[ $i -gt 0 ]] && printf ','
        printf '"%s":"%s"' "${STEPS[$i]}" "${RESULTS[$i]}"
    done
    printf '},"seconds":{'
    for i in "${!STEPS[@]}"; do
        [[ $i -gt 0 ]] && printf ','
        printf '"%s":%s' "${STEPS[$i]}" "${DURATIONS[$i]}"
    done
    printf '},"ratchets":%s}\n' "$(printf '%s\n' "${TRENDS[@]+"${TRENDS[@]}"}" | json_lines_array | jq -c .)"
else
    for i in "${!STEPS[@]}"; do
        if [[ "${RESULTS[$i]}" == "ok" ]]; then
            ok "${STEPS[$i]} (${DURATIONS[$i]}s)"
        elif [[ "${RESULTS[$i]}" == "reused" ]]; then
            ok "${STEPS[$i]} (reused)"
        else
            err "${STEPS[$i]} (${DURATIONS[$i]}s)"
        fi
    done
    for trend in "${TRENDS[@]+"${TRENDS[@]}"}"; do
        dim "ratchet $trend"
    done
    echo
    if [[ $EXIT -eq 0 ]]; then
        ok "All checks passed"
    else
        err "Some checks failed"
    fi
fi

exit $EXIT
