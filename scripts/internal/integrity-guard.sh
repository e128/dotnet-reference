#!/usr/bin/env bash
# Change-integrity guard. Blocks deleted test coverage, protected-file deletion,
# analyzer severity weakening, workflow gate removal, and permission weakening.
# Usage: integrity-guard.sh [--staged | --base REF] [--json] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

MODE=staged
BASE=""
JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --staged) MODE=staged ;;
        --base)
            MODE=base
            shift
            BASE="${1:-}"
            ;;
        --json) JSON=true ;;
        --help)
            echo "Usage: integrity-guard.sh [--staged | --base REF] [--json]"
            echo "  Block changes that remove test coverage or weaken a guardrail."
            echo ""
            echo "Checks:"
            echo "  - a deleted test file that held test attributes"
            echo "  - a net decrease in test attribute lines"
            echo "  - deletion of a protected file"
            echo "  - a weakened or removed analyzer severity"
            echo "  - removal of a critical gate command from a workflow"
            echo "  - a dangerous workflow trigger or blanket permission"
            echo "  - removal of a permission deny rule"
            echo ""
            echo "Options:"
            echo "  --staged     Inspect the staged diff (the precommit path)"
            echo "  --base REF   Inspect the working tree against REF"
            echo "  --json       Print one JSON object"
            exit 0
            ;;
        -*) err "Unknown flag: $1"; exit 2 ;;
        *) err "Unexpected argument: $1"; exit 2 ;;
    esac
    shift
done

if [[ "$MODE" == base && -z "$BASE" ]]; then
    err "--base requires a ref"
    exit 2
fi

ROOT="$(find_repo_root)" || exit 2
cd "$ROOT" || exit 2

if [[ "$MODE" == base ]]; then
    if ! git rev-parse --verify -q "$BASE^{commit}" > /dev/null; then
        err "Cannot resolve base ref: $BASE"
        exit 2
    fi
    DIFF=(git diff -M "$BASE")
    NAME_STATUS="$(git diff -M --name-status "$BASE")"
    mapfile -t UNTRACKED < <(git ls-files --others --exclude-standard)
    DELETED_REF="$BASE"
else
    DIFF=(git diff --cached -M)
    NAME_STATUS="$(git diff --cached -M --name-status)"
    UNTRACKED=()
    DELETED_REF="HEAD"
fi

FINDINGS=()
PROTECTED_CHANGED=()

add_finding() {
    FINDINGS+=("$1")
}

is_test_path() {
    local path="$1"
    [[ "$path" =~ (^|/)tests?/ ]] || [[ "$path" == *Tests.cs ]] || [[ "$path" == *.Tests.cs ]]
}

ATTR_RE='\[[[:space:]]*(Fact|Theory|Test|TestCase|TestCaseSource|InlineData|MemberData|ClassData)([[:space:]]*\(|\]|,)'

count_attrs() {
    grep -cE "$ATTR_RE" || true
}

count_file_attrs() {
    local path="$1"
    local count
    count="$(count_attrs < "$path")"
    printf '%s\n' "$count"
}

count_diff_attrs() {
    local path="$1" side="$2" text count
    text="$("${DIFF[@]}" -U0 -- "$path" 2>/dev/null)" || text=""
    if [[ "$side" == "+" ]]; then
        count="$(printf '%s\n' "$text" | grep -E '^\+[^+]' | grep -cE "$ATTR_RE" || true)"
    else
        count="$(printf '%s\n' "$text" | grep -E '^-[^-]' | grep -cE "$ATTR_RE" || true)"
    fi
    printf '%s\n' "$count"
}

deleted_has_attrs() {
    local path="$1" count
    count="$(git show "$DELETED_REF:$path" 2>/dev/null | count_attrs)"
    (( count > 0 ))
}

sev_rank() {
    case "$1" in
        error) printf '4' ;;
        warning) printf '3' ;;
        suggestion) printf '2' ;;
        silent) printf '1' ;;
        none) printf '0' ;;
        *) printf '%s' '-1' ;;
    esac
}

current_content() {
    local path="$1"
    if [[ "$MODE" == staged ]]; then
        git show ":$path" 2>/dev/null
    else
        cat "$path" 2>/dev/null
    fi
}

declare -A STATUS_OF=()
declare -A OLD_OF=()
declare -A UNTRACKED_SET=()
declare -A SEEN=()
CHANGED_PATHS=()
DELETED_PATHS=()

while IFS=$'\t' read -r status rest; do
    [[ -z "$status" ]] && continue
    case "$status" in
        R* | C*)
            old="${rest%%$'\t'*}"
            new="${rest#*$'\t'}"
            CHANGED_PATHS+=("$old" "$new")
            OLD_OF["$old"]=1
            STATUS_OF["$new"]="$status"
            ;;
        D)
            CHANGED_PATHS+=("$rest")
            DELETED_PATHS+=("$rest")
            STATUS_OF["$rest"]=D
            ;;
        *)
            CHANGED_PATHS+=("$rest")
            STATUS_OF["$rest"]="$status"
            ;;
    esac
done <<< "$NAME_STATUS"

for path in "${UNTRACKED[@]}"; do
    CHANGED_PATHS+=("$path")
    UNTRACKED_SET["$path"]=1
    STATUS_OF["$path"]=A
done

ADDED=0
REMOVED=0
DELETED_TESTS=()

for path in "${CHANGED_PATHS[@]}"; do
    [[ -n "${SEEN[$path]:-}" ]] && continue
    SEEN["$path"]=1
    is_test_path "$path" || continue
    [[ -n "${OLD_OF[$path]:-}" ]] && continue

    local_count=0
    if [[ -n "${UNTRACKED_SET[$path]:-}" ]]; then
        local_count="$(count_file_attrs "$path")"
        ADDED=$((ADDED + local_count))
        continue
    fi

    local_count="$(count_diff_attrs "$path" +)"
    ADDED=$((ADDED + local_count))
    local_count="$(count_diff_attrs "$path" -)"
    REMOVED=$((REMOVED + local_count))
done

for path in "${DELETED_PATHS[@]}"; do
    is_test_path "$path" || continue
    if deleted_has_attrs "$path"; then
        DELETED_TESTS+=("$path")
    fi
done

if (( REMOVED > ADDED )); then
    message="test coverage removed: $REMOVED test attribute line(s) removed, $ADDED added"
    if (( ${#DELETED_TESTS[@]} > 0 )); then
        message+=" (deleted: ${DELETED_TESTS[*]})"
    fi
    add_finding "$message"
fi

PROTECTED_PATHS=(
    ".agents/skills"
    ".claude/settings.json"
    ".codex/config.toml"
    ".codex/hooks.json"
    ".codex/rules/ask.rules"
    ".editorconfig"
    ".globalconfig"
    ".gitleaks.toml"
    ".mcp.json"
    "BannedSymbols.txt"
    "Directory.Build.props"
    "Directory.Build.targets"
    "E128.Reference.slnx"
    "coverage.config.xml"
    "global.json"
    "nuget.config"
    "opencode.json"
)

is_protected() {
    local path="$1" protected
    for protected in "${PROTECTED_PATHS[@]}"; do
        [[ "$path" == "$protected" ]] && return 0
    done
    [[ "$path" == ".github/workflows/"* ]]
}

declare -A SEEN_PROTECTED=()
for path in "${CHANGED_PATHS[@]}"; do
    is_protected "$path" || continue
    [[ -n "${SEEN_PROTECTED[$path]:-}" ]] && continue
    SEEN_PROTECTED["$path"]=1
    PROTECTED_CHANGED+=("$path")
    if [[ "${STATUS_OF[$path]:-}" == D ]]; then
        add_finding "protected file deleted: $path"
    fi
done

declare -A OLD_SEV=()
declare -A NEW_SEV=()
for path in .globalconfig .editorconfig; do
    [[ -n "${STATUS_OF[$path]:-}" ]] || continue
    while IFS= read -r line; do
        case "$line" in
            -* | +*)
                key="${line:1}"
                key="${key#"${key%%[![:space:]]*}"}"
                if [[ "$key" =~ ^(dotnet_diagnostic\.[A-Za-z0-9]+\.severity|dotnet_analyzer_diagnostic\.[^[:space:]]+\.severity)[[:space:]]*=[[:space:]]*(error|warning|suggestion|silent|none) ]]; then
                    severity_key="${BASH_REMATCH[1]}"
                    severity_value="${BASH_REMATCH[2]}"
                    case "$line" in
                        -*) OLD_SEV["$severity_key"]="$severity_value" ;;
                        +*) NEW_SEV["$severity_key"]="$severity_value" ;;
                    esac
                fi
                ;;
        esac
    done < <("${DIFF[@]}" -U0 -- "$path" 2>/dev/null)
done

for severity_key in "${!OLD_SEV[@]}"; do
    old_value="${OLD_SEV[$severity_key]}"
    old_rank="$(sev_rank "$old_value")"
    new_value="${NEW_SEV[$severity_key]:-}"
    if [[ -z "$new_value" ]]; then
        if (( old_rank >= 3 )); then
            add_finding "analyzer severity removed: $severity_key was $old_value"
        fi
        continue
    fi
    new_rank="$(sev_rank "$new_value")"
    if (( new_rank < old_rank )); then
        add_finding "analyzer severity weakened: $severity_key $old_value -> $new_value"
    fi
done

CRITICAL_RE='(dotnet test|scripts/check\.sh|scripts/ci\.sh|gitleaks|coverage-areas\.sh|analyzer-release-check\.sh|rule-count\.sh|prose-gate\.sh|lint-shell\.sh|hook-test\.sh|permission-parity\.sh|harness-parity\.sh|opencode-agents\.sh|codex-agents\.sh|integrity-guard\.sh)'

for path in "${PROTECTED_CHANGED[@]}"; do
    [[ "$path" == ".github/workflows/"* ]] || continue
    workflow_text="$("${DIFF[@]}" -U0 -- "$path" 2>/dev/null)" || workflow_text=""
    while IFS= read -r removed_line; do
        [[ -z "$removed_line" ]] && continue
        if ! printf '%s\n' "$workflow_text" | grep -Fxq "+$removed_line"; then
            add_finding "workflow gate removed in $path: $removed_line"
        fi
    done < <(printf '%s\n' "$workflow_text" | grep -E '^-' | grep -vE '^---' | sed 's/^-//' | grep -E "$CRITICAL_RE" || true)
    if printf '%s\n' "$workflow_text" | grep -qE '^\+.*pull_request_target'; then
        add_finding "workflow gained pull_request_target in $path"
    fi
    if printf '%s\n' "$workflow_text" | grep -qE '^\+[[:space:]]*permissions:[[:space:]]*write-all'; then
        add_finding "workflow gained blanket write permissions in $path"
    fi
done

check_deny_removal() {
    local path="$1" filter="$2" old_rules new_rules rule
    [[ -n "${STATUS_OF[$path]:-}" ]] || return 0
    old_rules="$(git show "$DELETED_REF:$path" 2>/dev/null | jq -r "$filter" 2>/dev/null | sort -u)" || old_rules=""
    new_rules="$(current_content "$path" | jq -r "$filter" 2>/dev/null | sort -u)" || new_rules=""
    while IFS= read -r rule; do
        [[ -z "$rule" ]] && continue
        if printf '%s\n' "$new_rules" | grep -Fxq "$rule"; then
            continue
        fi
        # A narrowed glob keeps the rule nameable, so a policy can split a broad
        # deny into exact forms without tripping the removal gate.
        local prefix=${rule%%\**}
        if [[ "$prefix" != "$rule" ]] && printf '%s\n' "$new_rules" | awk -v p="$prefix" 'index($0, p) == 1 { found = 1 } END { exit !found }'; then
            continue
        fi
        add_finding "permission deny rule removed from $path: $rule"
    done <<< "$old_rules"
}

check_deny_removal ".claude/settings.json" '.permissions.deny[]?'
check_deny_removal "opencode.json" '(.permissions[]? | select(.effect == "deny") | .resource), (.policies[]? | select(.effect == "deny") | .resource)'

json_array() {
    if (( $# == 0 )); then
        printf '[]'
    else
        printf '%s\n' "$@" | jq -R . | jq -s -c .
    fi
}

if (( ${#FINDINGS[@]} == 0 )); then
    if [[ "$JSON" == true ]]; then
        printf '{"status":"ok","findings":0,"protected_changed":%s,"details":[]}\n' \
            "$(json_array "${PROTECTED_CHANGED[@]}")"
    else
        ok "Change integrity guard passed"
    fi
    exit 0
fi

if [[ "$JSON" == true ]]; then
    printf '{"status":"fail","findings":%d,"protected_changed":%s,"details":%s}\n' \
        "${#FINDINGS[@]}" \
        "$(json_array "${PROTECTED_CHANGED[@]}")" \
        "$(json_array "${FINDINGS[@]}")"
else
    err "Change integrity guard found ${#FINDINGS[@]} issue(s):"
    for finding in "${FINDINGS[@]}"; do
        printf '  %s\n' "$finding"
    done
fi

exit 1
