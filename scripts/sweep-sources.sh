#!/usr/bin/env bash
# Check reviewed source URLs, look up pages, or list reviewed hosts.
# Usage: sweep-sources.sh [check|seen URL...|hosts]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
LEDGER="${SWEEP_DIR:-$ROOT/lode/dotnet/analyzer-candidates}/reviewed-sources.md"

normalize() {
    local target="$1" authority path
    [[ "$target" =~ ^[Hh][Tt][Tt][Pp][Ss]?://([^/?#]+)([/?#][^[:space:]\|]*)?$ ]] || return 1
    authority="${BASH_REMATCH[1],,}"
    path="${BASH_REMATCH[2]}"
    [[ "$authority" =~ ^[a-z0-9][a-z0-9.-]*(:[0-9]+)?$ ]] || return 1
    path="${path%%[?#]*}"
    while [[ "$path" == */ ]]; do path="${path%/}"; done
    printf 'https://%s%s\n' "${authority#www.}" "$path"
}

SUBCOMMAND="${1:-check}"
[[ $# -eq 0 ]] || shift
case "$SUBCOMMAND" in
    check|hosts) [[ $# -eq 0 ]] || { err "'${SUBCOMMAND}' takes no arguments."; exit 2; } ;;
    seen) [[ $# -gt 0 ]] || { err "Usage: sweep-sources.sh seen URL..."; exit 2; } ;;
    *) err "Unknown command: $SUBCOMMAND. Use check, seen, or hosts."; exit 2 ;;
esac

[[ -r "$LEDGER" ]] || { err "Cannot read the reviewed sources ledger."; exit 2; }

declare -A first=() statuses=()
number=0
invalid=0
while IFS= read -r line || [[ -n "$line" ]]; do
    number=$((number + 1))
    case "$line" in
        '|URL|'*|'|---|'*) continue ;;
        '|'*) ;;
        *) continue ;;
    esac
    IFS='|' read -r _ url title author published status rest <<<"$line"
    if ! canonical="$(normalize "$url")"; then
        err "Invalid URL on ledger line $number: $url"
        invalid=1
        continue
    fi
    if [[ "$canonical" != "$url" ]]; then
        err "Use $canonical on ledger line $number."
        invalid=1
    fi
    if [[ -n "${first[$canonical]:-}" ]]; then
        err "Duplicate URL on ledger lines ${first[$canonical]} and $number: $canonical"
        invalid=1
    else
        first[$canonical]="$number"
        statuses[$canonical]="$status"
    fi
    case "$status" in
        read|unreachable|unverified) ;;
        *) err "Invalid status on ledger line $number: $status"; invalid=1 ;;
    esac
    if [[ "$line" != *'|'*'|'*'|'*'|'*'|'*'|'* || -z "$title" || -z "$author" || -z "$published" || ( -n "$rest" && "$rest" != ' <!-- '* ) ]]; then
        err "Invalid source row on ledger line $number."
        invalid=1
    fi
done <"$LEDGER"

[[ "$invalid" -eq 0 ]] || exit 2
[[ "${#first[@]}" -gt 0 ]] || { err "The ledger has no sources."; exit 2; }

case "$SUBCOMMAND" in
    check) ok "Ledger clean: ${#first[@]} unique normalized URLs" ;;
    seen)
        found=0
        for url in "$@"; do
            canonical="$(normalize "$url")" || { err "Invalid URL: $url"; exit 2; }
            status="${statuses[$canonical]:-}"
            if [[ -n "$status" ]]; then
                printf 'seen\t%s\t%s\n' "$status" "$canonical"
                found=1
            else
                printf 'new\t\t%s\n' "$canonical"
            fi
        done
        exit "$found"
        ;;
    hosts)
        for url in "${!first[@]}"; do
            host="${url#https://}"
            printf '%s\n' "${host%%[/:]*}"
        done | LC_ALL=C sort | uniq -c | LC_ALL=C sort -rn
        ;;
esac
