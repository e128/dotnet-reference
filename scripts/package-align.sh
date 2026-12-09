#!/usr/bin/env bash
# Check and align .NET package train version drift in Directory.Packages.props.
# Usage: package-align.sh <check|fix> [--json] [--dry-run] [TARGET...]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
TOOL="$ROOT/tools/package-align/Program.cs"

if [[ ! -f "$TOOL" ]]; then
    err "Missing tool: $TOOL"
    exit 1
fi

if [[ $# -eq 0 ]]; then
    set -- check
fi

HAS_TARGET=false
for argument in "$@"; do
    case "$argument" in
        check|fix|self-test) ;;
        -*) ;;
        *) HAS_TARGET=true ;;
    esac
done

if [[ "$HAS_TARGET" == false && ("$1" == "check" || "$1" == "fix") ]]; then
    exec dotnet run "$TOOL" -- "$@" "$ROOT"
fi

exec dotnet run "$TOOL" -- "$@"
