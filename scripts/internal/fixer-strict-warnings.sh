#!/usr/bin/env bash
# Require CodeFixTestRunner.StrictWarnings on every new fixer test file.
# Usage: fixer-strict-warnings.sh [--json]
#
# StrictWarnings validates compiler warnings and cross-rule residuals on the
# fixed text. A file runs a fixer when it calls CodeFixTestRunner.RunAsync or
# RunKeepDiagnosticAsync, whatever its name. The allowlist freezes the files
# that predate the option. Remove an entry when its fixtures become
# warning-clean. The allowlist is a ratchet: its entry count may not rise
# against the merge base (allowlist_ratchet in lib.sh).
# Fixtures: scripts/ratchet-gates-test.sh.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
ALLOW="$ROOT/scripts/internal/fixer-strict-warnings-allowlist.txt"
JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --json) JSON=true ;;
        -*) err "Unknown flag: $1"; exit 1 ;;
        *) err "Unexpected argument: $1"; exit 1 ;;
    esac
    shift
done

if [[ ! -f "$ALLOW" ]]; then
    err "Missing allowlist: $ALLOW"
    exit 1
fi

declare -A allowed=()
while IFS= read -r entry; do
    allowed["$entry"]=1
done < <(read_allowlist "$ALLOW")

missing=()
while IFS= read -r file; do
    relative=${file#"$ROOT/"}
    [[ "$relative" == */CodeFixTestRunner.cs ]] && continue
    if [[ -z "${allowed[$relative]:-}" ]] && ! rg -q 'StrictWarnings' "$file"; then
        missing+=("$relative")
    fi
done < <(rg -l 'CodeFixTestRunner\.(RunAsync|RunKeepDiagnosticAsync)\b' "$ROOT/tests" --glob '*.cs' 2>/dev/null | sort)

stale=()
for entry in "${!allowed[@]}"; do
    full="$ROOT/$entry"
    if [[ ! -f "$full" ]]; then
        stale+=("$entry")
    elif rg -q 'StrictWarnings' "$full"; then
        stale+=("$entry")
    fi
done

ratchet_ok=true
allowlist_ratchet "$ALLOW" || ratchet_ok=false

passed=false
[[ ${#missing[@]} -eq 0 && ${#stale[@]} -eq 0 && "$ratchet_ok" == true ]] && passed=true

if [[ "$JSON" == true ]]; then
    printf '{"status":"%s","missing":%s,"stale":%s,"ratchet":"%s"}\n' \
        "$([[ "$passed" == true ]] && echo ok || echo fail)" \
        "$(printf '%s\n' "${missing[@]+"${missing[@]}"}" | json_lines_array)" \
        "$(printf '%s\n' "${stale[@]+"${stale[@]}"}" | json_lines_array)" \
        "$RATCHET_TREND"
else
    if [[ ${#missing[@]} -gt 0 ]]; then
        err "Fixer tests without StrictWarnings and without an allowlist entry:"
        printf '%s\n' "${missing[@]}" | sort
    fi
    if [[ ${#stale[@]} -gt 0 ]]; then
        err "Allowlist entries that are gone or already strict:"
        printf '%s\n' "${stale[@]}" | sort
    fi
    if [[ "$ratchet_ok" == false ]]; then
        err "The allowlist grew: $RATCHET_TREND"
        err "Make the new test strict instead. A maintainer-approved exception adds"
        err "'# ratchet-approved: COUNT REASON' to the allowlist."
    fi
    if [[ "$passed" == true ]]; then
        ok "Every unlisted fixer test uses StrictWarnings ($RATCHET_TREND)"
    fi
fi

[[ "$passed" == true ]]
