#!/usr/bin/env bash
# Poll-until-condition, PID exit, or process exit with timeout.
# Usage: loop.sh [--interval SEC] [--timeout SEC] [--json] [--log FILE] [--tail N]
#                [--until-clean | --until-build | --pid PID | --process PATTERN | COMMAND...]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

SCRIPTS="$(dirname "${BASH_SOURCE[0]}")"
INTERVAL=10; TIMEOUT=300; MODE=""; PID=""; PATTERN=""; CMD=(); LOG=""; TAIL=20; JSON=false

usage() {
    cat <<'USAGE'
Usage: loop.sh [OPTIONS] [MODE]

Modes (choose one):
  --until-clean          Retry until the working tree is clean.
  --until-build          Retry until scripts/build.sh succeeds.
  --pid PID              Wait until PID exits.
  --process PATTERN      Wait until no process matches PATTERN.
  COMMAND...             Retry COMMAND until it succeeds.

Options:
  --interval SEC         Seconds between checks. Default: 10.
  --timeout SEC          Give up after SEC seconds. Default: 300.
  --log FILE             Print the last lines of FILE after the wait ends.
  --tail N               Lines from FILE to print with --log. Default: 20.
  --json                 Print one JSON object on the result.
  --help                 Show this help.
USAGE
}

set_mode() {
    if [[ -n "$MODE" && "$MODE" != "$1" ]]; then
        err "Only one mode is allowed: --until-clean, --until-build, --pid, --process, or COMMAND"
        exit 1
    fi
    MODE="$1"
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --interval)    INTERVAL="${2:-}"; shift ;;
        --timeout)     TIMEOUT="${2:-}"; shift ;;
        --until-clean) set_mode clean ;;
        --until-build) set_mode build ;;
        --pid)         set_mode pid; PID="${2:-}"; shift ;;
        --process)     set_mode process; PATTERN="${2:-}"; shift ;;
        --log)         LOG="${2:-}"; shift ;;
        --tail)        TAIL="${2:-}"; shift ;;
        --json)        JSON=true ;;
        --)            shift
                       while [[ $# -gt 0 ]]; do set_mode command; CMD+=("$1"); shift; done
                       break ;;
        --help|-h)     usage; exit 0 ;;
        -*)            err "Unknown flag: $1"; exit 1 ;;
        *)             set_mode command; CMD+=("$1") ;;
    esac
    shift
done

[[ -n "$MODE" ]] || { err "No condition or command specified"; exit 1; }
[[ "$INTERVAL" =~ ^[0-9]+([.][0-9]+)?$ ]] || { err "--interval must be a positive number"; exit 1; }
[[ "$TIMEOUT" =~ ^[0-9]+$ ]] || { err "--timeout must be a whole number of seconds"; exit 1; }
[[ "$TAIL" =~ ^[0-9]+$ ]] || { err "--tail must be a whole number"; exit 1; }
case "$MODE" in
    pid)
        [[ "$PID" =~ ^[0-9]+$ ]] || { err "--pid requires a numeric PID"; exit 1; }
        ;;
    process)
        [[ -n "$PATTERN" ]] || { err "--process requires a pattern"; exit 1; }
        [[ "$PATTERN" != -* ]] || { err "--process pattern must not start with '-'"; exit 1; }
        command -v pgrep > /dev/null 2>&1 || { err "pgrep is required for --process"; exit 1; }
        ;;
    command)
        [[ ${#CMD[@]} -gt 0 ]] || { err "No condition or command specified"; exit 1; }
        ;;
esac

# A process pattern appears in the argv of this script and its parent shell.
# Exclude both, and every ancestor, so the wait cannot match itself.
ANCESTORS=" $$ "
if [[ "$MODE" == "process" ]]; then
    ancestor=$$
    while [[ -n "$ancestor" && "$ancestor" != "0" && "$ancestor" != "1" ]]; do
        parent_raw="$(ps -o ppid= -p "$ancestor" 2>/dev/null || true)"
        read -r ancestor _ <<< "$parent_raw" || ancestor=""
        [[ -n "$ancestor" ]] && ANCESTORS+="$ancestor "
    done
fi

process_running() {
    local pid
    while IFS= read -r pid; do
        [[ -z "$pid" ]] && continue
        case "$ANCESTORS" in
            *" $pid "*) continue ;;
        esac
        return 0
    done < <(pgrep -f "$PATTERN" 2>/dev/null || true)
    return 1
}

emit_log() {
    [[ -n "$LOG" ]] || return 0
    if [[ ! -f "$LOG" ]]; then
        warn "Log file not found: $LOG"
        return 0
    fi
    tail -n "$TAIL" "$LOG"
}

finish_ok() {
    local message=$1 elapsed=$((SECONDS - START))
    if [[ "$JSON" == true ]]; then
        json_object status=ok mode="$MODE" attempts="$ATTEMPTS" elapsed="$elapsed"
    else
        ok "$message"
        emit_log
    fi
    exit 0
}

finish_timeout() {
    local message=$1 elapsed=$((SECONDS - START))
    if [[ "$JSON" == true ]]; then
        json_object status=timeout mode="$MODE" attempts="$ATTEMPTS" elapsed="$elapsed"
    else
        err "$message"
        emit_log
    fi
    exit 1
}

START=$SECONDS
ATTEMPTS=0

while true; do
    ELAPSED=$((SECONDS - START))
    if [[ $ELAPSED -ge $TIMEOUT ]]; then
        finish_timeout "Timeout after ${TIMEOUT}s ($ATTEMPTS attempts)"
    fi

    ATTEMPTS=$((ATTEMPTS + 1))

    case "$MODE" in
        clean)
            if [[ -z "$(git status --porcelain 2>/dev/null)" ]]; then
                finish_ok "Working tree clean (attempt $ATTEMPTS)"
            fi
            [[ "$JSON" == true ]] || dim "Attempt $ATTEMPTS: working tree not clean, retrying in ${INTERVAL}s..."
            ;;
        build)
            if "$SCRIPTS/build.sh" > /dev/null 2>&1; then
                finish_ok "Build passed (attempt $ATTEMPTS)"
            fi
            [[ "$JSON" == true ]] || dim "Attempt $ATTEMPTS: build failed, retrying in ${INTERVAL}s..."
            ;;
        command)
            if "${CMD[@]}" > /dev/null 2>&1; then
                finish_ok "Command succeeded (attempt $ATTEMPTS)"
            fi
            [[ "$JSON" == true ]] || dim "Attempt $ATTEMPTS: command failed, retrying in ${INTERVAL}s..."
            ;;
        pid)
            if ! kill -0 "$PID" 2>/dev/null; then
                finish_ok "Process $PID exited (attempt $ATTEMPTS)"
            fi
            [[ "$JSON" == true ]] || dim "Attempt $ATTEMPTS: process $PID is running, retrying in ${INTERVAL}s..."
            ;;
        process)
            if ! process_running; then
                finish_ok "Process matching '$PATTERN' exited (attempt $ATTEMPTS)"
            fi
            [[ "$JSON" == true ]] || dim "Attempt $ATTEMPTS: pattern is running, retrying in ${INTERVAL}s..."
            ;;
    esac

    sleep "$INTERVAL"
done
