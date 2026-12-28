#!/usr/bin/env bash
# Root analyzer policy counts per package.
# Usage: rule-count.sh [--json] [--check] [--release] [--self-test] [--help]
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

exec dotnet run "$TOOL" -- --root "$ROOT" "$@"
