#!/usr/bin/env bash
# Behavior tests for loop.sh.
# Usage: loop-test.sh [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: loop-test.sh"
    echo "  Run loop.sh against short-lived child processes and temporary files."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRATCH="$SCRIPTS_DIR/../.opencode/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/loop-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT
FAILURES=0
LAST_OUT=""

expect_rc() {
    local desc=$1 want=$2
    shift 2
    local got=0
    LAST_OUT="$("$@" 2>&1)" || got=$?
    if [[ "$got" -ne "$want" ]]; then
        err "FAIL: $desc (want exit $want, got $got)"
        printf '%s\n' "$LAST_OUT" | tail -10 >&2
        FAILURES=$((FAILURES + 1))
    elif [[ -z "$LAST_OUT" && "$want" -eq 0 ]]; then
        err "FAIL: $desc (empty output)"
        FAILURES=$((FAILURES + 1))
    fi
}

expect_contains() {
    local desc=$1 text=$2
    if [[ "$LAST_OUT" != *"$text"* ]]; then
        err "FAIL: $desc (missing '$text')"
        printf '%s\n' "$LAST_OUT" | tail -10 >&2
        FAILURES=$((FAILURES + 1))
    fi
}

expect_json() {
    local desc=$1 expr=$2
    if ! printf '%s\n' "$LAST_OUT" | jq -e "$expr" > /dev/null 2>&1; then
        err "FAIL: $desc (JSON check '$expr')"
        printf '%s\n' "$LAST_OUT" | tail -10 >&2
        FAILURES=$((FAILURES + 1))
    fi
}

# Command mode keeps the old retry contract.
expect_rc "command succeeds" 0 "$SCRIPTS_DIR/loop.sh" --interval 0.1 --timeout 2 -- true
expect_contains "command success message" "Command succeeded"
expect_rc "command times out" 1 "$SCRIPTS_DIR/loop.sh" --interval 0.1 --timeout 1 -- false
expect_contains "command timeout message" "Timeout after 1s"

# PID mode exits immediately for an exited process and blocks for a live one.
bash -c 'exit 0' &
exited_pid=$!
wait "$exited_pid" 2>/dev/null || true
expect_rc "pid already exited" 0 "$SCRIPTS_DIR/loop.sh" --pid "$exited_pid" --interval 0.1 --timeout 2 --json
expect_contains "pid json status" '"status":"ok"'
expect_contains "pid json mode" '"mode":"pid"'
expect_json "pid json is valid" '.status == "ok" and .mode == "pid"'

sleep 0.3 &
live_pid=$!
expect_rc "pid wait exits" 0 "$SCRIPTS_DIR/loop.sh" --pid "$live_pid" --interval 0.1 --timeout 2
expect_contains "pid wait message" "Process $live_pid exited"

sleep 5 &
long_pid=$!
expect_rc "pid wait times out" 1 "$SCRIPTS_DIR/loop.sh" --pid "$long_pid" --interval 0.1 --timeout 1
expect_contains "pid timeout message" "Timeout after 1s"
kill "$long_pid" 2>/dev/null || true
wait "$long_pid" 2>/dev/null || true

# Process mode ignores the script's own argv and the parent shell, which both
# carry the pattern.
marker="loop-test-marker-$$-$RANDOM"
bash -c 'sleep 0.3; :' "$marker" &
marker_pid=$!
expect_rc "process wait exits" 0 "$SCRIPTS_DIR/loop.sh" --process "$marker" --interval 0.1 --timeout 2
expect_contains "process wait message" "exited"
wait "$marker_pid" 2>/dev/null || true

marker2="${marker}-stay"
bash -c 'sleep 5; :' "$marker2" &
marker2_pid=$!
expect_rc "process wait times out" 1 "$SCRIPTS_DIR/loop.sh" --process "$marker2" --interval 0.1 --timeout 1
kill "$marker2_pid" 2>/dev/null || true
wait "$marker2_pid" 2>/dev/null || true

# Log tail is printed after the wait.
printf 'first line\nlast line\n' > "$SANDBOX/task.log"
expect_rc "log tail prints" 0 "$SCRIPTS_DIR/loop.sh" --pid "$exited_pid" --interval 0.1 --timeout 2 --log "$SANDBOX/task.log"
expect_contains "log tail content" "last line"
expect_rc "log tail with json keeps json only" 0 \
    "$SCRIPTS_DIR/loop.sh" --pid "$exited_pid" --interval 0.1 --timeout 2 --log "$SANDBOX/task.log" --json
expect_json "log tail json valid" '.status == "ok"'

# Clean mode still works in a throwaway git repository.
REPO="$SANDBOX/repo"
mkdir -p "$REPO"
git -C "$REPO" init -q
git -C "$REPO" config user.name "Fixture User"
git -C "$REPO" config user.email "fixture@example.com"
printf 'x\n' > "$REPO/tracked.txt"
git -C "$REPO" add tracked.txt
git -C "$REPO" commit -q -m "base"
LAST_OUT="$(cd "$REPO" && "$SCRIPTS_DIR/loop.sh" --until-clean --interval 0.1 --timeout 1 2>&1)" || true
if [[ "$LAST_OUT" != *"Working tree clean"* ]]; then
    err "FAIL: clean tree succeeds"
    FAILURES=$((FAILURES + 1))
fi
printf 'dirty\n' >> "$REPO/tracked.txt"
expect_rc "dirty tree times out" 1 bash -c "cd '$REPO' && '$SCRIPTS_DIR/loop.sh' --until-clean --interval 0.1 --timeout 1"

# Argument validation.
expect_rc "no mode" 1 "$SCRIPTS_DIR/loop.sh" --interval 1
expect_rc "missing pid" 1 "$SCRIPTS_DIR/loop.sh" --pid abc --timeout 1
expect_rc "conflicting modes" 1 "$SCRIPTS_DIR/loop.sh" --until-clean --pid 1
expect_rc "dash process pattern" 1 "$SCRIPTS_DIR/loop.sh" --process -x --timeout 1
expect_rc "unknown flag" 1 "$SCRIPTS_DIR/loop.sh" --nope
expect_rc "help exits clean" 0 "$SCRIPTS_DIR/loop.sh" --help

if [[ "$FAILURES" -gt 0 ]]; then
    err "$FAILURES failure(s)"
    exit 1
fi
ok "loop tests passed"
