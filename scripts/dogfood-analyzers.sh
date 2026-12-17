#!/usr/bin/env bash
# Stage the last published analyzer package so the analyzer projects analyze themselves.
# Usage: dogfood-analyzers.sh [--version VERSION] [--local]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
TOOL="$ROOT/tools/dogfood-analyzers/Program.cs"
VERSION=""
LOCAL=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --local) LOCAL=true ;;
        --version)
            VERSION="$2"
            shift
            ;;
        -*) err "Unknown flag: $1"; exit 1 ;;
        *)  err "dogfood-analyzers.sh takes no positional arguments"; exit 1 ;;
    esac
    shift
done

if [[ ! -f "$TOOL" ]]; then
    err "Missing tool: $TOOL"
    exit 1
fi

if [[ "$LOCAL" == true ]]; then
    exec dotnet run "$TOOL" -- --local
fi

if [[ -n "$VERSION" ]]; then
    exec dotnet run "$TOOL" -- --version "$VERSION"
fi

exec dotnet run "$TOOL" --
