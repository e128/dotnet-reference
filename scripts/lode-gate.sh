#!/usr/bin/env bash
# Lode gate: the size guard on changed lode files, the timestamp line, and the lode-map completeness check.
# Usage: lode-gate.sh [--json] [--help]
#
# Fails on a changed lode file above the line limit, a lode file with no
# *Updated:* line, or a lode file that lode/lode-map.md does not reach.
# A style hit and a stale timestamp stay advisory.
source "$(dirname "${BASH_SOURCE[0]}")/lode-lib.sh"

JSON=false
while [[ $# -gt 0 ]]; do
    case "$1" in
        --json) JSON=true ;;
        --help)
            echo "Usage: lode-gate.sh [--json] [--help]"
            echo "  Fail on a changed lode file above $LODE_FILE_LIMIT lines (lode-check.sh --changed),"
            echo "  a lode file without an *Updated:* line, or a lode file missing from lode/lode-map.md."
            echo "  A page that an index page links counts as reached when the map links the index."
            exit 0
            ;;
        *) err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

ROOT="$(find_repo_root)"
cd "$ROOT" || exit 1
FAILS=()

if ! size_out="$(bash scripts/lode-check.sh --changed 2>&1)"; then
    FAILS+=("lode-check.sh --changed failed: $(printf '%s\n' "$size_out" | rg '✗|not found' | head -n 3 | tr '\n' ' ')")
fi

mapfile -t PAGES < <(fd -e md . lode --exclude tmp | sort)

for page in "${PAGES[@]}"; do
    head -n 4 "$page" | rg -q '^\*Updated: ' || FAILS+=("$page: no *Updated:* line in the first four lines")
done

# Resolve "a/b/../c.md" to "a/c.md" without touching the file system.
normalize_path() {
    local part
    local -a out=()
    local IFS=/
    for part in $1; do
        case "$part" in
            "" | .) ;;
            ..) [[ ${#out[@]} -gt 0 ]] && unset 'out[${#out[@]}-1]' ;;
            *) out+=("$part") ;;
        esac
    done
    printf '%s' "${out[*]}"
}

# Walk the links from lode-map.md. Each linked lode page adds its own links,
# so an index page can own the list of its children.
declare -A REACHED=([lode/lode-map.md]=1)
QUEUE=(lode/lode-map.md)
while [[ ${#QUEUE[@]} -gt 0 ]]; do
    page="${QUEUE[0]}"
    QUEUE=("${QUEUE[@]:1}")
    dir="$(dirname "$page")"
    while IFS= read -r target; do
        target="${target%%#*}"
        [[ -z "$target" || "$target" == http* ]] && continue
        resolved="$(normalize_path "$dir/$target")"
        [[ "$resolved" == lode/*.md ]] || continue
        [[ -n "${REACHED[$resolved]:-}" ]] && continue
        REACHED["$resolved"]=1
        [[ -f "$resolved" ]] && QUEUE+=("$resolved")
    done < <(rg -o --no-filename -r '$1' '\]\(([^)[:space:]]+\.md(#[^)]*)?)\)' "$page" 2>/dev/null || true)
done

for page in "${PAGES[@]}"; do
    [[ -n "${REACHED[$page]:-}" ]] || FAILS+=("$page: not reachable from lode/lode-map.md")
done

if [[ "$JSON" == true ]]; then
    status=ok
    [[ ${#FAILS[@]} -gt 0 ]] && status=fail
    printf '{"status":"%s","pages":%d,"failures":%s}\n' "$status" "${#PAGES[@]}" \
        "$(printf '%s\n' ${FAILS[@]+"${FAILS[@]}"} | jq -R 'select(length > 0)' | jq -s -c .)"
elif [[ ${#FAILS[@]} -eq 0 ]]; then
    ok "Lode gate passed (${#PAGES[@]} pages)"
else
    err "Lode gate found ${#FAILS[@]} issue(s):"
    printf '  %s\n' "${FAILS[@]}"
fi

[[ ${#FAILS[@]} -eq 0 ]]
