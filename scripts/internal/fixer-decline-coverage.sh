#!/usr/bin/env bash
# Report code fixers that have no decline test.
# A provider is covered when a test file that names it calls NoFixAsync.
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

allowed=""
[[ -f "$ALLOWLIST" ]] && allowed=$(rg -v '^#|^$' "$ALLOWLIST" | awk '{print $1}' || true)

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

if [[ "$JSON" == true ]]; then
    list_json() {
        if [[ "$#" -eq 0 ]]; then
            printf '[]'
        else
            printf '%s\n' "$@" | jq -R -s 'split("\n") | map(select(length > 0))'
        fi
    }
    status=clean
    [[ "${#missing[@]}" -gt 0 ]] && status=missing
    printf '{"status":"%s","total":%d,"covered":%d,"no_op":%d,"allowlisted":%d,"missing":%s,"stale":%s}\n' \
        "$status" "$total" "$covered" "$noop" "$allowlisted" \
        "$(list_json ${missing[@]+"${missing[@]}"})" \
        "$(list_json ${stale[@]+"${stale[@]}"})"
else
    dim "$total providers: $covered with a decline test, $noop intentional no-op, $allowlisted allowlisted"
    if [[ "${#stale[@]}" -gt 0 ]]; then
        warn "Allowlist entries that now have a decline test. Remove them:"
        printf '  %s\n' "${stale[@]}"
    fi
    if [[ "${#missing[@]}" -gt 0 ]]; then
        err "${#missing[@]} provider(s) have no decline test and no allowlist entry:"
        printf '  %s\n' "${missing[@]}"
        printf '\nAdd a NoFixAsync case to the provider test file, or record the provider\n'
        printf 'in %s with a reason.\n' "${ALLOWLIST#"$ROOT"/}"
    else
        ok "Every code fixer has a decline test or an allowlist entry"
    fi
fi

[[ "${#missing[@]}" -eq 0 ]] && exit 0 || exit 1
