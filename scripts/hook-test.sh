#!/usr/bin/env bash
# Test the PreToolUse guard hooks. Each case feeds a tool payload and checks the exit code.
# Usage: hook-test.sh [--json]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
HOOK="$ROOT/.claude/hooks/block-raw-commands"
JSON=false
[[ "${1:-}" == "--json" ]] && JSON=true

PASS=0
FAIL=0
FAILED=()

case_check() {
    local want="$1" cmd="$2" name="$3" payload actual
    payload=$(jq -nc --arg c "$cmd" '{tool_name:"Bash",tool_input:{command:$c}}')
    actual=0
    printf '%s' "$payload" | bash "$HOOK" > /dev/null 2>&1 || actual=$?
    if [[ "$actual" -eq "$want" ]]; then
        PASS=$((PASS + 1))
    else
        FAIL=$((FAIL + 1))
        FAILED+=("$name (want $want, got $actual)")
    fi
}

case_check 2 "dotnet test MyClass" "dotnet-test"
case_check 2 "dotnet build" "dotnet-build"
case_check 2 "dotnet format" "dotnet-format"
case_check 2 "dotnet run --project src/App" "dotnet-run"
case_check 2 "python3 -c pass" "python"
case_check 2 "cd src && grep -r 'pattern' ." "recursive-grep"
case_check 2 "grep -Rn 'pattern' ." "recursive-grep-upper"
case_check 2 "find . -name '*.cs' -exec rm {} \\;" "find-exec"
case_check 2 "sed -i 's/a/b/' file.md" "sed-in-place"
case_check 0 "rg 'pattern' src" "rg-allowed"
case_check 0 "fd -e cs ." "fd-allowed"
case_check 0 "sd 'a' 'b' file.md" "sd-allowed"
case_check 0 "grep -n 'pattern' docs/index.md" "flat-grep-allowed"
case_check 0 "find . -name '*.cs'" "find-allowed"
case_check 0 "sed -n '1,5p' file.md" "read-sed-allowed"
case_check 0 "scripts/build.sh" "script-allowed"

if [[ "$JSON" == true ]]; then
    jf='[]'
    [[ ${#FAILED[@]} -gt 0 ]] && jf=$(printf '%s\n' "${FAILED[@]}" | jq -R . | jq -s -c .)
    printf '{"pass":%d,"fail":%d,"failed":%s}\n' "$PASS" "$FAIL" "$jf"
else
    for f in ${FAILED[@]+"${FAILED[@]}"}; do err "$f"; done
    if [[ "$FAIL" -eq 0 ]]; then
        ok "All $PASS hook cases pass"
    else
        err "$FAIL of $((PASS + FAIL)) hook cases fail"
    fi
fi

[[ "$FAIL" -eq 0 ]] && exit 0 || exit 1
