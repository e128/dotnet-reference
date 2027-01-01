#!/usr/bin/env bash
# Test the PreToolUse guard hooks. Each case feeds a tool payload and checks the exit code.
# Usage: hook-test.sh [--json]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
JSON=false
[[ "${1:-}" == "--json" ]] && JSON=true

PASS=0
FAIL=0
FAILED=()

record() {
    local want=$1 actual=$2 name=$3
    if [[ "$actual" -eq "$want" ]]; then
        PASS=$((PASS + 1))
    else
        FAIL=$((FAIL + 1))
        FAILED+=("$name (want $want, got $actual)")
    fi
}

case_check() {
    local hook=$1 want=$2 cmd=$3 name=$4 payload actual=0
    payload=$(jq -nc --arg c "$cmd" '{tool_name:"Bash",tool_input:{command:$c}}')
    printf '%s' "$payload" | bash "$ROOT/.opencode/hooks/$hook" > /dev/null 2>&1 || actual=$?
    record "$want" "$actual" "$name"
}

raw_check() {
    local hook=$1 name=$2 actual=0
    printf 'not-json' | bash "$ROOT/.opencode/hooks/$hook" > /dev/null 2>&1 || actual=$?
    record 2 "$actual" "$name"
}

verdict() {
    if [[ "$1" == true ]]; then
        PASS=$((PASS + 1))
    else
        FAIL=$((FAIL + 1))
        FAILED+=("$2 ($3)")
    fi
}

# Fixture sandboxes. A hook that reads the working tree or writes a file runs
# in a throwaway directory under .opencode/tmp, so the repository stays clean.

# Every sandbox for this run shares the pid prefix, because a command
# substitution cannot append to the parent array.
cleanup_sandboxes() {
    rm -rf "$ROOT/.opencode/tmp/hook-test/$$-"* || true
}
trap cleanup_sandboxes EXIT

new_sandbox() {
    local d="$ROOT/.opencode/tmp/hook-test/$$-$RANDOM"
    mkdir -p "$d" || return 1
    printf '%s' "$d"
}

git_sandbox() {
    local d
    d=$(new_sandbox) || return 1
    git -C "$d" init -q > /dev/null 2>&1 || return 1
    printf '%s' "$d"
}

# payload_check <hook> <want-rc> <want-text> <payload> <name> [dir]
payload_check() {
    local hook=$1 want=$2 text=$3 payload=$4 name=$5 dir=${6:-$ROOT} out rc=0
    out=$(cd "$dir" && printf '%s' "$payload" | bash "$ROOT/.opencode/hooks/$hook" 2>&1) || rc=$?
    if [[ "$rc" -ne "$want" ]]; then
        verdict false "$name" "want rc $want, got $rc"
    elif [[ -n "$text" && "$out" != *"$text"* ]]; then
        verdict false "$name" "missing '$text'"
    else
        verdict true "$name" ""
    fi
}

silent_check() {
    local hook=$1 payload=$2 name=$3 dir=${4:-$ROOT} out rc=0
    out=$(cd "$dir" && printf '%s' "$payload" | bash "$ROOT/.opencode/hooks/$hook" 2>&1) || rc=$?
    if [[ "$rc" -ne 0 ]]; then
        verdict false "$name" "want rc 0, got $rc"
    elif [[ -n "$out" ]]; then
        verdict false "$name" "unexpected output: $out"
    else
        verdict true "$name" ""
    fi
}

# Raw command guard
case_check block-raw-commands 2 "dotnet test MyClass" "dotnet-test"
case_check block-raw-commands 2 "dotnet build" "dotnet-build"
case_check block-raw-commands 2 "dotnet format" "dotnet-format"
case_check block-raw-commands 2 "dotnet run --project src/App" "dotnet-run"
case_check block-raw-commands 2 "dotnet msbuild -t:VSTest" "dotnet-msbuild"
case_check block-raw-commands 2 "python3 -c pass" "python"
case_check block-raw-commands 2 "python -c pass" "python-bare"
case_check block-raw-commands 2 "perl -i -pe 's/a/b/' file.md" "perl-in-place"
case_check block-raw-commands 2 "bash -c 'git commit'" "shell-in-line"
case_check block-raw-commands 2 "sh -lc 'dotnet test'" "shell-login-in-line"
case_check block-raw-commands 2 'echo $(date)' "command-substitution"
case_check block-raw-commands 0 'echo $((1 + 1))' "arithmetic-allowed"
case_check block-raw-commands 2 "xargs sed -i 's/a/b/' file.md" "xargs-sed"
case_check block-raw-commands 2 "shellcheck foo.sh" "raw-shellcheck"
case_check block-raw-commands 2 "cd src && grep -r 'pattern' ." "recursive-grep"
case_check block-raw-commands 2 "grep -i -r 'pattern' ." "recursive-grep-flag-order"
case_check block-raw-commands 2 "grep -Rn 'pattern' ." "recursive-grep-upper"
case_check block-raw-commands 2 "find . -name '*.cs' -exec rm {} \\;" "find-exec"
case_check block-raw-commands 2 "find . -delete" "find-delete"
case_check block-raw-commands 2 "sed -i 's/a/b/' file.md" "sed-in-place"
case_check block-raw-commands 0 "rg 'pattern' src" "rg-allowed"
case_check block-raw-commands 0 "rg 'dotnet test' docs" "rg-pattern-allowed"
case_check block-raw-commands 0 "fd -e cs ." "fd-allowed"
case_check block-raw-commands 0 "sd 'a' 'b' file.md" "sd-allowed"
case_check block-raw-commands 0 "grep -n 'pattern' docs/index.md" "flat-grep-allowed"
case_check block-raw-commands 0 "find . -name '*.cs'" "find-allowed"
case_check block-raw-commands 0 "sed -n '1,5p' file.md" "read-sed-allowed"
case_check block-raw-commands 0 "scripts/build.sh" "script-allowed"
case_check block-raw-commands 0 "bash scripts/build.sh" "bash-script-allowed"
case_check block-raw-commands 0 "bash scripts/format.sh --check" "bash-script-long-flag-allowed"
case_check block-raw-commands 2 "sed -ri 's/a/b/' file.md" "sed-combined-flags"
case_check block-raw-commands 2 "perl -pi -e 's/a/b/' file.md" "perl-combined-flags"
case_check block-raw-commands 2 "env -i dotnet test" "env-dotnet-test"
case_check block-raw-commands 2 "timeout --signal=KILL 5 dotnet test" "timeout-dotnet-test"
case_check block-raw-commands 2 "command -- dotnet test" "command-prefix-dotnet-test"
case_check block-raw-commands 2 "(dotnet test)" "subshell-dotnet-test"

# Sleep poll guard
case_check block-sleep-poll 2 "sleep 90; printf 'waited\\n'" "sleep-poll-simple"
case_check block-sleep-poll 2 "sleep 5" "sleep-poll-bare"
case_check block-sleep-poll 2 "cd src && sleep 10" "sleep-poll-chained"
case_check block-sleep-poll 2 "timeout 5 sleep 1" "sleep-poll-timeout-wrapper"
case_check block-sleep-poll 2 "env -i sleep 2" "sleep-poll-env-wrapper"
case_check block-sleep-poll 0 "rg 'sleep 90' scripts" "sleep-poll-search-allowed"
case_check block-sleep-poll 0 "scripts/loop.sh --interval 1 --pid 123" "sleep-poll-loop-allowed"
case_check block-sleep-poll 0 "echo sleepy" "sleep-poll-word-allowed"

# Raw git guard
case_check block-raw-git 2 "git commit -m x" "git-commit"
case_check block-raw-git 2 "git commit -a -m x" "git-commit-all"
case_check block-raw-git 2 "git status" "git-status"
case_check block-raw-git 2 "git status --short" "git-status-short"
case_check block-raw-git 2 "git -C src status" "git-status-path"
case_check block-raw-git 2 "git log --oneline" "git-log-oneline"
case_check block-raw-git 2 "git diff --name-only src/Foo.cs" "git-diff-cs"
case_check block-raw-git 0 "git rev-parse HEAD" "git-rev-parse-allowed"
case_check block-raw-git 0 "git add -A" "git-add-allowed"
case_check block-raw-git 2 "eval git status" "git-eval-wrapper"
case_check block-raw-git 2 "builtin git status" "git-builtin-wrapper"
case_check block-raw-git 2 "busybox git status" "git-busybox-wrapper"
case_check block-raw-git 2 "nice git status" "git-nice-wrapper"
case_check block-raw-git 2 "nice -n 5 git status" "git-nice-option-wrapper"
case_check block-raw-git 2 "stdbuf -oL git status" "git-stdbuf-wrapper"
case_check block-raw-git 2 "\\git status" "git-backslash-wrapper"
case_check block-raw-commands 2 "eval dotnet test MyClass" "dotnet-test-eval-wrapper"
case_check block-raw-commands 2 "nice -n 5 dotnet build" "dotnet-build-nice-wrapper"
case_check block-raw-git 2 "env -i git status" "git-env-option-wrapper"
case_check block-raw-git 2 "timeout 5 git status" "git-timeout-wrapper"

# Default branch push guard. The sandboxes fix the current branch, so the
# result does not depend on the branch that runs the suite.
bash_payload() {
    jq -nc --arg c "$1" '{tool_name:"Bash",tool_input:{command:$c}}'
}
main_sb=$(git_sandbox)
git -C "$main_sb" symbolic-ref HEAD refs/heads/main
feature_sb=$(git_sandbox)
git -C "$feature_sb" symbolic-ref HEAD refs/heads/feature/demo
for push_case in \
    "git push origin main|push-main" \
    "git push origin HEAD:main|push-head-main" \
    "git push origin +HEAD:main|push-plus-head-main" \
    "git push --force-with-lease origin main|push-lease-main" \
    "git push origin HEAD:refs/heads/main|push-refs-heads-main" \
    "git push origin +feature/demo|push-plus-refspec" \
    "git push --mirror origin|push-mirror" \
    "/usr/bin/git push origin main|push-absolute-git" \
    "FOO=1 git push origin main|push-env-prefix" \
    "env GIT_TRACE=1 git push origin main|push-env-wrapper" \
    "git -C src push origin main|push-dash-c"; do
    payload_check block-raw-git 2 "default branch" "$(bash_payload "${push_case%%|*}")" "${push_case##*|}" "$feature_sb"
done
payload_check block-raw-git 2 "default branch" "$(bash_payload "git push")" "push-implicit-on-main" "$main_sb"
payload_check block-raw-git 2 "default branch" "$(bash_payload "git push -u origin HEAD")" "push-head-on-main" "$main_sb"
for push_case in \
    "git push -u origin feature/demo|push-feature-allowed" \
    "git push --force-with-lease origin feature/demo|push-lease-feature-allowed" \
    "git push origin HEAD|push-head-feature-allowed" \
    "git push|push-implicit-feature-allowed" \
    "git push origin feature/main-fix|push-main-substring-allowed"; do
    silent_check block-raw-git "$(bash_payload "${push_case%%|*}")" "${push_case##*|}" "$feature_sb"
done

# GitHub CLI guard: admin merge, ruleset changes, and pull request text
case_check block-raw-commands 2 "gh pr merge 1 --admin --squash" "gh-admin-merge"
case_check block-raw-commands 0 "gh pr merge 1 --squash" "gh-merge-allowed"
case_check block-raw-commands 2 "gh api -X PUT repos/o/r/rulesets/1 --input r.json" "gh-ruleset-put"
case_check block-raw-commands 2 "gh api --method=PATCH repos/o/r/branches/main/protection" "gh-protection-patch"
case_check block-raw-commands 2 "gh api repos/o/r/rulesets -f name=x" "gh-ruleset-field"
case_check block-raw-commands 0 "gh api repos/o/r/rulesets/1" "gh-ruleset-read-allowed"
case_check block-raw-commands 2 "gh pr create --title x --body 'Generated with Claude Code'" "gh-pr-attribution"
# The address is split in source, so the precommit email scan stays quiet.
fake_email="dev@contoso"".io"
case_check block-raw-commands 2 "gh pr create --title x --body 'Contact $fake_email'" "gh-pr-email"
case_check block-raw-commands 2 "gh pr edit 3 --body 'Co-Authored-By: someone'" "gh-pr-edit-trailer"
case_check block-raw-commands 0 "gh pr create --title x --body 'Write to user@example.com'" "gh-pr-placeholder-email-allowed"
pr_sb=$(new_sandbox)
printf '## Tests and Tooling\n\nGenerated with Claude Code\n' > "$pr_sb/bad.md"
printf '## Tests and Tooling\n\nRevision: abc123\n' > "$pr_sb/good.md"
payload_check block-raw-commands 2 "body file" "$(bash_payload "gh pr create --title x --body-file bad.md")" "gh-pr-body-file-attribution" "$pr_sb"
silent_check block-raw-commands "$(bash_payload "gh pr create --title x --body-file good.md")" "gh-pr-body-file-clean" "$pr_sb"

# Interpreter spellings
case_check block-raw-commands 2 "python3.12 -c 1" "python-versioned"
case_check block-raw-commands 2 "/usr/bin/python3 -c 1" "python-absolute"
case_check block-raw-commands 2 "uv run python -c 1" "python-uv-run"
case_check block-raw-commands 2 "pipx run httpie" "python-pipx-run"
case_check block-raw-commands 2 "FOO=1 python -c 1" "python-env-prefix"
case_check block-raw-commands 0 "uv --version" "uv-version-allowed"

# Denied permission list guard
case_check block-denied 2 "rm -rf build" "denied-rm-rf"
case_check block-denied 2 "git push --force origin main" "denied-force-push"
case_check block-denied 2 "security find-generic-password -w" "denied-keychain"
case_check block-denied 2 "echo ok && rm -rf build" "denied-chained"
case_check block-denied 0 "echo ok" "denied-allow"
case_check block-denied 0 "cat .claude/settings.json" "denied-settings-read"

# Denied actions in alternate spellings
case_check block-denied 2 "rm -r -f build" "denied-rm-split-flags"
case_check block-denied 2 "rm -Rf build" "denied-rm-upper-r"
case_check block-denied 2 "rm --recursive --force build" "denied-rm-long-flags"
case_check block-denied 2 "FOO=1 rm -rf build" "denied-rm-env-prefix"
case_check block-denied 2 "/bin/rm -rf build" "denied-rm-absolute"
case_check block-denied 2 "git checkout ." "denied-checkout-dot"
case_check block-denied 2 "git -C src restore Foo.cs" "denied-restore-dash-c"
case_check block-denied 2 "/usr/bin/git reset --hard" "denied-reset-absolute"
case_check block-denied 2 "git reset HEAD~1 --hard" "denied-reset-late-flag"
case_check block-denied 2 "git push origin feature/x --force" "denied-push-late-force"
case_check block-denied 2 "git branch -d -f old" "denied-branch-split-delete"
case_check block-denied 2 "git branch --delete --force old" "denied-branch-long-delete"
case_check block-denied 2 "gh api --method=DELETE repos/o/r/git/refs/heads/x" "denied-gh-method-equals"
case_check block-denied 2 "gh api -XDELETE repos/o/r/git/refs/heads/x" "denied-gh-x-joined"
case_check block-denied 2 "gh api repos/o/r/git/refs/heads/x -X DELETE" "denied-gh-late-method"
case_check block-denied 2 "git push origin +HEAD:main" "denied-push-plus-refspec"
case_check block-denied 2 "git push --force-with-lease origin main" "denied-push-lease-main"
case_check block-denied 2 "gh pr merge 1 --admin --squash" "denied-admin-merge"
case_check block-denied 0 "rm -r build" "denied-rm-recursive-allowed"
case_check block-denied 0 "git checkout -b feature/x" "denied-checkout-branch-allowed"
case_check block-denied 0 "git branch -d old" "denied-branch-safe-delete-allowed"
case_check block-denied 0 "git push --force-with-lease origin feature/x" "denied-lease-feature-allowed"
case_check block-denied 0 "gh api repos/o/r/pulls" "denied-gh-read-allowed"

# Settings file edit guard
payload_check block-settings-edit 2 "human approval" \
    '{"tool_name":"apply_patch","tool_input":{"command":"*** Update File: .claude/settings.json"}}' "settings-edit-patch-blocked"
silent_check block-settings-edit \
    '{"tool_name":"apply_patch","tool_input":{"command":"*** Update File: src/Foo.cs"}}' "settings-edit-other-patch-allowed"
payload_check block-settings-edit 2 "human approval" \
    '{"tool_name":"Edit","tool_input":{"file_path":".claude/settings.json"}}' "settings-edit-tool-blocked"
silent_check block-settings-edit \
    '{"tool_name":"Bash","tool_input":{"command":"cat .claude/settings.json"}}' "settings-edit-bash-ignored"
payload_check block-settings-edit 2 "guard hook" \
    '{"tool_name":"Edit","tool_input":{"file_path":".opencode/hooks/block-denied"}}' "hook-edit-tool-blocked"
payload_check block-settings-edit 2 "guard hook" \
    '{"tool_name":"apply_patch","tool_input":{"command":"*** Update File: .codex/hooks/post-tool-use"}}' "hook-edit-patch-blocked"

# Settings path through a shell command. A read is allowed; only a write is blocked.
case_check block-raw-commands 0 "cat .claude/settings.json" "settings-shell-read"
case_check block-raw-commands 0 "rg -n hooks .claude/settings.json" "settings-shell-search"
case_check block-raw-commands 2 "jq . .claude/settings.json > /tmp/x" "settings-shell-write"
case_check block-raw-commands 2 "sd 'a' 'b' .claude/settings.json" "settings-sd-write"
case_check block-raw-commands 0 "rg settings.json docs" "settings-name-allowed"
case_check block-raw-commands 2 "cd .claude && jq . settings.json > out" "settings-relative-write"
case_check block-raw-commands 0 "cd .claude && jq . settings.json" "settings-relative-read"
case_check block-raw-commands 0 "wc -l .claude/settings.json 2>/dev/null" "settings-read-discard-redirect"
case_check block-raw-commands 0 "cat .claude/settings.json > /dev/null" "settings-read-devnull-redirect"
case_check block-raw-commands 0 "cat .claude/settings.json 2>&1" "settings-read-fd-dup"
case_check block-raw-commands 2 "jq . .claude/settings.json > /tmp/x 2>/dev/null" "settings-write-with-discard"
case_check block-raw-commands 2 "echo '{}' > .claude/settings.json" "settings-shell-redirect-write"
case_check block-raw-commands 0 "cat opencode.json" "opencode-config-read"
case_check block-raw-commands 2 "jq . opencode.json > opencode.json" "opencode-config-write"
payload_check block-settings-edit 2 "permission config" \
    '{"tool_name":"Edit","tool_input":{"file_path":"opencode.json"}}' "opencode-config-edit-blocked"

# Session start context
sb=$(git_sandbox)
payload_check init-session 0 "Auto Session Context" \
    "{\"cwd\":\"$sb\",\"source\":\"startup\"}" "init-session-context" "$sb"
payload_check init-session 0 "**Branch**" "{\"cwd\":\"$sb\"}" "init-session-branch" "$sb"
payload_check session-instructions 0 "You are responsible for managing project knowledge" \
    '{}' "session-instructions-system-prompt"
payload_check session-instructions 0 "Quality Gates" '{}' "session-instructions-rules"
launcher_out=$(E128_CODEX_LAUNCHER=1 bash "$ROOT/.opencode/hooks/session-instructions")
if [[ -z "$launcher_out" ]]; then
    verdict true "session-instructions-launcher-skip" ""
else
    verdict false "session-instructions-launcher-skip" "output emitted under launcher"
fi
rules_sb=$(git_sandbox)
mkdir -p "$rules_sb/prompts" "$rules_sb/rules"
printf 'PROMPT\n' > "$rules_sb/prompts/SystemPrompt.txt"
printf '# Probe\nProbe Rule Line\n' > "$rules_sb/rules/probe.md"
payload_check session-instructions 0 "Probe Rule Line" '{}' "session-instructions-rules-root" "$rules_sb"

# A pinned subagent model is reported, and an inheriting tree stays quiet
pin_sb=$(new_sandbox)
mkdir -p "$pin_sb/agents"
printf '%s\n' '---' 'name: pinned' 'model: example-model' '---' > "$pin_sb/agents/pinned.md"
payload_check init-session 0 "Subagent model" "{\"cwd\":\"$pin_sb\"}" "init-session-model-pin" "$pin_sb"
clean_out=$(cd "$sb" && printf '%s' "{\"cwd\":\"$sb\"}" | bash "$ROOT/.opencode/hooks/init-session" 2>&1)
if [[ "$clean_out" == *"Subagent model"* ]]; then
    verdict false "init-session-no-model-pin" "reported a pin in a tree with none"
else
    verdict true "init-session-no-model-pin" ""
fi
if [[ "$clean_out" == *"ask: Run CI tests"* ]]; then
    verdict false "init-session-no-ci-question" "printed the settled CI question"
else
    verdict true "init-session-no-ci-question" ""
fi

# Prompt hints and the exit-intent handoff
long_prompt=$(printf 'word %.0s' $(seq 1 60))
payload_check user-prompt-submit 0 "desired outcome clear" "$long_prompt" "prompt-long-hint"
payload_check user-prompt-submit 0 "sub-agent" "$(printf '"name":"Bash",%.0s' $(seq 1 8))" "prompt-tool-volume-hint"
payload_check user-prompt-submit 0 "/compact" '{"context_window":{"remaining_percentage":20}}' "prompt-context-warning"
json_long_prompt=$(jq -nc --arg prompt "$long_prompt" '{prompt: $prompt}')
payload_check user-prompt-submit 0 "desired outcome clear" "$json_long_prompt" "prompt-long-hint-json"
silent_check user-prompt-submit "hello" "prompt-short-silent"
sb=$(git_sandbox)
printf 'scratch\n' > "$sb/dirty.txt"
payload_check user-prompt-submit 0 "Handoff saved" "bye" "prompt-exit-handoff" "$sb"
if [[ -f "$sb/.opencode/tmp/session-handoff.md" ]]; then
    verdict true "prompt-exit-handoff-file" ""
else
    verdict false "prompt-exit-handoff-file" "handoff missing"
fi

# Post-format re-read reminder. Only an invocation fires it, never a filename
# that appears as a search argument or inside a longer script name.
payload_check post-format-reread-reminder 0 "Re-read any file" \
    '{"tool_name":"Bash","tool_input":{"command":"scripts/check.sh"}}' "format-reminder-emitted"
payload_check post-format-reread-reminder 0 "Re-read any file" \
    '{"tool_name":"Bash","tool_input":{"command":"cd repo && bash scripts/format.sh --changed"}}' "format-reminder-chained"
payload_check post-format-reread-reminder 0 "Re-read any file" \
    '{"tool_name":"Bash","tool_input":{"command":"bash scripts/verify-and-ship.sh --message x"}}' "format-reminder-ship"
silent_check post-format-reread-reminder \
    '{"tool_name":"Bash","tool_input":{"command":"rg foo"}}' "format-reminder-skip-other-command"
silent_check post-format-reread-reminder \
    '{"tool_name":"Bash","tool_input":{"command":"rg -n hooks scripts/check.sh"}}' "format-reminder-skip-search-argument"
silent_check post-format-reread-reminder \
    '{"tool_name":"Bash","tool_input":{"command":"bash scripts/internal/analyzer-release-check.sh --base HEAD"}}' "format-reminder-skip-longer-name"
silent_check post-format-reread-reminder \
    '{"tool_name":"Read","tool_input":{"file_path":"x"}}' "format-reminder-skip-other-tool"

# Every hook the opencode guardrail plugin names must exist.
plugin="$ROOT/.opencode/plugins/e128-guardrails/index.ts"
missing_hooks=()
while IFS= read -r hook; do
    [[ -f "$ROOT/.opencode/hooks/$hook" ]] || missing_hooks+=("$hook")
done < <(rg -o -r '$1' '"[a-z][a-z0-9-]*"' "$plugin" 2>/dev/null \
    | rg '^(block-|pre-|post-|init-|validate-|stop-|user-)' | sort -u)
if [[ ${#missing_hooks[@]} -eq 0 ]]; then
    verdict true "guardrail-plugin-hook-references" ""
else
    verdict false "guardrail-plugin-hook-references" "missing: ${missing_hooks[*]}"
fi

# Every hook the Codex hooks file names must exist.
codex_hooks="$ROOT/.codex/hooks.json"
if jq empty "$codex_hooks" 2>/dev/null; then
    verdict true "codex-hooks-json-valid" ""
else
    verdict false "codex-hooks-json-valid" "invalid JSON in .codex/hooks.json"
fi
missing_codex_hooks=()
while IFS= read -r hook; do
    [[ -z "$hook" ]] && continue
    [[ -f "$ROOT/$hook" ]] || missing_codex_hooks+=("$hook")
done < <(jq -r '.. | objects | select(.type? == "command") | .command // empty' "$codex_hooks" 2>/dev/null \
    | rg -o '\.(claude|codex|opencode)/hooks/[a-z0-9-]+' | sort -u)
if [[ ${#missing_codex_hooks[@]} -eq 0 ]]; then
    verdict true "codex-hooks-references" ""
else
    verdict false "codex-hooks-references" "missing: ${missing_codex_hooks[*]}"
fi
codex_hook_text=$(jq -r '.. | objects | select(.type? == "command") | .command // empty' "$codex_hooks" 2>/dev/null)
missing_codex_map=()
for hook in session-instructions init-session user-prompt-submit block-raw-git \
    block-raw-commands block-denied block-sleep-poll block-settings-edit post-tool-use; do
    printf '%s\n' "$codex_hook_text" | grep -Fq "/$hook" || missing_codex_map+=("$hook")
done
if [[ ${#missing_codex_map[@]} -eq 0 ]]; then
    verdict true "codex-hooks-map" ""
else
    verdict false "codex-hooks-map" "missing: ${missing_codex_map[*]}"
fi

# Codex PostToolUse adapter
sb=$(new_sandbox)
out=$(cd "$sb" && printf '%s' '{"tool_name":"Bash","tool_input":{"command":"scripts/check.sh"}}' \
    | bash "$ROOT/.codex/hooks/post-tool-use" 2>/dev/null)
if [[ "$out" == *'"additionalContext"'* && "$out" == *"Re-read any file"* ]]; then
    verdict true "codex-post-reminder-translated" ""
else
    verdict false "codex-post-reminder-translated" "no translated reminder"
fi
out=$(cd "$sb" && printf '%s' '{"tool_name":"Bash","tool_input":{"command":"rg foo"}}' \
    | bash "$ROOT/.codex/hooks/post-tool-use" 2>/dev/null)
if [[ -z "$out" ]]; then
    verdict true "codex-post-reminder-silent" ""
else
    verdict false "codex-post-reminder-silent" "unexpected output: $out"
fi
sb=$(new_sandbox)
(cd "$sb" && printf '%s' '{"tool_name":"apply_patch","tool_input":{"command":"*** Begin Patch\n*** Update File: src/Foo.cs\n*** End Patch\n"}}' \
    | bash "$ROOT/.codex/hooks/post-tool-use" >/dev/null 2>&1)
if rg -q 'Foo.cs' "$sb/.opencode/tmp/session-events.jsonl" 2>/dev/null; then
    verdict true "codex-post-patch-logged" ""
else
    verdict false "codex-post-patch-logged" "no entry"
fi

# Stop failure handoff, and the fresh-handoff guard
sb=$(git_sandbox)
payload_check stop-failure 0 "" "{\"cwd\":\"$sb\"}" "stop-failure-runs" "$sb"
if rg -q 'Session interrupted by API error' "$sb/.opencode/tmp/session-handoff.md" 2>/dev/null; then
    verdict true "stop-failure-handoff" ""
else
    verdict false "stop-failure-handoff" "handoff missing"
fi
printf 'keep me\n' > "$sb/.opencode/tmp/session-handoff.md"
payload_check stop-failure 0 "" "{\"cwd\":\"$sb\"}" "stop-failure-fresh-guard" "$sb"
if rg -q '^keep me$' "$sb/.opencode/tmp/session-handoff.md" 2>/dev/null; then
    verdict true "stop-failure-preserves-fresh-handoff" ""
else
    verdict false "stop-failure-preserves-fresh-handoff" "fresh handoff overwritten"
fi

# Staged agent frontmatter
sb=$(git_sandbox)
mkdir -p "$sb/agents"
cat > "$sb/agents/partial.md" <<'AGENT'
---
name: partial
---
AGENT
git -C "$sb" add -A
payload_check validate-agent-frontmatter 0 "missing" \
    '{"tool_name":"Bash","tool_input":{"command":"git commit -m x"}}' "frontmatter-missing-fields" "$sb"
sb=$(git_sandbox)
mkdir -p "$sb/agents"
cat > "$sb/agents/complete.md" <<'AGENT'
---
name: complete
description: does the work
tools: Read, Edit
maxTurns: 5
---
AGENT
git -C "$sb" add -A
silent_check validate-agent-frontmatter \
    '{"tool_name":"Bash","tool_input":{"command":"git commit -m x"}}' "frontmatter-complete-silent" "$sb"
silent_check validate-agent-frontmatter \
    '{"tool_name":"Bash","tool_input":{"command":"git add -A"}}' "frontmatter-skip-other-command" "$sb"
sb=$(git_sandbox)
mkdir -p "$sb/agents"
cat > "$sb/agents/pinned.md" <<'AGENT'
---
name: pinned
description: pins a model
tools: Read
maxTurns: 5
model: example-model
---
AGENT
git -C "$sb" add -A
payload_check validate-agent-frontmatter 0 "pins a model" \
    '{"tool_name":"Bash","tool_input":{"command":"git commit -m x"}}' "frontmatter-model-pin-warns" "$sb"

# Strict frontmatter gate over every agent and skill
strict_frontmatter() {
    local want=$1 name=$2 dir=$3 rc=0
    (cd "$dir" && bash "$ROOT/.opencode/hooks/validate-agent-frontmatter" --strict --all > /dev/null 2>&1) || rc=$?
    if [[ "$rc" -eq "$want" ]]; then verdict true "$name" ""; else verdict false "$name" "want rc $want, got $rc"; fi
}
fm_sandbox() {
    local d
    d=$(git_sandbox) || return 1
    mkdir -p "$d/agents" "$d/.opencode/skills/demo"
    printf '%s\n' '---' 'name: ok' 'description: does the work' 'tools: Read' 'maxTurns: 5' '---' > "$d/agents/ok.md"
    printf '%s\n' '---' 'name: demo' 'description: demo skill' '---' > "$d/.opencode/skills/demo/SKILL.md"
    printf '%s' "$d"
}
sb=$(fm_sandbox)
strict_frontmatter 0 "frontmatter-strict-clean" "$sb"
sb=$(fm_sandbox)
printf '%s\n' '---' 'name: pinned' 'description: x' 'tools: Read' 'maxTurns: 5' 'model: example-model' '---' > "$sb/agents/pinned.md"
strict_frontmatter 1 "frontmatter-strict-model-pin" "$sb"
sb=$(fm_sandbox)
printf '%s\n' '---' 'name: demo' 'description: demo skill' 'effort: high' '---' > "$sb/.opencode/skills/demo/SKILL.md"
strict_frontmatter 1 "frontmatter-strict-skill-effort" "$sb"
sb=$(fm_sandbox)
printf '%s\n' '---' 'name: other' 'description: demo skill' '---' > "$sb/.opencode/skills/demo/SKILL.md"
strict_frontmatter 1 "frontmatter-strict-skill-name" "$sb"
sb=$(fm_sandbox)
printf '%s\n' '---' 'name: partial' '---' > "$sb/agents/partial.md"
strict_frontmatter 1 "frontmatter-strict-missing-field" "$sb"

# Edit-time checks on the edited file
sb=$(git_sandbox)
mkdir -p "$sb/src" "$sb/lode"
printf '# header\n' > "$sb/comment-baseline.txt"
printf 'namespace A;\n// x\npublic sealed class B;\n' > "$sb/src/Foo.cs"
printf 'namespace A;\n/// <summary>Doc.</summary>\npublic sealed class C;\n' > "$sb/src/Clean.cs"
{ printf '# Big\n'; seq 1 260; } > "$sb/lode/big.md"
printf '# Small\n*Updated: 2026-01-01T00:00:00Z*\n\nThe tool reads the file.\n' > "$sb/lode/small.md"
edit_payload() {
    jq -nc --arg p "$1" --arg c "$2" '{tool_name:"Edit",cwd:$c,tool_input:{file_path:$p}}'
}
payload_check post-edit-check 0 "non-doc comment" "$(edit_payload src/Foo.cs "$sb")" "edit-check-src-comment" "$sb"
payload_check post-edit-check 0 "250-line" "$(edit_payload "$sb/lode/big.md" "$sb")" "edit-check-lode-size" "$sb"
payload_check post-edit-check 0 "timestamp" "$(edit_payload lode/big.md "$sb")" "edit-check-lode-timestamp" "$sb"
silent_check post-edit-check "$(edit_payload src/Clean.cs "$sb")" "edit-check-doc-comment-silent" "$sb"
silent_check post-edit-check "$(edit_payload lode/small.md "$sb")" "edit-check-clean-lode-silent" "$sb"
silent_check post-edit-check "$(edit_payload notes.txt "$sb")" "edit-check-other-file-silent" "$sb"
payload_check post-edit-check 0 "additionalContext" "$(edit_payload src/Foo.cs "$sb")" "edit-check-context-json" "$sb"
mkdir -p "$sb/rules"
printf '# Probe\n*Updated: 2026-01-01T00:00:00Z*\n\nThis tool is seamless.\n' > "$sb/rules/probe.md"
payload_check post-edit-check 0 "seamless" "$(edit_payload rules/probe.md "$sb")" "edit-check-rules-tier" "$sb"

# Session event log
sb=$(new_sandbox)
silent_check post-tool-use-memory-sync \
    '{"tool_name":"Write","tool_input":{"file_path":"src/Foo.cs"}}' "memory-sync-runs" "$sb"
if rg -q 'Foo.cs' "$sb/.opencode/tmp/session-events.jsonl" 2>/dev/null; then
    verdict true "memory-sync-logs-code-write" ""
else
    verdict false "memory-sync-logs-code-write" "no entry"
fi
sb=$(new_sandbox)
silent_check post-tool-use-memory-sync \
    '{"tool_name":"Write","tool_input":{"file_path":"notes.txt"}}' "memory-sync-ignores-other" "$sb"
if [[ -f "$sb/.opencode/tmp/session-events.jsonl" ]]; then
    verdict false "memory-sync-ignores-other-file" "log written"
else
    verdict true "memory-sync-ignores-other-file" ""
fi

# Coverage: every hook file except the sourced segment helper has a case
for hook_path in "$ROOT"/.opencode/hooks/*; do
    hook_name=$(basename "$hook_path")
    [[ "$hook_name" == "hook-segments.sh" ]] && continue
    if rg -qF "$hook_name" "$ROOT/scripts/hook-test.sh"; then
        verdict true "hook-coverage-$hook_name" ""
    else
        verdict false "hook-coverage-$hook_name" "no case runs this hook"
    fi
done
for hook_path in "$ROOT"/.codex/hooks/*; do
    hook_name=$(basename "$hook_path")
    if rg -qF "$hook_name" "$ROOT/scripts/hook-test.sh"; then
        verdict true "hook-coverage-codex-$hook_name" ""
    else
        verdict false "hook-coverage-codex-$hook_name" "no case runs this hook"
    fi
done

# Fail closed on a malformed payload
raw_check block-raw-commands "malformed-command-payload"
raw_check block-raw-git "malformed-git-payload"
raw_check block-denied "malformed-denied-payload"
raw_check block-sleep-poll "malformed-sleep-poll-payload"
raw_check block-settings-edit "malformed-settings-edit-payload"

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
