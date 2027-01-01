#!/usr/bin/env bash
# Fail when self-dogfood reports a finding outside the checked-in baseline.
# Usage: dogfood-check.sh [--update] [--root DIR] [--self-test]
#
# The gate stages the current Release analyzers, then rebuilds each project
# with DogfoodAnalyzers=true, so the analyzer, fixer, union, and tool projects
# analyze their own source. Each project builds with --no-dependencies, so a
# finding in one project cannot stop the next one from compiling.
#
# A finding is compared with tools/dogfood-analyzers/baseline.txt by rule,
# file, message, and count. Line numbers stay out of the key, so an unrelated
# edit does not invalidate the baseline.
#
# --update rewrites the baseline from the current tree. Run it only to accept a
# finding after review, and put the reason in the pull request.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT=""
UPDATE=false
SELF_TEST=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --update) UPDATE=true; shift ;;
        --self-test) SELF_TEST=true; shift ;;
        --root) ROOT="${2:-}"; [[ -n "$ROOT" ]] || { err "--root needs a value"; exit 1; }; shift 2 ;;
        --help | -h)
            echo "Usage: dogfood-check.sh [--update] [--root DIR] [--self-test]"
            echo "  Fail when self-dogfood reports a finding outside the baseline."
            echo "  --update     Rewrite the baseline from the current tree."
            echo "  --self-test  Exercise the comparison without a build."
            exit 0
            ;;
        -*) err "Unknown flag: $1"; exit 1 ;;
        *) err "Unexpected argument: $1"; exit 1 ;;
    esac
done

# A finding is an error or a warning from a local E128 rule.
findings() {
    local path rule message
    while IFS='|' read -r path rule message; do
        path="${path#"$ROOT"/}"
        printf '%s|%s|%s\n' "$rule" "$path" "$message"
    done < <(rg -N -o -r '$1|$2|$3' \
        '^(.*)\([0-9]+,[0-9]+\): (?:error|warning) (E128[0-9]+): (.*?)(?: \[[^]]*\])?$' "$LOG" || true)
}

counted() {
    sort | uniq -c | awk '{ count = $1; $1 = ""; sub(/^ /, ""); print count "|" $0 }'
}

# A finding outside the repository keeps its absolute path, so a row would
# never match in CI and would leak a home directory into the baseline.
check_actual() {
    local actual="$1"
    if printf '%s\n' "$actual" | rg -q '\|/'; then
        err "A finding outside the repository cannot enter the baseline:"
        printf '%s\n' "$actual" | rg '\|/' >&2
        return 1
    fi
    return 0
}

# A row without a leading count names one occurrence. An older baseline keeps
# that form, and an update writes the count for every row.
check_baseline() {
    local baseline="$1"
    local actual="$2"
    declare -A expected_count=()
    local -a expected_keys=()
    local row entry count key expected
    local new=""
    while IFS= read -r row; do
        [[ -z "$row" ]] && continue
        if [[ "$row" =~ ^([0-9]+)\|(.*)$ ]]; then
            expected_count["${BASH_REMATCH[2]}"]="${BASH_REMATCH[1]}"
            expected_keys+=("${BASH_REMATCH[2]}")
        else
            expected_count["$row"]=1
            expected_keys+=("$row")
        fi
    done < <(rg -v '^#' "$baseline" | rg -v '^$' || true)

    while IFS= read -r entry; do
        [[ -z "$entry" ]] && continue
        count="${entry%%|*}"
        key="${entry#*|}"
        expected="${expected_count[$key]:-0}"
        if [[ "$expected" == "0" ]]; then
            new+="$key"$'\n'
        elif [[ "$count" -gt "$expected" ]]; then
            new+="$key (count $count, baseline $expected)"$'\n'
        fi
    done < <(printf '%s\n' "$actual")

    STALE=$(comm -13 <(printf '%s\n' "$actual" | awk -F'|' 'NF > 1 { sub(/^[0-9]+\|/, ""); print }' | rg -v '^$' | sort) \
        <(printf '%s\n' "${expected_keys[@]:-}" | rg -v '^$' | sort -u) | rg -c . || true)
    STALE="${STALE:-0}"

    if [[ -n "$new" ]]; then
        err "Self-dogfood found findings outside the baseline:"
        printf '%s' "$new" >&2
        printf '%s\n' "Fix them, or accept them with scripts/internal/dogfood-check.sh --update and a reason in the pull request." >&2
        return 1
    fi
    if [[ "$STALE" -gt 0 ]]; then
        err "The baseline has $STALE stale row(s) that no longer occur. Prune them with scripts/internal/dogfood-check.sh --update."
        return 1
    fi
    return 0
}

run_self_test() {
    local tmp rc=0 actual
    tmp="$(mktemp -d)"
    mkdir -p "$tmp/repo/src"
    ROOT="$tmp/repo"
    LOG="$tmp/log"

    printf '%s\n' "$tmp/repo/src/A.cs(1,2): error E128001: Replace 3 '||'-chained tests" > "$LOG"
    actual="$(findings | counted)"

    printf '%s\n' "1|E128001|src/A.cs|Replace 3 '||'-chained tests" > "$tmp/base"
    if check_baseline "$tmp/base" "$actual"; then
        ok "self-test: a matching row with a pipe in the message"
    else
        err "self-test: a matching row failed"
        rc=1
    fi

    printf '%s\n' "1|E128002|src/B.cs|Other" > "$tmp/base"
    if check_baseline "$tmp/base" "$actual"; then
        err "self-test: a new finding passed"
        rc=1
    else
        ok "self-test: a new finding fails"
    fi

    printf '%s\n' "1|E128001|src/A.cs|Replace 3 '||'-chained tests" "1|E128002|src/B.cs|Other" > "$tmp/base"
    if check_baseline "$tmp/base" "$actual"; then
        err "self-test: a stale baseline row passed"
        rc=1
    else
        ok "self-test: a stale baseline row fails"
    fi

    printf '%s\n' "1|E128001|src/A.cs|Replace 3 '||'-chained tests" > "$tmp/base"
    if check_baseline "$tmp/base" $'2|E128001|src/A.cs|Replace 3 \'||\'-chained tests'; then
        err "self-test: an increased count passed"
        rc=1
    else
        ok "self-test: an increased count fails"
    fi

    if check_actual $'1|E128001|/var/outside/A.cs|Other'; then
        err "self-test: an absolute path passed"
        rc=1
    else
        ok "self-test: an absolute path fails"
    fi

    rm -rf "$tmp"
    return "$rc"
}

if [[ "$SELF_TEST" == true ]]; then
    run_self_test
    exit $?
fi

[[ -n "$ROOT" ]] || ROOT="$(find_repo_root)"
ROOT="$(cd "$ROOT" && pwd)"
cd "$ROOT" || { err "Cannot enter $ROOT"; exit 1; }
BASELINE="$ROOT/tools/dogfood-analyzers/baseline.txt"
LOG="$ROOT/.opencode/tmp/dogfood-build.log"
mkdir -p "$ROOT/.opencode/tmp"

# The staged assemblies come from the Release build, so the gate builds first.
bash "$ROOT/scripts/build.sh" --configuration Release > /dev/null || {
    err "The Release build failed"
    exit 1
}

bash "$ROOT/scripts/dogfood-analyzers.sh" --local > /dev/null || {
    err "Cannot stage the local analyzer build"
    exit 1
}

# The analyzers rerun only when the compilation reruns. A touch forces it, so a
# second run of this gate in the same tree sees the same findings. -c skips a
# tracked file that is deleted in the working tree, and -h skips a symlink.
git ls-files -z -- '*.cs' | xargs -0 touch -c -h --

mapfile -t PROJECTS < <(fd -e csproj --max-depth 6 . "$ROOT/src" "$ROOT/tests" "$ROOT/tools" | sort)
[[ ${#PROJECTS[@]} -gt 0 ]] || { err "No projects found to analyze"; exit 1; }

: > "$LOG"
FAILED_BUILDS=0
for project in "${PROJECTS[@]}"; do
    printf '=== %s\n' "$project" >> "$LOG"
    if ! DogfoodAnalyzers=true dotnet build "$project" \
        "${DOTNET_SAFEGUARDS[@]}" \
        -c Release --no-restore --no-dependencies --nologo \
        -clp:ErrorsOnly >> "$LOG" 2>&1; then
        FAILED_BUILDS=$((FAILED_BUILDS + 1))
    fi
done

# Any other error means the tree did not analyze, so the gate fails instead of
# trusting a partial finding set.
if rg ': error ' "$LOG" | rg -v ': error E128[0-9]+: ' | rg -q .; then
    err "The dogfood build reported an error that is not an E128 finding:"
    rg ': error ' "$LOG" | rg -v ': error E128[0-9]+: ' | head -20 >&2
    exit 1
fi
if rg -q 'AD0001|CS8032' "$LOG"; then
    err "A staged analyzer failed to load or crashed. See $LOG"
    exit 1
fi

ACTUAL_COUNTS="$(findings | counted)"
check_actual "$ACTUAL_COUNTS" || exit 1
ACTUAL_KEYS="$(printf '%s\n' "$ACTUAL_COUNTS" | awk -F'|' 'NF > 1 { sub(/^[0-9]+\|/, ""); print }' | sort)"

if [[ "$UPDATE" == true ]]; then
    {
        printf '%s\n' '# Self-dogfood baseline.'
        printf '%s\n' '# Format: <count>|<rule>|<path>|<message>. Regenerate with scripts/internal/dogfood-check.sh --update.'
        printf '%s\n' '# Every row is a reviewed, accepted finding. Removing a row is a fix.'
        printf '%s\n' "$ACTUAL_COUNTS"
    } > "$BASELINE"
    ACCEPTED=$(printf '%s\n' "$ACTUAL_COUNTS" | rg -c . || true)
    ok "Baseline rewritten with $ACCEPTED key(s)"
    exit 0
fi

[[ -f "$BASELINE" ]] || { err "Missing baseline: $BASELINE. Run scripts/internal/dogfood-check.sh --update"; exit 1; }

check_baseline "$BASELINE" "$ACTUAL_COUNTS" || exit 1

if [[ -z "$ACTUAL_KEYS" && "$FAILED_BUILDS" -gt 0 ]]; then
    err "The dogfood build produced no findings but $FAILED_BUILDS project build(s) failed. See $LOG"
    exit 1
fi

ok "Self-dogfood findings match the baseline"
