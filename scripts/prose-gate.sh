#!/usr/bin/env bash
# Prose gate: the writing rule becomes a check.
# Usage: prose-gate.sh [--changed] [--json] [--help]
#
# The always-loaded instruction tier is gated. Any hit fails.
# Lazy tier files are reported and never fail, so a passing gate stays reachable.
# The tier list lives here and nowhere else.
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
LINT="$ROOT/.claude/skills/tech-writing/scripts/tech-writing-lint.sh"
CHANGED=false; JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --changed) CHANGED=true ;;
        --json)    JSON=true ;;
        --help)
            echo "Usage: prose-gate.sh [--changed] [--json] [--help]"
            echo "  Gate the always-loaded instruction tier for prose style."
            echo "  --changed  Also report findings in changed lazy-tier files (advisory)"
            echo "  --json     Print one JSON object"
            exit 0
            ;;
        -*) err "Unknown flag: $1"; exit 1 ;;
        *)  err "Unexpected argument: $1"; exit 1 ;;
    esac
    shift
done

if [[ ! -x "$LINT" ]]; then
    err "Prose lint not found: $LINT"
    exit 1
fi

TIER=("$ROOT/AGENTS.md" "$ROOT/CLAUDE.md")
for f in "$ROOT"/.claude/rules/*.md; do [[ -f "$f" ]] && TIER+=("$f"); done

ADVISORY=()
if [[ "$CHANGED" == true ]]; then
    base="$(git -C "$ROOT" merge-base origin/main HEAD 2> /dev/null || git -C "$ROOT" rev-parse HEAD)"
    while IFS= read -r f; do
        [[ -z "$f" ]] && continue
        full="$ROOT/$f"
        [[ -f "$full" ]] || continue
        [[ "$f" == *.md ]] || continue
        [[ "$f" == AGENTS.md || "$f" == CLAUDE.md || "$f" == .claude/rules/* ]] && continue
        ADVISORY+=("$full")
    done < <(git -C "$ROOT" diff --name-only "$base" -- .claude/skills .claude/agents docs lode README.md)
    while IFS= read -r f; do
        [[ -z "$f" ]] && continue
        case "$f" in
            .claude/skills/* | .claude/agents/* | docs/* | lode/* | README.md) ADVISORY+=("$ROOT/$f") ;;
        esac
    done < <(git -C "$ROOT" ls-files --others --exclude-standard)
fi

HARD_HITS=0
ADV_HITS=0
HARD_OUT=""
ADV_OUT=""

check() {
    local out
    out="$(bash "$LINT" "$1" 2>&1)" || true
    printf '%s' "$out"
}

for f in "${TIER[@]}"; do
    [[ -f "$f" ]] || continue
    out="$(check "$f")"
    if [[ -n "$out" ]]; then
        HARD_HITS=$((HARD_HITS + $(printf '%s\n' "$out" | wc -l | tr -d ' ')))
        HARD_OUT+="$out"$'\n'
    fi
done

for f in ${ADVISORY[@]+"${ADVISORY[@]}"}; do
    out="$(check "$f")"
    if [[ -n "$out" ]]; then
        ADV_HITS=$((ADV_HITS + $(printf '%s\n' "$out" | wc -l | tr -d ' ')))
        ADV_OUT+="$out"$'\n'
    fi
done

if [[ "$JSON" == true ]]; then
    esc() { printf '%s' "$1" | awk '{gsub(/\\/,"\\\\"); gsub(/"/,"\\\""); printf "%s ", $0}'; }
    printf '{"status":"%s","tier_hits":%d,"advisory_hits":%d,"tier":"%s","advisory":"%s"}\n' \
        "$([ "$HARD_HITS" -eq 0 ] && echo ok || echo fail)" \
        "$HARD_HITS" "$ADV_HITS" "$(esc "${HARD_OUT//$ROOT\//}")" "$(esc "${ADV_OUT//$ROOT\//}")"
else
    [[ -n "$HARD_OUT" ]] && printf '%s' "${HARD_OUT//$ROOT\//}"
    if [[ -n "$ADV_OUT" ]]; then
        echo "--- advisory: changed lazy-tier files ---"
        printf '%s' "${ADV_OUT//$ROOT\//}"
    fi
    if [[ "$HARD_HITS" -eq 0 ]]; then
        ok "Instruction tier clean ($ADV_HITS advisory hits)"
    else
        err "Instruction tier has $HARD_HITS prose hits"
    fi
fi

[[ "$HARD_HITS" -eq 0 ]] && exit 0 || exit 1
