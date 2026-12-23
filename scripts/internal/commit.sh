#!/usr/bin/env bash
# Commit helper. Rejects email addresses and Claude Code attribution in the message.
# A commit needs a green check whose stamp matches the staged tree and covers every
# gate that gate-plan.sh requires. No flag skips that comparison: --checked is
# accepted for old callers and verifies the same way.
# --skip-precommit reuses a precommit scan only when its stamp matches the staged
# tree. Otherwise the scan runs.
# --skip-tests waives the build, build-release, and test gates, for a ship run
# with --skip-tests. --base REF names the pending change base for gate-plan.sh.
# A fix commit must carry a "Failure-Class: <class>" trailer from
# scripts/internal/failure-classes.txt.
# Usage: commit.sh [--skip-precommit] [--checked] [--skip-tests] [--amend] MESSAGE
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

SKIP_PRECOMMIT=false; SKIP_TESTS=false; AMEND=false; MSG=""; BASE_REF=""

while [[ $# -gt 0 ]]; do
    case "$1" in
        --skip-precommit) SKIP_PRECOMMIT=true ;;
        --checked)        ;;
        --skip-tests)     SKIP_TESTS=true ;;
        --amend)          AMEND=true ;;
        --msg)            MSG="$2"; shift ;;
        --base)           BASE_REF="$2"; shift ;;
        -*)               err "Unknown flag: $1"; exit 1 ;;
        *)                [[ -z "$MSG" ]] && MSG="$1" ;;
    esac
    shift
done

if [[ -z "$MSG" ]]; then
    err "Commit message required"
    exit 1
fi

# Block any email address in the commit message (global privacy rule).
if contains_real_email "$MSG"; then
    err "Commit message contains an email address — blocked by the privacy rule:"
    real_emails_in "$MSG" | while IFS= read -r e; do printf "    %s\n" "$e" >&2; done
    err "Remove it (use a user@example.com placeholder)."
    exit 1
fi

# Block tool attribution (AGENTS.md: never name Claude Code in a commit or PR).
if printf '%s\n' "$MSG" | rg -qi 'claude[ -]code|generated with claude|co-authored-by: *claude'; then
    err "Commit message names Claude Code — blocked by the attribution rule."
    exit 1
fi

SCRIPTS="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ROOT="$(find_repo_root)"

# A fix commit names its failure class, so scripts/failure-class-report.sh can
# count repeats without a hand classification.
CLASSES="$SCRIPTS/internal/failure-classes.txt"
if printf '%s\n' "$MSG" | head -1 | rg -q '^fix(\([^)]*\))?!?:'; then
    class="$(printf '%s\n' "$MSG" | rg -o -r '$1' '^Failure-Class: *(\S+) *$' | head -1 || true)"
    if [[ -z "$class" ]]; then
        err "A fix commit needs a 'Failure-Class: <class>' trailer. Classes:"
        read_allowlist "$CLASSES" | awk '{print "    " $0}' >&2
        exit 1
    fi
    if ! read_allowlist "$CLASSES" | rg -qxF "$class"; then
        err "Unknown Failure-Class '$class'. Pick one from ${CLASSES#"$ROOT/"}."
        exit 1
    fi
fi

INDEX_TREE="$(git -C "$ROOT" write-tree)"

# Run precommit checks. A scan stamped on this exact staged tree is reused.
if [[ "$SKIP_PRECOMMIT" == false || "$(cat "$ROOT/$PRECOMMIT_STAMP_FILE" 2>/dev/null || true)" != "$INDEX_TREE" ]]; then
    if ! "$SCRIPTS/internal/precommit.sh"; then
        err "Precommit checks failed"
        exit 1
    fi
fi

# The staged tree must equal the stamped tree, so the commit holds exactly what
# the check verified. The stamp is keyed on content, so a squash of a verified
# tree still passes.
read_check_stamp "$ROOT"
if [[ -z "$CHECK_STAMP_HASH" || "$CHECK_STAMP_HASH" != "$INDEX_TREE" ]]; then
    err "No green check covers this tree. Stage every change, run scripts/check.sh --ship, then commit."
    exit 1
fi

missing=()
while IFS= read -r gate; do
    [[ -n "$gate" ]] || continue
    if [[ "$SKIP_TESTS" == true ]]; then
        case "$gate" in build | build-release | test) continue ;; esac
    fi
    if [[ "$CHECK_STAMP_GATES" == *" $gate "* ]]; then
        continue
    fi
    if [[ "$gate" == test && "$CHECK_STAMP_GATES" == *" test+coverage "* ]]; then
        continue
    fi
    missing+=("$gate")
done < <(if [[ -n "$BASE_REF" ]]; then
    "$SCRIPTS/internal/gate-plan.sh" --list --base "$BASE_REF"
else
    "$SCRIPTS/internal/gate-plan.sh" --list
fi)
if [[ ${#missing[@]} -gt 0 ]]; then
    err "The green check skipped gates this change needs: ${missing[*]}. Run scripts/check.sh --ship, then commit."
    exit 1
fi

# Commit the message as written. No attribution trailer is appended.
if [[ "$AMEND" == true ]]; then
    git commit --amend -m "$MSG"
else
    git commit -m "$MSG"
fi

ok "Committed: $(printf '%s\n' "$MSG" | head -1)"
