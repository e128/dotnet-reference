#!/usr/bin/env bash
# Keep tests in the CI category, and hold the executed CI test count above a floor.
# Usage: ci-category-guard.sh [--trx DIR] [--write-floor] [--json] [--help]
#
# CI runs only Category=CI. A test retagged to Manual or Podman leaves CI with no
# deleted test for the integrity guard to see. The default mode lists every
# non-CI Category trait under tests/ and fails on one that the allowlist does
# not name. The allowlist holds one line per trait occurrence and is a ratchet
# (allowlist_ratchet in lib.sh), so a new non-CI test needs maintainer approval.
#
# --trx DIR reads the per-assembly TRX files of a CI test run (the merged/ tree that
# dotnet test writes is skipped, because it repeats every count) and fails when an assembly ran
# fewer tests than its floor in ci-test-floor.txt, or ran no TRX at all. A floor
# may rise. A lower floor than the merge base fails unless the merge base already
# holds a "# ratchet-approved: COUNT REASON" line whose COUNT is at most the new
# floor. --write-floor raises each floor to the executed count.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
ALLOW="$ROOT/scripts/internal/non-ci-test-allowlist.txt"
FLOOR="$ROOT/scripts/internal/ci-test-floor.txt"
TRX_DIR=""
WRITE_FLOOR=false
JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --trx) TRX_DIR="${2:?--trx requires a directory}"; shift ;;
        --write-floor) WRITE_FLOOR=true ;;
        --json) JSON=true ;;
        --help) sed -n '2,3p' "${BASH_SOURCE[0]}" | sed 's/^# //'; exit 0 ;;
        *) err "Unknown argument: $1"; exit 1 ;;
    esac
    shift
done

# ── Executed-count floor ─────────────────────────
if [[ -n "$TRX_DIR" ]]; then
    [[ -d "$TRX_DIR" ]] || { err "No TRX directory: $TRX_DIR"; exit 1; }
    declare -A executed=()
    while IFS= read -r trx; do
        name="$(basename "$trx" .trx)"
        name="${name%%_net*}"
        count="$(rg -o -m1 -r '$1' '<Counters [^>]*executed="([0-9]+)"' "$trx" || true)"
        executed[$name]=$(( ${executed[$name]:-0} + ${count:-0} ))
    done < <(fd -u -e trx -E merged . "$TRX_DIR")

    base="$(merge_base_or_head "$(default_base_ref)")"
    base_floor="$(git -C "$ROOT" show "$base:${FLOOR#"$ROOT/"}" 2>/dev/null || true)"
    approved_floor=0
    while IFS= read -r marker; do
        [[ -n "$marker" ]] || continue
        count="$(printf '%s\n' "$marker" | rg -o -r '$1' '^# ratchet-approved: ([0-9]+) +\S' || true)"
        if [[ -n "$count" && "$count" -gt "$approved_floor" ]]; then approved_floor="$count"; fi
    done < <(printf '%s\n' "$base_floor" | rg '^# ratchet-approved: [0-9]+ +\S' || true)

    failures=0
    rows=()
    while read -r assembly floor _; do
        was="$(printf '%s\n' "$base_floor" | awk -v a="$assembly" '$1 == a { print $2 }')"
        if [[ -n "$was" && "$floor" -lt "$was" && ( "$approved_floor" -eq 0 || "$floor" -lt "$approved_floor" ) ]]; then
            err "$assembly floor fell from $was to $floor without a base approval marker at or below $floor."
            failures=$((failures + 1))
        fi
        got="${executed[$assembly]:-}"
        if [[ -z "$got" ]]; then
            err "$assembly produced no TRX in $TRX_DIR. Its CI tests did not run."
            failures=$((failures + 1))
        elif [[ "$got" -lt "$floor" ]]; then
            err "$assembly ran $got CI tests, below the floor of $floor. A test left the CI category or stopped running."
            failures=$((failures + 1))
        else
            ok "$assembly ran $got CI tests (floor $floor)"
        fi
        rows+=("$assembly ${got:-0} $floor")
    done < <(rg -v '^#|^$' "$FLOOR")

    if [[ "$WRITE_FLOOR" == true ]]; then
        tmp="$FLOOR.$$"
        while IFS= read -r line; do
            if [[ "$line" =~ ^([^#[:space:]]+)[[:space:]]+([0-9]+) ]]; then
                assembly="${BASH_REMATCH[1]}" floor="${BASH_REMATCH[2]}"
                got="${executed[$assembly]:-0}"
                [[ "$got" -gt "$floor" ]] && floor="$got"
                printf '%s %s\n' "$assembly" "$floor"
            else
                printf '%s\n' "$line"
            fi
        done < "$FLOOR" > "$tmp" && mv "$tmp" "$FLOOR"
        ok "Raised the floors in ${FLOOR#"$ROOT/"}"
    fi

    if [[ "$JSON" == true ]]; then
        printf '%s\n' "${rows[@]}" | jq -R -s -c \
            --argjson failures "$failures" \
            '{status: (if $failures == 0 then "ok" else "fail" end),
              assemblies: (split("\n") | map(select(length > 0) | split(" ") | {assembly: .[0], executed: (.[1] | tonumber), floor: (.[2] | tonumber)}))}'
    fi
    [[ "$failures" -eq 0 ]]
    exit
fi

# ── Non-CI category guard ────────────────────────
declare -A seen=()
declare -A listed=()
while IFS= read -r path; do
    seen[$path]=$(( ${seen[$path]:-0} + 1 ))
done < <(cd "$ROOT" && rg -o -N --no-heading -g '*.cs' 'Trait\(\s*"Category"\s*,\s*"([^"]+)"' -r '$1' tests |
    awk -F: '$2 != "CI" { print $1 }' | sort)
while IFS= read -r path; do
    listed[$path]=$(( ${listed[$path]:-0} + 1 ))
done < <(read_allowlist "$ALLOW")

unlisted=()
stale=()
for path in "${!seen[@]}"; do
    extra=$(( ${seen[$path]} - ${listed[$path]:-0} ))
    if [[ "$extra" -gt 0 ]]; then unlisted+=("$path (+$extra)"); fi
done
for path in "${!listed[@]}"; do
    extra=$(( ${listed[$path]} - ${seen[$path]:-0} ))
    if [[ "$extra" -gt 0 ]]; then stale+=("$path (-$extra)"); fi
done

ratchet_ok=true
allowlist_ratchet "$ALLOW" || ratchet_ok=false

passed=false
[[ ${#unlisted[@]} -eq 0 && ${#stale[@]} -eq 0 && "$ratchet_ok" == true ]] && passed=true

if [[ "$JSON" == true ]]; then
    printf '{"status":"%s","unlisted":%s,"stale":%s,"ratchet":"%s"}\n' \
        "$([[ "$passed" == true ]] && echo ok || echo fail)" \
        "$(printf '%s\n' "${unlisted[@]+"${unlisted[@]}"}" | sort | json_lines_array)" \
        "$(printf '%s\n' "${stale[@]+"${stale[@]}"}" | sort | json_lines_array)" \
        "$RATCHET_TREND"
else
    if [[ ${#unlisted[@]} -gt 0 ]]; then
        err "Tests outside the CI category that the allowlist does not name. CI skips them:"
        printf '  %s\n' "${unlisted[@]}" | sort
    fi
    if [[ ${#stale[@]} -gt 0 ]]; then
        err "Allowlist lines with no matching non-CI trait. Remove them:"
        printf '  %s\n' "${stale[@]}" | sort
    fi
    if [[ "$ratchet_ok" == false ]]; then
        err "The non-CI allowlist grew: $RATCHET_TREND. Keep the test in CI. A maintainer-approved"
        err "exception adds '# ratchet-approved: COUNT REASON' to ${ALLOW#"$ROOT/"}."
    fi
    if [[ "$passed" == true ]]; then
        ok "Every non-CI test category is allowlisted ($RATCHET_TREND)"
    fi
fi

[[ "$passed" == true ]]
