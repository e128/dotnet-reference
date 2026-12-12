#!/usr/bin/env bash
# Commit log wrapper with structured output.
# Usage: log.sh [--n N] [--range A..B] [--path PATH] [--since DATE] [--author NAME] [--json] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

N=10
RANGE=""
PATH_FILTER=""
SINCE=""
AUTHOR=""
JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --n)
            N="${2:-}"
            [[ "$N" =~ ^[1-9][0-9]*$ ]] || { err "--n needs a positive integer"; exit 2; }
            shift
            ;;
        --range)
            RANGE="${2:-}"
            [[ -n "$RANGE" ]] || { err "--range needs a value"; exit 2; }
            shift
            ;;
        --path)
            PATH_FILTER="${2:-}"
            [[ -n "$PATH_FILTER" ]] || { err "--path needs a value"; exit 2; }
            shift
            ;;
        --since)
            SINCE="${2:-}"
            [[ -n "$SINCE" ]] || { err "--since needs a value"; exit 2; }
            shift
            ;;
        --author)
            AUTHOR="${2:-}"
            [[ -n "$AUTHOR" ]] || { err "--author needs a value"; exit 2; }
            shift
            ;;
        --json) JSON=true ;;
        --help)
            echo "Usage: log.sh [--n N] [--range A..B] [--path PATH] [--since DATE] [--author NAME] [--json]"
            echo "  Print recent commits as '<short-sha> <subject>'."
            echo ""
            echo "Options:"
            echo "  --n N          Number of commits. Default: 10."
            echo "  --range A..B   Commit range. Default: HEAD."
            echo "  --path PATH    Limit to commits that touch PATH."
            echo "  --since DATE   Limit to commits after DATE."
            echo "  --author NAME  Limit to commits by NAME."
            echo "  --json         Print one JSON object with sha, short, date, author, and subject."
            exit 0
            ;;
        *)
            err "Unknown flag: $1"
            exit 2
            ;;
    esac
    shift
done

ROOT="$(find_repo_root)" || exit 2

ARGS=(log "--format=%H%x09%h%x09%ad%x09%an%x09%s" --date=short)
ARGS+=(-n "$N")
if [[ -n "$RANGE" ]]; then
    ARGS+=("$RANGE")
fi
if [[ -n "$SINCE" ]]; then
    ARGS+=("--since=$SINCE")
fi
if [[ -n "$AUTHOR" ]]; then
    ARGS+=("--author=$AUTHOR")
fi
if [[ -n "$PATH_FILTER" ]]; then
    ARGS+=(-- "$PATH_FILTER")
fi

if [[ "$JSON" == true ]]; then
    git -C "$ROOT" "${ARGS[@]}" | jq -R -s '
        split("\n")
        | map(select(length > 0))
        | map(split("\t") | {
            sha: .[0],
            short: .[1],
            date: .[2],
            author: .[3],
            subject: (.[4:] | join("\t"))
          })
        | {commits: .}'
else
    git -C "$ROOT" "${ARGS[@]}" | awk -F'\t' '{ print $2 " " $5 }'
fi
