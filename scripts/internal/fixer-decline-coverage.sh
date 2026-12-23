#!/usr/bin/env bash
# Report code fixers that have no decline test.
# A provider is covered when a test file that names it calls NoFixAsync.
# The allowlist is a ratchet: its entry count may not rise against the merge
# base (allowlist_ratchet in lib.sh). Fixtures: scripts/ratchet-gates-test.sh.
# Usage: fixer-decline-coverage.sh [--json]
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
JSON=false
for arg in "$@"; do
    case "$arg" in
        --json) JSON=true ;;
        -h | --help)
            printf 'Usage: fixer-decline-coverage.sh [--json]\n'
            exit 0
            ;;
        *)
            err "Unknown option: $arg"
            exit 1
            ;;
    esac
done

FIXERS="$ROOT/src/E128.Analyzers.CodeFixers"
TESTS="$ROOT/tests/E128.Analyzers.Tests"
ALLOWLIST="$ROOT/scripts/internal/fixer-decline-allowlist.txt"

[[ -d "$FIXERS" ]] || {
    err "Missing fixer project: $FIXERS"
    exit 1
}

allowed="$(read_allowlist "$ALLOWLIST")"

test_files=$(rg --files "$TESTS" -g '*CodeFix*Tests.cs' || true)
[[ -n "$test_files" ]] || {
    err "No fixer test files found under $TESTS"
    exit 1
}

covered=0
noop=0
allowlisted=0
missing=()
stale=()

while IFS= read -r file; do
    base=$(basename "$file" .cs)
    name=${base%CodeFixProvider}
    [[ "$name" == "$base" ]] && continue

    if rg -q 'E128NoOpCodeFixProvider' "$file"; then
        noop=$((noop + 1))
        continue
    fi

    hits=$(printf '%s\n' "$test_files" | xargs rg -l -F "$name" 2>/dev/null || true)

    if [[ -n "$hits" ]] && printf '%s\n' "$hits" | xargs rg -l 'NoFixAsync' 2>/dev/null | rg -q .; then
        covered=$((covered + 1))
        if printf '%s\n' "$allowed" | rg -qxF "$name"; then
            stale+=("$name")
        fi
        continue
    fi

    if printf '%s\n' "$allowed" | rg -qxF "$name"; then
        allowlisted=$((allowlisted + 1))
    else
        missing+=("$name")
    fi
done < <(rg -l 'ExportCodeFixProvider' "$FIXERS" -g '*.cs' | sort)

total=$((covered + noop + allowlisted + ${#missing[@]}))

ratchet_ok=true
allowlist_ratchet "$ALLOWLIST" || ratchet_ok=false

if [[ "$JSON" == true ]]; then
    status=clean
    [[ "${#missing[@]}" -gt 0 ]] && status=missing
    [[ "$ratchet_ok" == false ]] && status=ratchet
    printf '{"status":"%s","total":%d,"covered":%d,"no_op":%d,"allowlisted":%d,"missing":%s,"stale":%s,"ratchet":"%s"}\n' \
        "$status" "$total" "$covered" "$noop" "$allowlisted" \
        "$(printf '%s\n' "${missing[@]+"${missing[@]}"}" | json_lines_array)" \
        "$(printf '%s\n' "${stale[@]+"${stale[@]}"}" | json_lines_array)" \
        "$RATCHET_TREND"
else
    dim "$total providers: $covered with a decline test, $noop intentional no-op, $allowlisted allowlisted"
    dim "$RATCHET_TREND"
    if [[ "${#stale[@]}" -gt 0 ]]; then
        warn "Allowlist entries that now have a decline test. Remove them:"
        printf '  %s\n' "${stale[@]}"
    fi
    if [[ "${#missing[@]}" -gt 0 ]]; then
        err "${#missing[@]} provider(s) have no decline test and no allowlist entry:"
        printf '  %s\n' "${missing[@]}"
        printf '\nAdd a NoFixAsync case to the provider test file. The allowlist is a\n'
        printf 'ratchet and takes no new entry without maintainer approval.\n'
    elif [[ "$ratchet_ok" == true ]]; then
        ok "Every code fixer has a decline test or an allowlist entry"
    fi
    if [[ "$ratchet_ok" == false ]]; then
        err "The decline allowlist grew. Add a NoFixAsync case instead. A maintainer-approved"
        err "exception adds '# ratchet-approved: COUNT REASON' to ${ALLOWLIST#"$ROOT"/}."
    fi
fi

[[ "${#missing[@]}" -eq 0 && "$ratchet_ok" == true ]] && exit 0 || exit 1
