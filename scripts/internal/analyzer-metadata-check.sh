#!/usr/bin/env bash
# Compare rule category and severity in the built assemblies with the release rows.
# Usage: analyzer-metadata-check.sh [--json] [--self-test]
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
SHIPPED="$ROOT/src/E128.Analyzers/AnalyzerReleases.Shipped.md"
UNSHIPPED="$ROOT/src/E128.Analyzers/AnalyzerReleases.Unshipped.md"
JSON=false
SELF_TEST=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --json) JSON=true ;;
        --self-test) SELF_TEST=true ;;
        --help|-h)
            echo "Usage: analyzer-metadata-check.sh [--json] [--self-test]"
            echo "  Compare source category and severity with the New and Changed release rows."
            exit 0
            ;;
        *) err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

# The release tables used a bare category before the E128- prefix. Normalize it.
normalize_released() {
    awk -F'\t' '{
        category = $2
        if (category != "" && category !~ /^E128-/) {
            category = "E128-" category
        }
        print $1 "\t" category "\t" $3
    }'
}

# Emit id<TAB>category<TAB>severity for every New and Changed row. The file lists
# the newest release first, so the first row for an id wins. Inside one release, a
# Changed row wins over a New row for the same id.
read_released() {
    awk -F'|' '
        function trim(value) {
            gsub(/^[[:space:]]+|[[:space:]]+$/, "", value)
            return value
        }
        /^## / { release = $0; next }
        /^### / { section = $0; next }
        section ~ /^### (New|Changed) Rules/ && $1 ~ /^E128[0-9][0-9][0-9][[:space:]]*$/ {
            id = trim($1)
            if (!(id in seen) || seen[id] == release) {
                seen[id] = release
                map[id] = trim($2) "\t" trim($3)
            }
        }
        END { for (id in map) print id "\t" map[id] }' "$@" |
        normalize_released |
        sort
}

# Print one line per mismatch: id, source category, source severity, release category, release severity.
compare_metadata() {
    local source=$1
    local released=$2
    awk -F'\t' '
        NR == FNR { source[$1] = $2 "\t" $3; next }
        ($1 in source) && source[$1] != $2 "\t" $3 {
            print $1 "\t" source[$1] "\t" $2 "\t" $3
        }' <(printf '%s\n' "$source") <(printf '%s\n' "$released")
}

if [[ "$SELF_TEST" == true ]]; then
    pass=0
    fail=0
    run_case() {
        local name=$1 want=$2 source=$3 released=$4 result
        result=$(compare_metadata "$source" "$released")
        if [[ -z "$result" && "$want" == clean ]] || [[ -n "$result" && "$want" == mismatch ]]; then
            pass=$((pass + 1))
            ok "$name"
        else
            fail=$((fail + 1))
            err "$name (want $want, got: $result)"
        fi
    }

    run_case "matching_metadata" clean \
        $'E128001\tE128-Design\tWarning' \
        $'E128001\tE128-Design\tWarning'
    run_case "category_drift" mismatch \
        $'E128001\tE128-Relibility\tWarning' \
        $'E128001\tE128-Reliability\tWarning'
    run_case "severity_drift" mismatch \
        $'E128001\tE128-Design\tInfo' \
        $'E128001\tE128-Design\tWarning'
    run_case "missing_release_row_is_ignored" clean \
        $'E128001\tE128-Design\tWarning' \
        $'E128002\tE128-Design\tWarning'

    run_read_case() {
        local name=$1 want=$2 doc=$3 result
        result=$(read_released <(printf '%s\n' "$doc") | tr '\t' '/')
        if [[ "$result" == "$want" ]]; then
            pass=$((pass + 1))
            ok "$name"
        else
            fail=$((fail + 1))
            err "$name (want $want, got: $result)"
        fi
    }

    run_read_case "newest_release_wins" "E128001/E128-Design/Warning" \
        $'## Release 2.0.0\n### Changed Rules\nE128001 | E128-Design | Warning | E128-Relibility | Warning | note\n## Release 1.0.0\n### New Rules\nE128001 | E128-Relibility | Warning | note'
    run_read_case "changed_row_beats_new_row" "E128001/E128-Design/Info" \
        $'## Release 1.0.0\n### New Rules\nE128001 | E128-Design | Warning | note\n### Changed Rules\nE128001 | E128-Design | Info | E128-Design | Warning | note'

    printf '%s/%s analyzer metadata cases passed\n' "$pass" "$((pass + fail))"
    [[ "$fail" -eq 0 ]] && exit 0 || exit 1
fi

for file in "$SHIPPED" "$UNSHIPPED"; do
    if [[ ! -f "$file" ]]; then
        err "Missing release file: $file"
        exit 1
    fi
done

source_json="$("$ROOT/scripts/rule-count.sh" --release 2>/dev/null)" || {
    err "Failed to read built rule metadata. Build the solution first."
    exit 1
}

source_tsv="$(printf '%s' "$source_json" | jq -r 'to_entries[] | [.key, .value.category, .value.severity] | @tsv' | sort)"
if [[ -z "$source_tsv" ]]; then
    err "No rule metadata found in the built assemblies."
    exit 1
fi

released_tsv="$(read_released "$SHIPPED" "$UNSHIPPED")"
mismatches="$(compare_metadata "$source_tsv" "$released_tsv")"

if [[ -n "$mismatches" ]]; then
    if [[ "$JSON" == true ]]; then
        printf '%s\n' "$mismatches" | jq -R -s '
            split("\n") | map(select(length > 0)) |
            map(split("\t") | {id: .[0], source: {category: .[1], severity: .[2]}, release: {category: .[3], severity: .[4]}}) |
            {status: "issues", mismatches: .}'
    else
        err "Rule category or severity differs from the release rows:"
        while IFS=$'\t' read -r id source_category source_severity release_category release_severity; do
            printf '  %s: source %s/%s, release %s/%s\n' \
                "$id" "$source_category" "$source_severity" "$release_category" "$release_severity"
        done <<< "$mismatches"
        dim "Update the release row, or add a Changed Rules entry, in one edit."
    fi
    exit 1
fi

if [[ "$JSON" == true ]]; then
    printf '{"status":"clean","rules":%d}\n' "$(printf '%s\n' "$source_tsv" | wc -l | tr -d ' ')"
else
    ok "Rule category and severity match the release rows"
fi
