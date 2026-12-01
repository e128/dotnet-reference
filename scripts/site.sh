#!/usr/bin/env bash
# Build and check the E128.Analyzers documentation site.
# Usage: site.sh build [--dry-run] | check | --help
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
NU="${NU:-nu}"

usage() {
    cat <<'EOF'
Usage: site.sh <command> [--help]

Commands:
  build [--dry-run]   Generate content and render site/out
  check               Validate the rendered pages against the payload contract
  --help              Show this message

The site reads the dracula-tufte payload from DRACULA_TUFTE_ROOT when set,
otherwise from ~/repos/e128/dracula-tufte. Nushell 0.117.0 or later is required.
EOF
}

if ! command -v "$NU" >/dev/null 2>&1; then
    err "Nushell is required but not installed: $NU"
    exit 1
fi

COMMAND="${1:-}"
shift 2>/dev/null || true

case "$COMMAND" in
    build)
        exec "$NU" "$ROOT/scripts/site/build.nu" "$@"
        ;;
    check)
        "$NU" "$ROOT/scripts/site/render-test.nu" || exit 1
        "$NU" "$ROOT/scripts/site/payload-check.nu" || exit 1
        "$NU" "$ROOT/scripts/site/markup-check.nu" --all || exit 1
        "$NU" "$ROOT/scripts/site/link-check.nu" || exit 1
        ok "Site checks passed"
        ;;
    --help | -h | "")
        usage
        ;;
    *)
        err "Unknown command: $COMMAND"
        usage
        exit 1
        ;;
esac
