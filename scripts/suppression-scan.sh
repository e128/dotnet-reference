#!/usr/bin/env bash
# Scan src + tests for analyzer suppressions (#pragma warning disable, [SuppressMessage]).
# Usage: suppression-scan.sh [--json] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

JSON=false
CHECK=false
INIT=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --json) JSON=true ;;
        --check) CHECK=true ;;
        --init) INIT=true ;;
        --help)
            echo "Usage: suppression-scan.sh [--check | --init] [--json] [--help]"
            echo "  Scans src/ and tests/ for analyzer suppressions and emits file:line:rule records."
            echo "  Detects '#pragma warning disable' directives and [SuppressMessage(...)] attributes."
            echo "  --check  Fail when a src/ file holds more suppressions than suppression-baseline.txt allows"
            echo "  --init   Write the current src/ counts to suppression-baseline.txt"
            echo "  --json   Structured JSON output"
            echo "  A raised baseline count needs maintainer approval. The integrity guard enforces it."
            exit 0
            ;;
        *) err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

ROOT="$(find_repo_root)"
BASELINE="$ROOT/suppression-baseline.txt"

# The src/ gate counts every pragma directive and every SuppressMessage use
# outside a // comment line, so an attribute list or an assembly attribute
# cannot hide one.
if [[ "$CHECK" == true || "$INIT" == true ]]; then
    declare -A COUNTS=()
    while IFS= read -r row; do
        [[ -z "$row" ]] && continue
        rel="${row%:*}"
        COUNTS["${rel#"$ROOT"/}"]="${row##*:}"
    done < <(rg --count --no-messages --color never \
        -e '^\s*#pragma\s+warning\s+disable\b' \
        -e '^\s*[^/\s].*\bSuppressMessage(Attribute)?\s*\(' \
        -e '^\s*\[\s*(assembly\s*:\s*)?SuppressMessage' \
        -g '*.cs' "$ROOT/src" 2>/dev/null || true)

    if [[ "$INIT" == true ]]; then
        {
            echo "# Per-file analyzer suppression counts allowed in src/ by suppression-scan.sh --check."
            echo "# Lower a count by removing a suppression. A raised count needs maintainer approval."
            for rel in $(printf '%s\n' "${!COUNTS[@]}" | sort); do
                printf '%s\t%s\n' "${COUNTS[$rel]}" "$rel"
            done
        } > "$BASELINE"
        ok "Wrote ${#COUNTS[@]} file entries to suppression-baseline.txt"
        exit 0
    fi

    declare -A ALLOWED=()
    if [[ -f "$BASELINE" ]]; then
        while IFS=$'\t' read -r count rel; do
            [[ -z "$count" || "$count" == \#* ]] && continue
            ALLOWED["$rel"]="$count"
        done < "$BASELINE"
    fi
    VIOLATIONS=()
    for rel in "${!COUNTS[@]}"; do
        n="${COUNTS[$rel]}"
        allowed="${ALLOWED[$rel]:-0}"
        (( n <= allowed )) && continue
        VIOLATIONS+=("$rel: $n suppression(s), baseline allows $allowed")
    done
    if [[ "$JSON" == true ]]; then
        if [[ ${#VIOLATIONS[@]} -eq 0 ]]; then
            printf '{"status":"ok","violations":0,"details":[]}\n'
        else
            printf '{"status":"fail","violations":%d,"details":%s}\n' "${#VIOLATIONS[@]}" \
                "$(printf '%s\n' "${VIOLATIONS[@]}" | jq -R . | jq -s -c .)"
        fi
    elif [[ ${#VIOLATIONS[@]} -eq 0 ]]; then
        ok "No new analyzer suppressions in src/"
    else
        err "New analyzer suppressions in src/ need maintainer approval (quality-gates.md, Diagnostic Safety):"
        printf '  %s\n' "${VIOLATIONS[@]}"
    fi
    [[ ${#VIOLATIONS[@]} -eq 0 ]] && exit 0 || exit 1
fi

# Single-pass scan. Anchor to line start so doc-comment prose mentioning the
# tokens (e.g. '/// <c>#pragma warning disable</c>') is not matched.
RAW="$(rg --no-heading --line-number --no-messages --color never \
    -e '^\s*#pragma\s+warning\s+disable\b' \
    -e '^\s*\[[^]]*SuppressMessage' \
    -g '*.cs' "$ROOT/src" "$ROOT/tests" 2>/dev/null || true)"

# Accumulate tab-separated records: file<TAB>line<TAB>rule<TAB>kind
records=""
if [[ -n "$RAW" ]]; then
    while IFS= read -r hit; do
        [[ -z "$hit" ]] && continue
        file="${hit%%:*}"; rest="${hit#*:}"
        lineno="${rest%%:*}"; content="${rest#*:}"
        rel="${file#"$ROOT"/}"

        if [[ "$content" == *'#pragma'* ]]; then
            kind="pragma"
            rules_part="${content#*disable}"   # portion after 'disable'
            rules_part="${rules_part%%//*}"     # drop trailing // comment
            rules_part="${rules_part//,/ }"     # commas -> spaces
            for r in $rules_part; do
                [[ "$r" =~ ^[A-Za-z][A-Za-z0-9]+$ ]] || continue
                records+="${rel}"$'\t'"${lineno}"$'\t'"${r}"$'\t'"${kind}"$'\n'
            done
        else
            kind="suppressmessage"
            rule="?"
            if [[ "$content" =~ SuppressMessage[[:space:]]*\([[:space:]]*\"[^\"]*\"[[:space:]]*,[[:space:]]*\"([A-Za-z0-9]+) ]]; then
                rule="${BASH_REMATCH[1]}"
            fi
            records+="${rel}"$'\t'"${lineno}"$'\t'"${rule}"$'\t'"${kind}"$'\n'
        fi
    done <<< "$RAW"
fi

records="${records%$'\n'}"
COUNT=0
[[ -n "$records" ]] && COUNT=$(printf '%s\n' "$records" | grep -c '.' || true)

# ── JSON ──
if [[ "$JSON" == true ]]; then
    if [[ -z "$records" ]]; then
        echo '[]'
        exit 0
    fi
    printf '%s\n' "$records" | jq -R -s '
        split("\n") | map(select(length > 0)) | map(split("\t")) |
        map({file: .[0], line: (.[1] | tonumber), rule: .[2], kind: .[3]})'
    exit 0
fi

# ── Human-readable ──
if [[ "$COUNT" -eq 0 ]]; then
    ok "No suppressions found in src/ or tests/"
    exit 0
fi

printf "${BOLD}%-4s %-16s %s${RESET}\n" "KIND" "RULE" "LOCATION"
printf '%s\n' "$records" | while IFS=$'\t' read -r rel lineno rule kind; do
    printf "%-4s %-16s %s:%s\n" "${kind:0:4}" "$rule" "$rel" "$lineno"
done
printf "\n${BOLD}Total:${RESET} %d suppression(s)\n" "$COUNT"
