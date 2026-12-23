#!/usr/bin/env bash
# Fail on a method body that repeats under a rename in src/ or tests/.
# Usage: clone-scan.sh [--check|--list|--update|--init|--self-test] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
TOOL="$ROOT/tools/clone-scan/Program.cs"
MODE="${1:---check}"

case "$MODE" in
    --check | --list | --update | --init | --self-test) ;;
    --help | -h)
        echo "Usage: clone-scan.sh [--check|--list|--update|--init|--self-test]"
        echo "  --check      Fail on a clone group the baseline does not hold (default)"
        echo "  --list       Print every clone group"
        echo "  --update     Shrink tools/clone-scan/baseline.txt to the groups that remain"
        echo "  --init       Write the first baseline. Refused when one exists"
        echo "  --self-test  Run the seeded detection cases"
        exit 0
        ;;
    *)
        err "Unknown flag: $MODE"
        exit 1
        ;;
esac

exec dotnet run "$TOOL" -- "$MODE" --root "$ROOT"
