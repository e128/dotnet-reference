#!/usr/bin/env bash
# Prose gate: the writing rule becomes a check.
# Usage: prose-gate.sh [--changed] [--json] [--help]
#
# The always-loaded instruction tier is gated. Any hit fails.
# Lazy tier files are reported and never fail, so a passing gate stays reachable.
# The tier list and the tier line budget live here and nowhere else.
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
LINT="$ROOT/.claude/skills/tech-writing/scripts/tech-writing-lint.sh"
CHANGED=false; JSON=false; MAX_LINES=530

while [[ $# -gt 0 ]]; do
    case "$1" in
        --changed) CHANGED=true ;;
        --json)    JSON=true ;;
        --max-lines) MAX_LINES="$2"; shift ;;
        --help)
            echo "Usage: prose-gate.sh [--changed] [--json] [--max-lines N] [--help]"
            echo "  Gate the always-loaded instruction tier for prose style."
            echo "  --changed    Also report findings in changed lazy-tier files (advisory)"
            echo "  --max-lines  Fail when the tier exceeds N lines (default 530)"
            echo "  --json       Print one JSON object"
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

# The shared bootstrap prompt loads on every harness. It joins the style lint
# and the duplicate scan. Its own line ceiling keeps it out of the tier budget.
PROMPT="$ROOT/prompts/SystemPrompt.txt"
PROMPT_MAX_LINES=257
SCAN=("${TIER[@]}")
[[ -f "$PROMPT" ]] && SCAN+=("$PROMPT")

ADVISORY=()
if [[ "$CHANGED" == true ]]; then
    base="$(merge_base_or_head "$(default_base_ref)")"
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

# A phrase that repeats across tier files has two owners. One owner and a
# pointer cost fewer tokens and cannot drift.
duplicate_phrases() {
    awk -v n=8 -v root="$ROOT/" '
        function flush(   i, phrase) {
            phrase = ""
            for (i = 1; i <= n; i++) { phrase = phrase (i > 1 ? " " : "") win[i] }
            if (phrase ~ /(^| )(md|sh|cs|json|yml|yaml|txt|nuget)( |$)/) { return }
            if (index(" " files[phrase] " ", " " file " ") == 0) { files[phrase] = files[phrase] " " file }
        }
        FNR == 1 {
            file = FILENAME
            sub(root, "", file)
            delete win; count = 0
        }
        {
            line = tolower($0)
            gsub(/[`*_|\[\]()<>:;,.!?"]/, " ", line)
            total = split(line, word, /[^a-z0-9]+/)
            for (k = 1; k <= total; k++) {
                if (word[k] == "") continue
                if (count < n) { win[++count] = word[k] } else {
                    for (i = 2; i <= n; i++) { win[i - 1] = win[i] }
                    win[n] = word[k]
                }
                if (count == n) { flush() }
            }
        }
        END {
            for (p in files) { if (split(files[p], f, " ") > 1) cand[p] = files[p] }
            for (p in cand) {
                split(p, w, " ")
                head = ""
                for (i = 1; i < n; i++) { head = head (i > 1 ? " " : "") w[i] }
                heads[head SUBSEP cand[p]] = 1
            }
            for (p in cand) {
                split(p, w, " ")
                tail = ""
                for (i = 2; i <= n; i++) { tail = tail (i > 2 ? " " : "") w[i] }
                if (heads[tail SUBSEP cand[p]] != "") { continue }
                print split(cand[p], g, " ") "\t" p "\t" cand[p]
            }
        }
    ' "${SCAN[@]}" | sort -rn
}

check() {
    local out
    out="$(bash "$LINT" "$1" 2>&1)" || true
    printf '%s' "$out"
}

for f in "${SCAN[@]}"; do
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

DUP_OUT="$(duplicate_phrases)"
DUP_COUNT=0
[[ -n "$DUP_OUT" ]] && DUP_COUNT=$(printf '%s\n' "$DUP_OUT" | wc -l | tr -d ' ')

TIER_LINES=$(wc -l "${TIER[@]}" | tail -1 | awk '{print $1}')
OVER=false
if [[ -n "$MAX_LINES" && "$TIER_LINES" -gt "$MAX_LINES" ]]; then
    OVER=true
fi
PROMPT_LINES=0
[[ -f "$PROMPT" ]] && PROMPT_LINES=$(wc -l < "$PROMPT" | tr -d ' ')
PROMPT_OVER=false
if [[ "$PROMPT_LINES" -gt "$PROMPT_MAX_LINES" ]]; then
    PROMPT_OVER=true
    OVER=true
fi

if [[ "$JSON" == true ]]; then
    esc() { printf '%s' "$1" | awk '{gsub(/\\/,"\\\\"); gsub(/"/,"\\\""); printf "%s ", $0}'; }
    printf '{"status":"%s","tier_hits":%d,"advisory_hits":%d,"duplicate_hits":%d,"tier_lines":%d,"max_lines":"%s","prompt_lines":%d,"prompt_max_lines":%d,"tier":"%s","advisory":"%s","duplicates":"%s"}\n' \
        "$([[ "$HARD_HITS" -eq 0 && "$OVER" == false && "$DUP_COUNT" -eq 0 ]] && echo ok || echo fail)" \
        "$HARD_HITS" "$ADV_HITS" "$DUP_COUNT" "$TIER_LINES" "$MAX_LINES" "$PROMPT_LINES" "$PROMPT_MAX_LINES" "$(esc "${HARD_OUT//$ROOT\//}")" "$(esc "${ADV_OUT//$ROOT\//}")" "$(esc "$DUP_OUT")"
else
    [[ -n "$HARD_OUT" ]] && printf '%s' "${HARD_OUT//$ROOT\//}"
    if [[ -n "$ADV_OUT" ]]; then
        echo "--- advisory: changed lazy-tier files ---"
        printf '%s' "${ADV_OUT//$ROOT\//}"
    fi
    if [[ -n "$DUP_OUT" ]]; then
        echo "--- duplicate phrases across tier files ---"
        printf '%s\n' "$DUP_OUT" | awk -F'\t' '{ printf "%s files: \"%s\": %s\n", $1, $2, $3 }'
    fi
    if [[ "$HARD_HITS" -eq 0 ]]; then
        ok "Instruction tier clean ($ADV_HITS advisory hits)"
    else
        err "Instruction tier has $HARD_HITS prose hits"
    fi
    if [[ -n "$MAX_LINES" && "$TIER_LINES" -gt "$MAX_LINES" ]]; then
        err "Instruction tier is $TIER_LINES lines, above the $MAX_LINES line budget"
    fi
    if [[ "$PROMPT_OVER" == true ]]; then
        err "prompts/SystemPrompt.txt is $PROMPT_LINES lines, above its $PROMPT_MAX_LINES line ceiling"
    fi
    if [[ "$DUP_COUNT" -gt 0 ]]; then
        err "$DUP_COUNT phrase(s) have two owners. Keep one owner and point to it."
    fi
fi

[[ "$HARD_HITS" -eq 0 && "$OVER" == false && "$DUP_COUNT" -eq 0 ]] && exit 0 || exit 1
