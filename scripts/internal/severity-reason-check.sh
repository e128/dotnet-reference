#!/usr/bin/env bash
# Require a written reason for every analyzer severity set to none.
# Usage: severity-reason-check.sh [--config FILE] [--json] [--self-test]
#
# A bare "severity = none" hides why a rule is off and invites a silent
# suppression. The allowlist holds the ConfigureAwait band, whose reason lives
# in lode/dotnet/analyzers/disabled-rules.md.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
CONFIG="$ROOT/.globalconfig"
JSON=false
SELF_TEST=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --config) CONFIG="$2"; shift ;;
        --json) JSON=true ;;
        --self-test) SELF_TEST=true ;;
        -*) err "Unknown flag: $1"; exit 1 ;;
        *) err "Unexpected argument: $1"; exit 1 ;;
    esac
    shift
done

ALLOW=(CA2007 MA0004 RCS1090 S3216 VSTHRD111 xUnit1030)

check_config() {
    local file=$1
    local violations=0
    local line id allowed entry

    if [[ ! -f "$file" ]]; then
        err "Missing severity config: $file"
        return 2
    fi

    while IFS= read -r line; do
        if [[ "$line" == *"#"* ]]; then
            continue
        fi

        id=$(printf '%s\n' "$line" | sed -E 's/^[0-9]+:dotnet_diagnostic\.([^.]+)\.severity *= *none.*/\1/')
        allowed=false
        for entry in "${ALLOW[@]}"; do
            if [[ "$id" == "$entry" ]]; then
                allowed=true
                break
            fi
        done
        if [[ "$allowed" == false ]]; then
            printf '%s\n' "$line"
            violations=$((violations + 1))
        fi
    done < <(rg -n '^dotnet_diagnostic\..*\.severity *= *none' "$file" || true)

    return "$violations"
}

if [[ "$SELF_TEST" == true ]]; then
    sandbox="$ROOT/.opencode/tmp/severity-reason-self-test"
    mkdir -p "$sandbox"
    trap 'rm -rf "$sandbox"' EXIT

    printf '%s\n' \
        'dotnet_diagnostic.E128999.severity = none' \
        > "$sandbox/bare.globalconfig"
    printf '%s\n' \
        'dotnet_diagnostic.CA2007.severity = none' \
        > "$sandbox/allowlisted.globalconfig"
    printf '%s\n' \
        'dotnet_diagnostic.E128999.severity = none  # reviewed exception' \
        > "$sandbox/commented.globalconfig"

    failures=0
    check_config "$sandbox/bare.globalconfig" > /dev/null || failures=$((failures + 1))
    check_config "$sandbox/allowlisted.globalconfig" > /dev/null || failures=$((failures + 1))
    check_config "$sandbox/commented.globalconfig" > /dev/null || failures=$((failures + 1))

    if [[ "$failures" -ne 1 ]]; then
        err "Self-test failed: expected one rejection, got $failures"
        exit 1
    fi
    ok "Self-test passed"
    exit 0
fi

violations=0
output=$(check_config "$CONFIG") || violations=$?

if [[ "$JSON" == true ]]; then
    printf '{"status":"%s","violations":%s}\n' \
        "$([[ "$violations" -eq 0 ]] && echo ok || echo fail)" "$violations"
else
    if [[ "$violations" -eq 0 ]]; then
        ok "Every severity none carries a reason"
    else
        err "Severity none without a reason:"
        printf '%s\n' "$output"
    fi
fi

[[ "$violations" -eq 0 ]]
