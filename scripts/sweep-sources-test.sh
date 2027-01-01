#!/usr/bin/env bash
# Behavior tests for sweep-sources.sh.
# Usage: sweep-sources-test.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRATCH="$SCRIPTS_DIR/../.opencode/tmp/sweep-sources-test"
mkdir -p "$SCRATCH"
LEDGER="$SCRATCH/reviewed-sources.md"
HEADER=$'|URL|Title|Author|Published|Status|\n|---|---|---|---|---|'
FAILURES=0

run() { SWEEP_DIR="$SCRATCH" "$SCRIPTS_DIR/sweep-sources.sh" "$@"; }

expect_status() {
    local desc="$1" want="$2"
    shift 2
    local got=0
    run "$@" >/dev/null 2>&1 || got=$?
    if [[ "$got" -ne "$want" ]]; then
        err "FAIL: $desc (want exit $want, got $got)"
        FAILURES=$((FAILURES + 1))
    fi
}

write_ledger() { printf '%s\n%s\n' "$HEADER" "$1" >"$LEDGER"; }

write_ledger '|https://example.com/a|Title|Author|2026-01-01|read|'
expect_status "canonical row passes" 0 check
expect_status "lookup ignores scheme, www, case, query, fragment, and slash" 1 seen 'HTTP://WWW.Example.COM/a/?x=1#top'
expect_status "lookup reports a new page" 0 seen https://example.com/b
expect_status "lookup keeps path case" 0 seen https://example.com/A

write_ledger $'|https://example.com/a|Title|Author|2026-01-01|read|\n|https://example.com/a|Again|Author|2026-01-01|read|'
expect_status "duplicate row fails" 2 check

write_ledger '|https://www.example.com/a/|Title|Author|2026-01-01|read|'
expect_status "non-canonical row fails" 2 check

write_ledger '|https://example.com/a|Title|Author|2026-01-01|maybe|'
expect_status "unknown status fails" 2 check

write_ledger '|https://example.com/a|Title|Author|2026-01-01|read|'
expect_status "unknown command fails" 2 nope
expect_status "seen without a URL fails" 2 seen

if [[ "$FAILURES" -gt 0 ]]; then
    err "$FAILURES failure(s)"
    exit 1
fi
ok "sweep-sources tests passed"
