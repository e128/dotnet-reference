#!/usr/bin/env bash
# Require an await guard at every code fixer that inserts an await.
# Usage: fixer-await-guard.sh [--json] [--self-test]
#
# A fixer that inserts await inside a lock, a query, a catch filter, or an unsafe
# body emits code that does not compile. FixSyntax.CanAwaitAt and
# FixSyntax.IsAwaitBlockedAt own that decision. A fixer reaches one of them
# directly or through AsyncSiblingCodeFixHelper.HasFixableEnclosingMethod. The
# single construction point is owned by AwaitExpressionConstructionTests.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
FIXERS="src/E128.Analyzers.CodeFixers"
WRAPPER="Reliability/AsyncSiblingCodeFixHelper.cs"
GUARDS='CanAwaitAt|IsAwaitBlockedAt|HasFixableEnclosingMethod'
JSON=false
SELF_TEST=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --json) JSON=true ;;
        --self-test) SELF_TEST=true ;;
        --help | -h)
            echo "Usage: fixer-await-guard.sh [--json] [--self-test]"
            echo "  Fail a fixer that builds an await without CanAwaitAt or IsAwaitBlockedAt."
            exit 0
            ;;
        *)
            err "Unknown flag: $1"
            exit 1
            ;;
    esac
    shift
done

# Print one finding per line: "<kind> <path relative to the fixer root>".
scan_tree() {
    local fixers=$1
    local file

    while IFS= read -r file; do
        if ! rg -q "$GUARDS" "$file"; then
            printf 'unguarded %s\n' "${file#"$fixers/"}"
        fi
    done < <(rg -l 'FixSyntax\.Await\(' "$fixers" --glob '*.cs' 2> /dev/null | sort)

    if [[ -f "$fixers/$WRAPPER" ]] && ! rg -q 'IsAwaitBlockedAt' "$fixers/$WRAPPER"; then
        printf 'wrapper %s\n' "$WRAPPER"
    fi
}

if [[ "$SELF_TEST" == true ]]; then
    mkdir -p "$ROOT/.claude/tmp"
    sandbox="$(mktemp -d "$ROOT/.claude/tmp/fixer-await.XXXXXX")"
    trap 'rm -rf "$sandbox"' EXIT
    tree="$sandbox/fixers"
    mkdir -p "$tree/Reliability"
    printf 'await = FixSyntax.Await(x);\ncheck = FixSyntax.IsAwaitBlockedAt(node);\n' > "$tree/Guarded.cs"
    printf 'await = FixSyntax.Await(x);\n' > "$tree/Unguarded.cs"
    printf 'guard = FixSyntax.IsAwaitBlockedAt(node);\nawait = FixSyntax.Await(x);\n' > "$tree/$WRAPPER"

    passed=0
    failed=0
    check_case() {
        local name=$1 want=$2 result
        result="$(scan_tree "$tree" | sort | tr '\n' ' ' | sed 's/ $//')"
        if [[ "$result" == "$want" ]]; then
            passed=$((passed + 1))
            ok "$name"
        else
            failed=$((failed + 1))
            err "$name (want '$want', got '$result')"
        fi
    }

    check_case "an unguarded fixer is reported" "unguarded Unguarded.cs"
    printf 'guard = FixSyntax.HasFixableEnclosingMethod(node);\nawait = FixSyntax.Await(x);\n' > "$tree/$WRAPPER"
    check_case "an unguarded wrapper is reported" \
        "unguarded Unguarded.cs wrapper Reliability/AsyncSiblingCodeFixHelper.cs"
    printf 'guard = FixSyntax.IsAwaitBlockedAt(node);\nawait = FixSyntax.Await(x);\n' > "$tree/$WRAPPER"
    printf 'await = FixSyntax.Await(x);\ncheck = FixSyntax.CanAwaitAt(node);\n' > "$tree/Unguarded.cs"
    check_case "a guarded tree is clean" ""

    printf '%s/%s fixer await guard cases passed\n' "$passed" "$((passed + failed))"
    [[ "$failed" -eq 0 ]] && exit 0 || exit 1
fi

if [[ ! -d "$ROOT/$FIXERS" ]]; then
    err "Missing fixer project: $ROOT/$FIXERS"
    exit 1
fi

findings="$(scan_tree "$ROOT/$FIXERS")"
unguarded="$(printf '%s\n' "$findings" | awk '$1 == "unguarded" { print $2 }')"
wrapper="$(printf '%s\n' "$findings" | awk '$1 == "wrapper" { print $2 }')"
status=fail
[[ -z "$unguarded" && -z "$wrapper" ]] && status=ok

if [[ "$JSON" == true ]]; then
    to_json() {
        printf '%s\n' "$@" | jq -R -s 'split("\n") | map(select(length > 0))'
    }
    printf '{"status":"%s","unguarded":%s,"wrapper":%s}\n' \
        "$status" \
        "$(to_json "${unguarded:-}")" \
        "$(to_json "${wrapper:-}")"
else
    if [[ -n "$unguarded" ]]; then
        err "Fixers that insert await without CanAwaitAt or IsAwaitBlockedAt:"
        printf '%s\n' "$unguarded"
    fi
    if [[ -n "$wrapper" ]]; then
        err "The shared guard wrapper no longer checks IsAwaitBlockedAt:"
        printf '%s\n' "$wrapper"
    fi
    [[ "$status" == ok ]] && ok "Every fixer that inserts await reaches an await guard"
fi

[[ "$status" == ok ]]
