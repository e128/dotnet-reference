#!/usr/bin/env bash
# Run the test classes affected by a change set.
# Usage: test-affected.sh [--base REF | --staged] [--paths a,b] [--strict] [--json] [--dry-run] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)" || exit 2
TOOL="$ROOT/tools/test-affected/Program.cs"

if [[ ! -f "$TOOL" ]]; then
    err "Missing tool: $TOOL"
    exit 1
fi

JSON=false
DRY_RUN=false
SELF_TEST=false
HELP=false
for arg in "$@"; do
    case "$arg" in
        --json) JSON=true ;;
        --dry-run) DRY_RUN=true ;;
        --self-test) SELF_TEST=true ;;
        --help | -h) HELP=true ;;
    esac
done

if [[ "$JSON" == true || "$DRY_RUN" == true || "$SELF_TEST" == true || "$HELP" == true ]]; then
    exec dotnet run "$TOOL" -- "$@"
fi

classes="$(dotnet run "$TOOL" -- "$@" --list)" || exit $?
if [[ -z "$classes" ]]; then
    ok "No test classes affected"
    exit 0
fi
if [[ "$classes" == *"--all"* ]]; then
    exec "$ROOT/scripts/test.sh" --all
fi

# shellcheck disable=SC2086
exec "$ROOT/scripts/test.sh" $classes
