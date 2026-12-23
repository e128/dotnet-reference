#!/usr/bin/env bash
# Count fix commits per Failure-Class trailer and per rule ID, and flag a repeat.
# Usage: failure-class-report.sh [--since DATE] [--threshold N] [--json] [--help]
#
# A fix commit is one whose subject starts with "fix". The report counts the
# distinct fix commits that carry each Failure-Class trailer, and the distinct
# fix commits that name each E128 rule ID in the subject or body. A count at or
# above the threshold (default 3, the third occurrence) is a repeat: turn it
# into a rule, a test, or a gate. commit.sh owns the trailer requirement, and
# scripts/internal/failure-classes.txt owns the vocabulary.
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

SINCE=""
THRESHOLD=3
JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --since) SINCE="${2:?--since requires a date}"; shift ;;
        --threshold) THRESHOLD="${2:?--threshold requires a number}"; shift ;;
        --json) JSON=true ;;
        --help) sed -n '2,3p' "${BASH_SOURCE[0]}" | sed 's/^# //'; exit 0 ;;
        *) err "Unknown argument: $1"; exit 1 ;;
    esac
    shift
done
[[ "$THRESHOLD" =~ ^[0-9]+$ ]] || { err "Not a number: $THRESHOLD"; exit 1; }

ROOT="$(find_repo_root)"
LOG_ARGS=(-C "$ROOT" log --no-merges --format='%x1e%h%x1f%B')
[[ -n "$SINCE" ]] && LOG_ARGS+=(--since "$SINCE")

# One TSV row per hit: kind, key, short sha.
rows="$(git "${LOG_ARGS[@]}" | awk -v RS=$'\x1e' -F $'\x1f' '
    NF < 2 { next }
    {
        sha = $1
        body = $2
        split(body, lines, "\n")
        if (lines[1] !~ /^fix(\([^)]*\))?!?:/) next
        delete seen
        n = split(body, all, "\n")
        for (i = 1; i <= n; i++) {
            if (match(all[i], /^Failure-Class: *[^ ]+/)) {
                cls = substr(all[i], RSTART, RLENGTH)
                sub(/^Failure-Class: */, "", cls)
                if (!(("class" SUBSEP cls) in seen)) { seen["class" SUBSEP cls] = 1; print "class\t" cls "\t" sha }
            }
            line = all[i]
            while (match(line, /E128[0-9][0-9][0-9]/)) {
                id = substr(line, RSTART, RLENGTH)
                if (!(("rule" SUBSEP id) in seen)) { seen["rule" SUBSEP id] = 1; print "rule\t" id "\t" sha }
                line = substr(line, RSTART + RLENGTH)
            }
        }
        print "fix\t-\t" sha
    }')"

summary="$(printf '%s\n' "$rows" | awk -F '\t' -v t="$THRESHOLD" '
    $1 == "fix" { fixes++; next }
    NF == 3 { count[$1 "\t" $2]++; shas[$1 "\t" $2] = shas[$1 "\t" $2] " " $3 }
    END {
        printf "fixes\t%d\n", fixes
        for (k in count) printf "%s\t%d\t%s\t%s\n", k, count[k], (count[k] >= t ? "repeat" : "-"), substr(shas[k], 2)
    }' | sort -t $'\t' -k1,1 -k3,3nr -k2,2)"

fixes="$(printf '%s\n' "$summary" | awk -F '\t' '$1 == "fixes" { print $2 }')"

if [[ "$JSON" == true ]]; then
    printf '%s\n' "$summary" | awk -F '\t' '$1 != "fixes"' | jq -R -s -c \
        --argjson fixes "${fixes:-0}" --argjson threshold "$THRESHOLD" '
        split("\n") | map(select(length > 0) | split("\t")
            | {kind: .[0], key: .[1], count: (.[2] | tonumber), repeat: (.[3] == "repeat"), commits: (.[4] | split(" "))})
        | {fix_commits: $fixes, threshold: $threshold,
           classes: map(select(.kind == "class")), rules: map(select(.kind == "rule")),
           repeats: map(select(.repeat) | "\(.kind) \(.key) \(.count)")}'
    exit 0
fi

printf '%s fix commits%s. Threshold: %s.\n' "${fixes:-0}" "${SINCE:+ since $SINCE}" "$THRESHOLD"
for kind in class rule; do
    printf '\n## %s\n\n' "$([[ "$kind" == class ]] && echo 'Failure-Class Trailers' || echo 'Rule IDs')"
    printf '%s\n' "$summary" | awk -F '\t' -v k="$kind" '
        $1 == k { printf "%-24s %3d %s\n", $2, $3, ($4 == "repeat" ? "REPEAT: turn it into a rule, a test, or a gate" : "") }'
done
