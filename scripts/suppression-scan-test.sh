#!/usr/bin/env bash
# Test the src/ suppression gate (suppression-scan.sh --check) in throwaway git repositories.
# Usage: suppression-scan-test.sh [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: suppression-scan-test.sh"
    echo "  Run suppression-scan.sh --check against temporary git repositories."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRATCH="$SCRIPTS_DIR/../.opencode/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/suppression-scan-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null

PASSED=0
FAILED=0

run_case() {
    local name="$1" want="$2" source="$3" baseline="${4:-}" work rc=0
    work="$(mktemp -d "$SANDBOX/case.XXXXXX")"
    git init -q "$work"
    mkdir -p "$work/src"
    printf '%s\n' "$source" > "$work/src/A.cs"
    [[ -n "$baseline" ]] && printf '%s\n' "$baseline" > "$work/suppression-baseline.txt"
    (cd "$work" && bash "$SCRIPTS_DIR/suppression-scan.sh" --check > /dev/null 2>&1) || rc=$?
    if [[ "$rc" -eq "$want" ]]; then
        PASSED=$((PASSED + 1))
    else
        FAILED=$((FAILED + 1))
        err "$name (want $want, got $rc)"
    fi
}

run_case "clean file passes" 0 'public sealed class A;'
run_case "attribute fails" 1 '[SuppressMessage("Design", "CA1000", Justification = "x")]
public sealed class A;'
run_case "attribute in a list fails" 1 '[Obsolete, SuppressMessage("Design", "CA1000")]
public sealed class A;'
run_case "assembly attribute fails" 1 '[assembly: SuppressMessage("Design", "CA1000")]'
run_case "pragma fails" 1 '#pragma warning disable CA1000
public sealed class A;'
run_case "doc comment mention passes" 0 '/// <summary>Reports [SuppressMessage(...)] use.</summary>
public sealed class A;'
run_case "baseline entry passes" 0 '#pragma warning disable CA1000
public sealed class A;' $'# header\n1\tsrc/A.cs'
run_case "count above baseline fails" 1 '#pragma warning disable CA1000
#pragma warning disable CA1001
public sealed class A;' $'# header\n1\tsrc/A.cs'

if [[ "$FAILED" -eq 0 ]]; then
    ok "All $PASSED suppression gate cases pass"
    exit 0
fi
err "$FAILED of $((PASSED + FAILED)) suppression gate cases fail"
exit 1
