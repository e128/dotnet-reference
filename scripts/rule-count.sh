#!/usr/bin/env bash
# Analyzer rule counts per package: the effective error severity of every rule.
# Usage: rule-count.sh [--json] [--write] [--check] [--release] [--self-test] [--help]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
TOOL="$ROOT/tools/analyzer-rule-count/Program.cs"

if [[ ! -f "$TOOL" ]]; then
    err "Missing tool: $TOOL"
    exit 1
fi

if [[ "${1:-}" == "--self-test" ]]; then
    exec dotnet run "$TOOL" -- "$@"
fi

TIMESTAMP="$(bash "$ROOT/scripts/ts.sh")"

exec dotnet run "$TOOL" -- --root "$ROOT" --timestamp "$TIMESTAMP" "$@"
