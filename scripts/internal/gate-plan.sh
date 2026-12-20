#!/usr/bin/env bash
# Classify a change set into the check gates it needs.
# Usage: gate-plan.sh [--base REF] [--json] [--list] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
cd "$ROOT" || exit 1

BASE_REF=""
JSON=false
LIST=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --base) BASE_REF="${2:?--base requires a value}"; shift ;;
        --json) JSON=true ;;
        --list) LIST=true ;;
        --help)
            echo "Usage: gate-plan.sh [--base REF] [--json] [--list]"
            echo "  Print the check gates a change set needs."
            echo "  The change set runs from the merge base to the working tree,"
            echo "  including staged, unstaged, and untracked files."
            echo ""
            echo "Options:"
            echo "  --base REF   Compare against REF instead of origin/HEAD"
            echo "  --json       Print one JSON object"
            echo "  --list       Print one gate name per line"
            echo "  --help       Show this help"
            exit 0
            ;;
        *) err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

# The merge base keeps a moved default branch out of the change set. A missing
# remote falls back to HEAD, so the plan still runs on a fresh clone.
if [[ -z "$BASE_REF" ]]; then
    default_ref="$(git symbolic-ref -q --short refs/remotes/origin/HEAD 2>/dev/null || true)"
    BASE_REF="${default_ref:-origin/main}"
fi
BASE_SHA="$(git merge-base "$BASE_REF" HEAD 2>/dev/null || git rev-parse HEAD)"

mapfile -t PATHS < <(
    {
        git diff --name-only "$BASE_SHA" --
        git ls-files --others --exclude-standard
    } | sed '/^$/d' | sort -u
)

docs_only=true
code=false
shell=false
comment=false
prose=false
readme=false
mirror=false
analyzer=false
severity=false
fixers=false
release_build=false
version_bump=false
agent_tools=false

for path in ${PATHS[@]+"${PATHS[@]}"}; do
    case "$path" in
        lode/*|plans/*|docs/*|*.md) ;;
        *) docs_only=false ;;
    esac

    case "$path" in
        scripts/*.sh) shell=true ;;
    esac
    case "$path" in
        src/*) comment=true ;;
    esac
    case "$path" in
        AGENTS.md|CLAUDE.md|.claude/rules/*|prompts/*) prose=true ;;
    esac
    case "$path" in
        README.md|src/E128.Analyzers/*) readme=true ;;
    esac
    case "$path" in
        .claude/agents/*|.claude/skills/*|opencode.json|.opencode/*|.codex/*|.agents/*) mirror=true ;;
    esac
    case "$path" in
        src/E128.Analyzers/*) analyzer=true; severity=true ;;
    esac
    case "$path" in
        .editorconfig|.globalconfig) severity=true ;;
    esac
    case "$path" in
        src/E128.Analyzers.CodeFixers/*|tests/E128.Analyzers.Tests/*) fixers=true ;;
    esac
    case "$path" in
        src/*|tests/*|*.csproj|*.props|*.targets|*.slnx|global.json|nuget.config) code=true ;;
    esac
    case "$path" in
        src/*|tests/*|*.csproj|*.props|*.targets|*.slnx|global.json) release_build=true ;;
    esac
    case "$path" in
        src/E128.Analyzers/*)
            [[ "$path" == "src/E128.Analyzers/README.md" ]] || version_bump=true
            ;;
    esac
    case "$path" in
        tools/test-affected/* | tools/pr-body/* | scripts/test-affected.sh | scripts/pr-body.sh)
            agent_tools=true
            ;;
    esac
done

# An empty change set runs the floor plus the build and the test, because
# nothing else proves the tree compiles. A script or document change compiles
# no C# code, so it runs no build and no test.
if [[ ${#PATHS[@]} -eq 0 ]]; then
    docs_only=false
    code=true
fi

GATES=(format commit-identity integrity)
if [[ "$code" == true ]]; then
    GATES+=(build test)
fi

[[ "$shell" == true ]] && GATES+=(shell)
[[ "$comment" == true ]] && GATES+=(comment-scan)
[[ "$prose" == true ]] && GATES+=(prose)
[[ "$readme" == true ]] && GATES+=(readme-diff)
[[ "$mirror" == true ]] && GATES+=(opencode-mirror codex-mirror)
[[ "$severity" == true ]] && GATES+=(severity-reason severity-reason-test)
[[ "$analyzer" == true ]] && GATES+=(analyzer-release)
[[ "$fixers" == true ]] && GATES+=(fixer-decline fixer-strict fixer-await fixer-await-test)
[[ "$agent_tools" == true ]] && GATES+=(test-affected-test pr-body-test)
[[ "$release_build" == true && "$docs_only" == false ]] && GATES+=(build-release)
[[ "$analyzer" == true ]] && GATES+=(rule-count)
[[ "$analyzer" == true ]] && GATES+=(dogfood)
[[ "$analyzer" == true ]] && GATES+=(analyzer-metadata-test release-metadata)

if [[ "$LIST" == true ]]; then
    printf '%s\n' "${GATES[@]}"
elif [[ "$JSON" == true ]]; then
    gates_json=""
    for g in "${GATES[@]}"; do
        gates_json+="${gates_json:+,}\"$g\""
    done
    printf '{"base":"%s","changed":%d,"docs_only":%s,"version_bump":%s,"gates":[%s]}\n' \
        "$BASE_SHA" "${#PATHS[@]}" "$docs_only" "$version_bump" "$gates_json"
else
    printf 'base=%s\n' "$BASE_SHA"
    printf 'changed=%d\n' "${#PATHS[@]}"
    printf 'docs_only=%s\n' "$docs_only"
    printf 'version_bump=%s\n' "$version_bump"
    printf 'gates=%s\n' "${GATES[*]}"
fi
