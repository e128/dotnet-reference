#!/usr/bin/env bash
# Write the pull request body skeleton and the changed-file inventory.
# Usage: pr-body.sh [--base REF] [--output PATH] [--json] [--self-test] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)" || exit 2
TOOL="$ROOT/tools/pr-body/Program.cs"

if [[ ! -f "$TOOL" ]]; then
    err "Missing tool: $TOOL"
    exit 1
fi

exec dotnet run "$TOOL" -- "$@"
