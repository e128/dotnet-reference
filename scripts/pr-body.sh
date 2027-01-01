#!/usr/bin/env bash
# Write the pull request body skeleton and the changed-file inventory, or validate a filled body.
# Usage: pr-body.sh [--base REF] [--output PATH] [--json] [--self-test] [--help]
#        pr-body.sh --validate FILE
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)" || exit 2
TOOL="$ROOT/tools/pr-body/Program.cs"

# Print one line per rule the body breaks. The attribution phrases match
# scripts/internal/commit.sh and .opencode/hooks/block-raw-commands.
validate_body() {
    local text="$1" tests revision
    if contains_real_email "$text"; then
        echo "email address: $(real_emails_in "$text" | head -n 1)"
    fi
    if printf '%s\n' "$text" | rg -qi 'claude[ -]code|generated with \[?claude|co-authored-by|anthropic'; then
        echo "tool attribution line"
    fi
    tests="$(printf '%s\n' "$text" | awk '/^## /{ on = ($0 ~ /^## Tests and Tooling[[:space:]]*$/) ; next } on')"
    if ! printf '%s\n' "$text" | rg -q '^## Tests and Tooling\s*$'; then
        echo "missing section: ## Tests and Tooling"
        return 0
    fi
    revision="$(printf '%s\n' "$tests" | rg -m1 '^Revision:' || true)"
    if [[ -z "$revision" || "$revision" == *'<!--'* ]]; then
        echo "Tests and Tooling has no filled Revision: line (commit and test scope)"
    fi
    if printf '%s\n' "$tests" | rg -q '<!--'; then
        echo "Tests and Tooling still holds a template placeholder"
    fi
}

validate_self_test() {
    local good bad fails=0
    good=$'## Executive Summary\n\nFix.\n\n## Tests and Tooling\n\nRevision: abc1234, scope ExampleTests\nTest results: 12 passed.\n'
    [[ -z "$(validate_body "$good")" ]] || { err "validate: clean body reported"; fails=1; }
    bad="${good}"$'\nGenerated with [Claude Code](https://example.com)\n'
    [[ "$(validate_body "$bad")" == *attribution* ]] || { err "validate: attribution missed"; fails=1; }
    bad="${good}"$'\nContact dev@contoso'".io"
    [[ "$(validate_body "$bad")" == *email* ]] || { err "validate: email missed"; fails=1; }
    bad=$'## Executive Summary\n\nFix.\n'
    [[ "$(validate_body "$bad")" == *"missing section"* ]] || { err "validate: missing section missed"; fails=1; }
    bad=$'## Tests and Tooling\n\nRevision: <!-- state the commit -->\n'
    [[ "$(validate_body "$bad")" == *Revision* ]] || { err "validate: placeholder revision missed"; fails=1; }
    return "$fails"
}

if [[ "${1:-}" == "--validate" ]]; then
    file="${2:-}"
    if [[ -z "$file" || ! -f "$file" ]]; then
        err "Usage: pr-body.sh --validate FILE"
        exit 2
    fi
    problems="$(validate_body "$(cat "$file")")"
    if [[ -n "$problems" ]]; then
        err "Pull request body breaks the AGENTS.md rules:"
        printf '  %s\n' "$problems"
        exit 1
    fi
    ok "Pull request body passes"
    exit 0
fi

if [[ " $* " == *" --self-test "* ]]; then
    validate_self_test || exit 1
fi

if [[ ! -f "$TOOL" ]]; then
    err "Missing tool: $TOOL"
    exit 1
fi

exec dotnet run "$TOOL" -- "$@"
