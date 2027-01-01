#!/usr/bin/env bash
# Compare the instruction, MCP, skill, and launcher setup across all three harnesses.
# Usage: harness-parity.sh [--json]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
CLAUDE_MCP="$ROOT/.mcp.json"
OPENCODE="$ROOT/opencode.json"
CODEX_CONFIG="$ROOT/.codex/config.toml"
CODEX_HOOKS="$ROOT/.codex/hooks.json"
AGENTS_MD="$ROOT/AGENTS.md"
CODEX_LAUNCHER="$ROOT/scripts/dotnet-reference-codex.sh"
RULES_DIR="$ROOT/rules"
RULES_SHIM="$ROOT/.claude/rules"
SKILLS_DIR="$ROOT/.opencode/skills"
AGENTS_DIR="$ROOT/agents"
JSON=false
[[ "${1:-}" == "--json" ]] && JSON=true

for file in "$CLAUDE_MCP" "$OPENCODE" "$CODEX_CONFIG" "$CODEX_HOOKS" "$AGENTS_MD" "$CODEX_LAUNCHER"; do
    if [[ ! -f "$file" ]]; then
        err "Missing harness file: $file"
        exit 1
    fi
done

ISSUES=()

# MCP: every harness must start Roslynk with the same argv.
claude_mcp=$(jq -c '[.mcpServers.roslynk.command] + .mcpServers.roslynk.args' "$CLAUDE_MCP" 2>/dev/null) || claude_mcp=""
opencode_mcp=$(jq -c '.mcp.servers.roslynk.command' "$OPENCODE" 2>/dev/null) || opencode_mcp=""
codex_command=$(awk '
    /^\[mcp_servers\.roslynk\]/ { in_section = 1; next }
    /^\[/ { in_section = 0 }
    in_section && $0 ~ /^command[[:space:]]*=/ { sub(/^[^=]*=[[:space:]]*/, ""); print; exit }
' "$CODEX_CONFIG")
codex_args=$(awk '
    /^\[mcp_servers\.roslynk\]/ { in_section = 1; next }
    /^\[/ { in_section = 0 }
    in_section && $0 ~ /^args[[:space:]]*=/ { sub(/^[^=]*=[[:space:]]*/, ""); print; exit }
' "$CODEX_CONFIG")
codex_mcp=""
if [[ -n "$codex_command" && -n "$codex_args" ]]; then
    codex_mcp=$(jq -cn --argjson command "$codex_command" --argjson args "$codex_args" '[$command] + $args' 2>/dev/null) || codex_mcp=""
fi

if [[ -z "$claude_mcp" || "$claude_mcp" == "null" ]]; then
    ISSUES+=("Roslynk MCP server is missing from .mcp.json")
fi
if [[ -z "$opencode_mcp" || "$opencode_mcp" == "null" ]]; then
    ISSUES+=("Roslynk MCP server is missing from opencode.json")
fi
if [[ -z "$codex_mcp" || "$codex_mcp" == "null" ]]; then
    ISSUES+=("Roslynk MCP server is missing from .codex/config.toml")
fi
if [[ -n "$claude_mcp" && -n "$opencode_mcp" && "$claude_mcp" != "$opencode_mcp" ]]; then
    ISSUES+=("Claude MCP command differs from opencode.json: $claude_mcp vs $opencode_mcp")
fi
if [[ -n "$opencode_mcp" && -n "$codex_mcp" && "$opencode_mcp" != "$codex_mcp" ]]; then
    ISSUES+=("Codex MCP command differs from opencode.json: $codex_mcp vs $opencode_mcp")
fi

# Instructions: every harness must load AGENTS.md, the Lode prompt, and core rules.
if [[ -e "$ROOT/CLAUDE.md" ]]; then
    ISSUES+=("CLAUDE.md must stay removed; AGENTS.md owns the instructions")
fi
if ! jq -e '(.instructions // []) as $i | (($i | index("prompts/SystemPrompt.txt")) != null) and (($i | index("rules/*.md")) != null)' "$OPENCODE" >/dev/null 2>&1; then
    ISSUES+=("opencode.json instructions omit prompts/SystemPrompt.txt or rules/*.md")
fi
if ! grep -Fq 'load_system_prompt' "$CODEX_LAUNCHER"; then
    ISSUES+=("Codex launcher does not load prompts/SystemPrompt.txt")
fi
if ! grep -Fq '../rules' "$CODEX_LAUNCHER"; then
    ISSUES+=("Codex launcher does not load rules/*.md")
fi
if ! grep -Fq 'rules/*.md' "$ROOT/.opencode/hooks/session-instructions"; then
    ISSUES+=("session-instructions hook does not load rules/*.md")
fi
codex_session_commands=$(jq -r '(.hooks.SessionStart // [])[] | .hooks[]? | .command // empty' "$CODEX_HOOKS" 2>/dev/null || true)
if ! printf '%s\n' "$codex_session_commands" | grep -Fq '/.opencode/hooks/session-instructions'; then
    ISSUES+=("Codex SessionStart hook does not load the shared instructions")
fi
if ! printf '%s\n' "$codex_session_commands" | grep -Fq '/.opencode/hooks/init-session'; then
    ISSUES+=("Codex SessionStart hook does not run init-session")
fi

# Rules: one canonical directory, a Claude discovery symlink, and a pointer for
# every rule file in an instruction root.
if [[ ! -d "$RULES_DIR" || -L "$RULES_DIR" ]]; then
    ISSUES+=("rules/ must be a real directory")
fi
if [[ -L "$RULES_SHIM" ]]; then
    rules_target=$(readlink "$RULES_SHIM")
    if [[ "$rules_target" != "../rules" ]]; then
        ISSUES+=(".claude/rules must point to ../rules, got $rules_target")
    fi
else
    ISSUES+=(".claude/rules must be a symlink to ../rules")
fi
if [[ -d "$RULES_DIR" ]]; then
    rule_count=0
    for rule in "$RULES_DIR"/*.md; do
        [[ -f "$rule" ]] || continue
        rule_count=$((rule_count + 1))
        rule_name=$(basename "$rule")
        if ! grep -Fq "rules/$rule_name" "$AGENTS_MD" 2>/dev/null; then
            ISSUES+=("rules/$rule_name has no pointer in AGENTS.md")
        fi
    done
    if [[ "$rule_count" -eq 0 ]]; then
        ISSUES+=("rules/ has no rule files")
    fi
fi

# Skills and agents: opencode-native directories are canonical. Claude Code
# and Codex read them through symlinks.
if [[ ! -d "$SKILLS_DIR" || -L "$SKILLS_DIR" ]]; then
    ISSUES+=(".opencode/skills must be a real directory")
fi
for link in .claude/skills .agents/skills; do
    if [[ -L "$ROOT/$link" ]]; then
        target=$(readlink "$ROOT/$link")
        if [[ "$target" != "../.opencode/skills" ]]; then
            ISSUES+=("$link must point to ../.opencode/skills, got $target")
        fi
    else
        ISSUES+=("$link must be a symlink to ../.opencode/skills")
    fi
done
if [[ ! -d "$AGENTS_DIR" || -L "$AGENTS_DIR" ]]; then
    ISSUES+=("agents/ must be a real directory")
fi
if [[ -L "$ROOT/.claude/agents" ]]; then
    agents_target=$(readlink "$ROOT/.claude/agents")
    if [[ "$agents_target" != "../agents" ]]; then
        ISSUES+=(".claude/agents must point to ../agents, got $agents_target")
    fi
else
    ISSUES+=(".claude/agents must be a symlink to ../agents")
fi

# Launchers: each harness has its own executable entry point.
for launcher in dotnet-reference.sh dotnet-reference-go.sh dotnet-reference-oc.sh dotnet-reference-codex.sh; do
    if [[ ! -x "$ROOT/scripts/$launcher" ]]; then
        ISSUES+=("Launcher is missing or not executable: scripts/$launcher")
    fi
done

# Codex permissions profile: the shared read and shell deny rules depend on it.
if ! grep -Eq '^[[:space:]]*default_permissions[[:space:]]*=' "$CODEX_CONFIG"; then
    ISSUES+=(".codex/config.toml does not set default_permissions")
fi
if ! grep -Eq '^[[:space:]]*\[permissions\.' "$CODEX_CONFIG"; then
    ISSUES+=(".codex/config.toml does not define a permissions profile")
fi

if [[ "$JSON" == true ]]; then
    issues_json=$(printf '%s\n' ${ISSUES[@]+"${ISSUES[@]}"} | json_lines_array)
    printf '{"status":"%s","issues":%d,"details":%s}\n' \
        "$([[ ${#ISSUES[@]} -eq 0 ]] && echo clean || echo issues)" \
        "${#ISSUES[@]}" "$issues_json"
else
    if [[ ${#ISSUES[@]} -gt 0 ]]; then
        err "Harness parity gaps:"
        printf '%s\n' "${ISSUES[@]}"
    else
        ok "Instruction, MCP, skill, and launcher parity holds across all three harnesses"
    fi
fi

[[ ${#ISSUES[@]} -eq 0 ]] && exit 0 || exit 1
