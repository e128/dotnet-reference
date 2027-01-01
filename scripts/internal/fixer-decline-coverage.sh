#!/usr/bin/env bash
# Report code fixers that have no decline test.
# A provider is covered when a fixer test file binds a decline to it: a
# NoFixAsync<..., FooCodeFixProvider> call, or a private block-bodied *NoFixAsync helper
# whose body names FooCodeFixProvider. A name mention next to an unrelated
# NoFixAsync call covers nothing, so a test for provider B cannot cover A.
# The allowlist is a ratchet: its entry count may not rise against the merge
# base (allowlist_ratchet in lib.sh). Fixtures: scripts/ratchet-gates-test.sh
# and --self-test.
# Usage: fixer-decline-coverage.sh [--json] [--self-test]
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
JSON=false
SELF_TEST=false
for arg in "$@"; do
    case "$arg" in
        --json) JSON=true ;;
        --self-test) SELF_TEST=true ;;
        -h | --help)
            printf 'Usage: fixer-decline-coverage.sh [--json] [--self-test]\n'
            exit 0
            ;;
        *)
            err "Unknown option: $arg"
            exit 1
            ;;
    esac
done

# Succeed when one of the given test files binds a decline to provider NAME.
# The helper form stops at the closing brace at the declaration indent, so it
# does not reach a later method. An expression-bodied helper must use the
# direct NoFixAsync<..., FooCodeFixProvider> binding.
has_decline_test() {
    local name=$1
    shift
    local provider="${name}CodeFixProvider"
    rg -q -U "NoFixAsync\s*<[^>;(]*\b${provider}\s*>" "$@" 2>/dev/null && return 0
    rg -q -P -U "(?sm)^(\h*)private\s+static\s+(?:async\s+)?Task\s+\w*NoFixAsync\s*\([^)]*\)\s*\n\1\{(?:(?!^\1\}).)*?\b${provider}\b" "$@" 2>/dev/null
}

if [[ "$SELF_TEST" == true ]]; then
    mkdir -p "$ROOT/.opencode/tmp"
    sandbox="$(mktemp -d "$ROOT/.opencode/tmp/fixer-decline.XXXXXX")"
    trap 'rm -rf "${sandbox:?}"' EXIT
    passed=0
    failed=0
    check_case() {
        local desc=$1 want=$2 name=$3 file=$4 got=no
        has_decline_test "$name" "$file" && got=yes
        if [[ "$got" == "$want" ]]; then
            passed=$((passed + 1))
            ok "$desc"
        else
            failed=$((failed + 1))
            err "$desc (want $want, got $got)"
        fi
    }
    fixture() {
        printf '%s\n' "$2" > "$sandbox/$1"
        printf '%s\n' "$sandbox/$1"
    }

    f=$(fixture Direct.cs 'return CodeFixTestRunner.NoFixAsync<AlphaAnalyzer, AlphaCodeFixProvider>(source);')
    check_case "a NoFixAsync call bound to the provider covers it" yes Alpha "$f"
    f=$(fixture Wrapped.cs $'return CodeFixTestRunner.NoFixAsync<\n    AlphaAnalyzer,\n    AlphaCodeFixProvider>(source);')
    check_case "a binding that wraps across lines covers the provider" yes Alpha "$f"
    f=$(fixture Other.cs $'// Alpha\nreturn CodeFixTestRunner.NoFixAsync<BetaAnalyzer, BetaCodeFixProvider>(source);\nreturn CodeFixTestRunner.RunAsync<AlphaAnalyzer, AlphaCodeFixProvider>(a, b);')
    check_case "a decline test for provider B does not cover provider A" no Alpha "$f"
    f=$(fixture Prefix.cs 'return CodeFixTestRunner.NoFixAsync<AlphaNestedAnalyzer, AlphaNestedCodeFixProvider>(source);')
    check_case "a provider whose name extends A does not cover A" no Alpha "$f"
    f=$(fixture Unbound.cs $'Alpha\nawait CodeFixTestRunner.NoFixAsync(a);')
    check_case "a NoFixAsync call with no provider binding covers nothing" no Alpha "$f"
    f=$(fixture Helper.cs $'    private static Task NoFixAsync(string source)\n    {\n        return CodeFixTestRunner.RunAsync<AlphaAnalyzer, AlphaCodeFixProvider>(source, source);\n    }')
    check_case "a NoFix helper whose body names the provider covers it" yes Alpha "$f"
    f=$(fixture HelperOther.cs $'    private static Task NoFixAsync(string source)\n    {\n        return CodeFixTestRunner.RunAsync<BetaAnalyzer, BetaCodeFixProvider>(source, source);\n    }\n\n    private static Task FixAsync(string a, string b)\n    {\n        return CodeFixTestRunner.RunAsync<AlphaAnalyzer, AlphaCodeFixProvider>(a, b);\n    }')
    check_case "a NoFix helper for B does not cover A named in a later method" no Alpha "$f"
    f=$(fixture Named.cs $'    public Task NoFix_WhenTheShapeDiffers()\n    {\n        return CodeFixTestRunner.RunAsync<AlphaAnalyzer, AlphaCodeFixProvider>(a, b);\n    }')
    check_case "a test method named NoFix that runs a fix covers nothing" no Alpha "$f"

    printf '%s/%s fixer decline cases passed\n' "$passed" "$((passed + failed))"
    [[ "$failed" -eq 0 ]] && exit 0 || exit 1
fi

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
mapfile -t test_list <<< "$test_files"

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

    if has_decline_test "$name" "${test_list[@]}"; then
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
