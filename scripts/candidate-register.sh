#!/usr/bin/env bash
# Search or append rows in the analyzer candidate register.
# Usage: candidate-register.sh search <terms...> | add ... | self-test
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
TOOL="$ROOT/tools/candidate-register/Program.cs"
if [[ ! -f "$TOOL" ]]; then
    err "Missing tool: $TOOL"
    exit 1
fi

exec dotnet run "$TOOL" -- "$@"
