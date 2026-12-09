#!/usr/bin/env bash
# Compare the deny and ask tiers of the two harness permission configs.
# Usage: permission-parity.sh [--json]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
CLAUDE="$ROOT/.claude/settings.json"
OPENCODE="$ROOT/opencode.json"
JSON=false
[[ "${1:-}" == "--json" ]] && JSON=true

for file in "$CLAUDE" "$OPENCODE"; do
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

failed=false
[[ -n "$missing_deny" || -n "$extra_deny" || -n "$missing_ask" || -n "$extra_ask" ]] && failed=true

if [[ "$JSON" == true ]]; then
    to_json() {
        printf '%s\n' "$1" | jq -R -s 'split("\n") | map(select(length > 0))'
    }
    printf '{"status":"%s","missing_deny":%s,"extra_deny":%s,"missing_ask":%s,"extra_ask":%s}\n' \
        "$($failed && echo issues || echo clean)" \
        "$(to_json "$missing_deny")" "$(to_json "$extra_deny")" \
        "$(to_json "$missing_ask")" "$(to_json "$extra_ask")"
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
    if [[ "$failed" == false ]]; then
        ok "Deny and ask tiers agree"
    fi
fi

[[ "$failed" == false ]] && exit 0 || exit 1
