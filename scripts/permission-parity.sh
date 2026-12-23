#!/usr/bin/env bash
# Compare the deny and ask tiers of the three harness permission configs.
# Usage: permission-parity.sh [--json]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
CLAUDE="$ROOT/.claude/settings.json"
OPENCODE="$ROOT/opencode.json"
CODEX_CONFIG="$ROOT/.codex/config.toml"
CODEX_HOOKS="$ROOT/.codex/hooks.json"
CODEX_RULES_DIR="$ROOT/.codex/rules"
JSON=false
[[ "${1:-}" == "--json" ]] && JSON=true

for file in "$CLAUDE" "$OPENCODE" "$CODEX_CONFIG" "$CODEX_HOOKS"; do
    if [[ ! -f "$file" ]]; then
        err "Missing permission config: $file"
        exit 1
    fi
done

# Map a Claude rule to the opencode action:resource form.
map_claude() {
    sed -E 's/^Bash\((.*)\)$/shell:\1/; s/^Read\((.*)\)$/read:\1/; s/^Edit\((.*)\)$/edit:\1/'
}

claude_deny=$(jq -r '.permissions.deny[]?' "$CLAUDE" | map_claude | sort -u)
claude_ask=$(jq -r '.permissions.ask[]?' "$CLAUDE" | map_claude | sort -u)

opencode_deny=$(
    {
        jq -r '(.policies // [])[] | select(.effect == "deny") | .resource' "$OPENCODE"
        jq -r '(.permissions // [])[] | select(.effect == "deny") | "\(.action):\(.resource)"' "$OPENCODE"
    } | sort -u
)
opencode_ask=$(
    jq -r '(.permissions // [])[] | select(.effect == "ask") | "\(.action):\(.resource)"' "$OPENCODE" | sort -u
)

missing_deny=$(comm -23 <(printf '%s\n' "$claude_deny") <(printf '%s\n' "$opencode_deny"))
extra_deny=$(comm -13 <(printf '%s\n' "$claude_deny") <(printf '%s\n' "$opencode_deny"))
missing_ask=$(comm -23 <(printf '%s\n' "$claude_ask") <(printf '%s\n' "$opencode_ask"))
extra_ask=$(comm -13 <(printf '%s\n' "$claude_ask") <(printf '%s\n' "$opencode_ask"))

CODEX_ISSUES=()

# Normalize a Claude read glob and a Codex filesystem glob to one form.
normalize_read() {
    local pattern="$1"
    pattern="${pattern#./}"
    pattern="${pattern#**/}"
    pattern="${pattern%/**}"
    printf '%s\n' "$pattern"
}

codex_read_deny=$(
    awk -F'"' '/^"[^"]+" = "deny"/ { print $2 }' "$CODEX_CONFIG" \
        | while IFS= read -r pattern; do normalize_read "$pattern"; done \
        | sort -u
)

while IFS= read -r rule; do
    [[ -z "$rule" ]] && continue
    normalized="$(normalize_read "$rule")"
    if ! printf '%s\n' "$codex_read_deny" | grep -Fxq "$normalized"; then
        CODEX_ISSUES+=("Read deny rule missing from .codex/config.toml: $rule")
    fi
done < <(jq -r '.permissions.deny[]? | select(startswith("Read(")) | sub("^Read\\("; "") | sub("\\)$"; "")' "$CLAUDE")

codex_pre_commands=$(
    jq -r '(.hooks.PreToolUse // [])[] | .hooks[]? | .command // empty' "$CODEX_HOOKS"
)

if ! printf '%s\n' "$codex_pre_commands" | grep -Fq "/.claude/hooks/block-denied"; then
    CODEX_ISSUES+=("Bash deny hook is missing from .codex/hooks.json: block-denied")
fi

codex_prompt_prefixes=$(
    {
        rg -o --no-filename 'pattern = \[[^]]*\], decision = "prompt"' "$CODEX_RULES_DIR"/*.rules 2>/dev/null || true
    } | sed -E 's/^pattern = (\[[^]]*\]), decision = "prompt"$/\1/' | jq -c . | sort -u
)

while IFS= read -r rule; do
    [[ -z "$rule" ]] && continue
    read -ra words <<< "$rule"
    prefix=()
    for word in "${words[@]}"; do
        case "$word" in
            *'*'* | *'?'*) break ;;
            *) prefix+=("$word") ;;
        esac
    done
    [[ ${#prefix[@]} -eq 0 ]] && continue
    expected="$(printf '%s\n' "${prefix[@]}" | jq -R . | jq -s -c .)"
    if ! printf '%s\n' "$codex_prompt_prefixes" | grep -Fxq "$expected"; then
        CODEX_ISSUES+=("Ask rule missing from .codex/rules: $rule")
    fi
done < <(jq -r '.permissions.ask[]? | select(startswith("Bash(")) | sub("^Bash\\("; "") | sub("\\)$"; "")' "$CLAUDE")

if jq -e '.permissions.ask[]? | select(startswith("Edit("))' "$CLAUDE" >/dev/null 2>&1; then
    if ! printf '%s\n' "$codex_pre_commands" | grep -Fq "/.claude/hooks/block-settings-edit"; then
        CODEX_ISSUES+=("Edit ask gate is missing from .codex/hooks.json: block-settings-edit")
    fi
fi

# Codex has no Edit ask tier. block-settings-edit carries each Edit ask path,
# so every path prefix must appear in that hook.
edit_hook="$ROOT/.claude/hooks/block-settings-edit"
while IFS= read -r rule; do
    [[ -z "$rule" ]] && continue
    edit_prefix="${rule%%\**}"
    edit_prefix="${edit_prefix%/}"
    if ! grep -Fq "$edit_prefix" "$edit_hook" 2>/dev/null; then
        CODEX_ISSUES+=("Edit ask path is missing from block-settings-edit: $rule")
    fi
done < <(jq -r '.permissions.ask[]? | select(startswith("Edit(")) | sub("^Edit\\("; "") | sub("\\)$"; "")' "$CLAUDE")

failed=false
[[ -n "$missing_deny" || -n "$extra_deny" || -n "$missing_ask" || -n "$extra_ask" ]] && failed=true
[[ ${#CODEX_ISSUES[@]} -gt 0 ]] && failed=true

if [[ "$JSON" == true ]]; then
    to_json() {
        printf '%s\n' "$1" | json_lines_array
    }
    codex_json="$(printf '%s\n' ${CODEX_ISSUES[@]+"${CODEX_ISSUES[@]}"} | json_lines_array)"
    printf '{"status":"%s","missing_deny":%s,"extra_deny":%s,"missing_ask":%s,"extra_ask":%s,"codex_missing":%s}\n' \
        "$($failed && echo issues || echo clean)" \
        "$(to_json "$missing_deny")" "$(to_json "$extra_deny")" \
        "$(to_json "$missing_ask")" "$(to_json "$extra_ask")" \
        "$codex_json"
else
    if [[ -n "$missing_deny" ]]; then
        err "Deny rules missing from opencode.json:"
        printf '%s\n' "$missing_deny"
    fi
    if [[ -n "$extra_deny" ]]; then
        warn "Deny rules only in opencode.json:"
        printf '%s\n' "$extra_deny"
    fi
    if [[ -n "$missing_ask" ]]; then
        err "Ask rules missing from opencode.json:"
        printf '%s\n' "$missing_ask"
    fi
    if [[ -n "$extra_ask" ]]; then
        warn "Ask rules only in opencode.json:"
        printf '%s\n' "$extra_ask"
    fi
    if [[ ${#CODEX_ISSUES[@]} -gt 0 ]]; then
        err "Codex permission gaps:"
        printf '%s\n' "${CODEX_ISSUES[@]}"
    fi
    if [[ "$failed" == false ]]; then
        ok "Deny and ask tiers agree across all three harnesses"
    fi
fi

[[ "$failed" == false ]] && exit 0 || exit 1
