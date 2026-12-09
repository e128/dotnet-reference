#!/usr/bin/env bash
# Require CodeFixTestRunner.StrictWarnings on every new fixer test file.
# Usage: fixer-strict-warnings.sh [--json]
#
# StrictWarnings validates compiler warnings and cross-rule residuals on the
# fixed text. The allowlist freezes the files that predate the option. Remove
# an entry when its fixtures become warning-clean.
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
    [[ -z "$entry" || "$entry" == \#* ]] && continue
    allowed["$entry"]=1
done < "$ALLOW"

missing=()
while IFS= read -r file; do
    relative=${file#"$ROOT/"}
    if [[ -z "${allowed[$relative]:-}" ]] && rg -q 'CodeFixTestRunner\.' "$file"; then
        missing+=("$relative")
    fi
done < <(rg --files-without-match 'StrictWarnings' "$ROOT/tests" --glob '*CodeFix*.cs' | sort)

stale=()
for entry in "${!allowed[@]}"; do
    full="$ROOT/$entry"
    if [[ ! -f "$full" ]]; then
        stale+=("$entry")
    elif rg -q 'StrictWarnings' "$full"; then
        stale+=("$entry")
    fi
done

if [[ "$JSON" == true ]]; then
    to_json() {
        printf '%s\n' "$@" | jq -R -s 'split("\n") | map(select(length > 0))'
    }
    printf '{"status":"%s","missing":%s,"stale":%s}\n' \
        "$([[ ${#missing[@]} -eq 0 && ${#stale[@]} -eq 0 ]] && echo ok || echo fail)" \
        "$(to_json "${missing[@]+"${missing[@]}"}")" \
        "$(to_json "${stale[@]+"${stale[@]}"}")"
else
    if [[ ${#missing[@]} -gt 0 ]]; then
        err "Fixer tests without StrictWarnings and without an allowlist entry:"
        printf '%s\n' "${missing[@]}" | sort
    fi
    if [[ ${#stale[@]} -gt 0 ]]; then
        err "Allowlist entries that are gone or already strict:"
        printf '%s\n' "${stale[@]}" | sort
    fi
    if [[ ${#missing[@]} -eq 0 && ${#stale[@]} -eq 0 ]]; then
        ok "Every unlisted fixer test uses StrictWarnings"
    fi
fi

[[ ${#missing[@]} -eq 0 && ${#stale[@]} -eq 0 ]]
