#!/usr/bin/env bash
# Run the self-tests and property tests that the file-based tools and gate scripts carry.
# Usage: tool-self-tests.sh [--help]
# Each suite prints its own report. A failure prints the suite output and fails the run.
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: tool-self-tests.sh"
    echo "  Run the file-based tool self-tests, property tests, and script fixture suites."
    exit 0
fi
[[ $# -eq 0 ]] || { err "Unknown argument: $1"; exit 1; }

ROOT="$(find_repo_root)"
SCRIPTS="$ROOT/scripts"
cd "$ROOT" || exit 1

SUITES=(
    "perf-gate self-test|dotnet run tools/perf-gate/Program.cs -- self-test"
    "package-align self-test|$SCRIPTS/package-align.sh self-test"
    "candidate-register self-test|$SCRIPTS/candidate-register.sh self-test"
    "comment-scan self-test|dotnet run tools/comment-scan/Program.cs -- self-test"
    "comment-scan prop-test|dotnet run tools/comment-scan/Program.cs -- prop-test"
    "semver-compare self-test|dotnet run tools/semver-compare/Program.cs -- self-test"
    "semver-compare prop-test|dotnet run tools/semver-compare/Program.cs -- prop-test"
    "sweep-sources fixtures|$SCRIPTS/sweep-sources-test.sh"
    "roslyn-band self-test|$SCRIPTS/internal/roslyn-band-check.sh --self-test"
    "loop fixtures|$SCRIPTS/loop-test.sh"
    "readme-audit fixtures|$SCRIPTS/readme-audit-test.sh"
)

failed=0
for suite in "${SUITES[@]}"; do
    name="${suite%%|*}"
    read -r -a cmd <<< "${suite#*|}"
    if out="$("${cmd[@]}" 2>&1)"; then
        ok "$name"
    else
        err "$name"
        printf '%s\n' "$out" | tail -30 >&2
        failed=$((failed + 1))
    fi
done

[[ "$failed" -eq 0 ]]
