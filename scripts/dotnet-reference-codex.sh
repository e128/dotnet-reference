#!/usr/bin/env bash
# Lode-enabled codex launcher. Codex has no --append-system-prompt flag, so the
# charter from prompts/SystemPrompt.txt and the core rules from .claude/rules/
# are passed as the developer_instructions config override. That appends them
# as a developer message alongside codex's base instructions. AGENTS.md still
# loads as usual. Runs against Ollama directly via codex's built-in --oss
# provider; the default model matches dotnet-reference.sh, overridable with
# -m/--model.
# Usage: dotnet-reference-codex.sh [CODEX_ARGS...]

source "$(dirname "${BASH_SOURCE[0]}")/lode-lib.sh"

prompt="$(load_system_prompt)" || exit 1
rules_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.claude/rules" && pwd)"
for rule in "$rules_dir"/*.md; do
    [[ -f "$rule" ]] || continue
    prompt+=$'\n\n'"$(<"$rule")"
done

# Escape for a TOML basic string: codex parses -c values as TOML.
escaped=${prompt//\\/\\\\}
escaped=${escaped//\"/\\\"}
escaped=${escaped//$'\r'/\\r}
escaped=${escaped//$'\n'/\\n}
escaped=${escaped//$'\t'/\\t}

model_given=false
for a in "$@"; do
    case "$a" in
        -m|--model|--model=*) model_given=true ;;
    esac
done

args=(--oss --local-provider ollama)
[[ "$model_given" == true ]] || args+=(--model deepseek-v4.1-flash:1214-cloud)

# The launcher injects the instructions, so the SessionStart hook skips them.
export E128_CODEX_LAUNCHER=1

exec codex "${args[@]}" -c "developer_instructions=\"$escaped\"" "$@"
