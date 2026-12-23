#!/usr/bin/env bash
# Set the <Version> in a project's .csproj to the next semantic version.
# Usage: version-bump.sh <ProjectName> [auto|patch|minor|major] [--message MSG] [--dry-run] [--base REF]
# Example: version-bump.sh E128.Analyzers
# Example: version-bump.sh E128.Analyzers major --dry-run
# Example: version-bump.sh E128.Analyzers --message "feat: add a rule"
# Example: version-bump.sh E128.Analyzers --base "$SHA" (after a merge, where the
#          merge base with main is HEAD itself)
#
# The target is computed from the version on the merge base with main, never from
# the working copy. Running the script twice therefore gives the same result,
# and a branch that bumps once ships one version step, however many commits it has.
#
# Level `auto` (default) takes the strongest signal found since the merge base.
# A commit message passed with --message counts as one more commit:
#   major  a commit subject `type!:` or a `BREAKING CHANGE:` footer,
#          or a rule added to `### Removed Rules` in AnalyzerReleases.Unshipped.md
#   minor  a `feat:` commit, or a rule added to `### New Rules` or `### Changed Rules`
#   patch  any other change under the package source scope
# A 0.y.z version treats a major signal as minor, per semver section 4.
# An explicit level overrides the signals. The source scope is the package project
# plus, for E128.Analyzers, the CodeFixers and Union projects. It covers every
# file type except the analyzer README, so package metadata counts, and it covers
# untracked files. A scope with no change since the merge base skips the bump.
# A bump updates the package README install version. The release check uses the
# same scope.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

set -euo pipefail

usage() { err "Usage: version-bump.sh <ProjectName> [auto|patch|minor|major] [--message MSG] [--dry-run] [--base REF]"; }

PROJECT=""
LEVEL="auto"
DRY_RUN=false
MESSAGE=""
BASE_REF=""
while [[ $# -gt 0 ]]; do
    case "$1" in
        --dry-run) DRY_RUN=true ;;
        --base) shift; BASE_REF="${1:?--base requires a ref}" ;;
        --message | -m) shift; MESSAGE="${1:?--message requires a value}" ;;
        auto | patch | minor | major) LEVEL="$1" ;;
        -*) usage; exit 1 ;;
        *) [[ -z "$PROJECT" ]] && PROJECT="$1" || { usage; exit 1; } ;;
    esac
    shift
done
[[ -z "$PROJECT" ]] && { usage; exit 1; }

CSPROJ=""
for f in src/"$PROJECT"/"$PROJECT".csproj src/"$PROJECT"/*.csproj; do
    if [[ -f "$f" ]]; then
        CSPROJ="$f"
        break
    fi
done
[[ -z "$CSPROJ" ]] && { err "No .csproj found for $PROJECT"; exit 1; }
PROJECT_DIR=$(dirname "$CSPROJ")

# An explicit --base wins, so a post-merge run can name the commit that carried
# the source change. On the default branch the merge base with main is HEAD
# itself, and only --base can see the change.
if [[ -n "$BASE_REF" ]]; then
    BASE=$(git rev-parse --verify -q "$BASE_REF^{commit}") \
        || { err "Cannot resolve the base ref '$BASE_REF'"; exit 1; }
else
    # Merge base with the main branch. Without one, fall back to HEAD.
    BASE="$(merge_base_or_head "$(default_base_ref)")"
fi

# The source scope. Keep this line identical to the one in analyzer-release-check.sh,
# because the release check demands a bump for exactly these trees.
ANALYZER_SOURCE_PATHS=(src/E128.Analyzers src/E128.Analyzers.Union src/E128.Analyzers.CodeFixers)
# The package README follows a version bump. Editing it alone does not cause one.
ANALYZER_README_PATH="src/E128.Analyzers/README.md"
SCOPE=("$PROJECT_DIR/")
if [[ "$PROJECT" == "E128.Analyzers" ]]; then
    SCOPE=("${ANALYZER_SOURCE_PATHS[@]}")
fi

# Guard: a change in the scope since the merge base, committed, uncommitted, or untracked.
SCOPE_CHANGES=$({
    git diff --name-only "$BASE" -- "${SCOPE[@]}"
    git diff --cached --name-only "$BASE" -- "${SCOPE[@]}"
    git ls-files --others --exclude-standard -- "${SCOPE[@]}"
} | awk 'NF' | awk -v skip="$ANALYZER_README_PATH" '$0 != skip')
if [[ -z "$SCOPE_CHANGES" ]]; then
    dim "No changes in the $PROJECT source scope since the merge base, skipping version bump"
    exit 0
fi

read_version() { rg -o -r '$1' -m1 '<Version>([^<]+)</Version>' || true; }
SEMVER_RE='^([0-9]+)\.([0-9]+)\.([0-9]+)(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$'

CURRENT=$(read_version < "$CSPROJ")
[[ -z "$CURRENT" ]] && { err "No <Version> found in $CSPROJ"; exit 1; }
[[ "$CURRENT" =~ $SEMVER_RE ]] || { err "Current version '$CURRENT' is not semver"; exit 1; }

BASE_VERSION=$(git show "$BASE:$CSPROJ" 2> /dev/null | read_version)
[[ -z "$BASE_VERSION" ]] && BASE_VERSION="$CURRENT"
[[ "$BASE_VERSION" =~ $SEMVER_RE ]] || { err "Base version '$BASE_VERSION' is not semver"; exit 1; }
MAJOR=${BASH_REMATCH[1]} MINOR=${BASH_REMATCH[2]} PATCH=${BASH_REMATCH[3]}

# Auto level: strongest signal wins.
REASON="explicit level"
if [[ "$LEVEL" == "auto" ]]; then
    LEVEL="patch"
    REASON="a package change"
    if awk '/\.cs$/ { found = 1 } END { exit !found }' <<< "$SCOPE_CHANGES"; then
        REASON="a .cs change"
    fi

    # Commit signals since the merge base, then the pending commit message.
    while IFS= read -r -d $'\x1e' record; do
        record=${record#$'\n'}
        subject=${record%%$'\n'*}
        if [[ "$subject" =~ ^[a-z]+(\([^\)]*\))?!: || "$record" =~ (^|$'\n')BREAKING[\ -]CHANGE: ]]; then
            LEVEL="major"; REASON="breaking commit: $subject"; break
        elif [[ "$subject" =~ ^feat(\([^\)]*\))?: && "$LEVEL" == "patch" ]]; then
            LEVEL="minor"; REASON="feat commit: $subject"
        fi
    done < <(
        git log --format='%s%n%b%x1e' "$BASE..HEAD" -- "${SCOPE[@]}"
        [[ -z "$MESSAGE" ]] || printf '%s\x1e' "$MESSAGE"
    )

    # Release-notes signals: rows added to the unshipped file since the merge base.
    UNSHIPPED="$PROJECT_DIR/AnalyzerReleases.Unshipped.md"
    if [[ -f "$UNSHIPPED" ]]; then
        release_rows() {
            awk '/^### /{sec=$0; sub(/^### /, "", sec); next}
                 /^[A-Za-z]+[0-9]+ *\|/{id=$0; sub(/ *\|.*/, "", id); print sec "|" id}' | sort -u
        }
        ADDED=$(comm -13 \
            <(git show "$BASE:$UNSHIPPED" 2> /dev/null | release_rows) \
            <(release_rows < "$UNSHIPPED"))
        if [[ "$ADDED" == *"Removed Rules|"* ]]; then
            LEVEL="major"; REASON="rule removed in $UNSHIPPED"
        elif [[ "$LEVEL" == "patch" && "$ADDED" == *"New Rules|"* ]]; then
            LEVEL="minor"; REASON="rule added in $UNSHIPPED"
        elif [[ "$LEVEL" == "patch" && "$ADDED" == *"Changed Rules|"* ]]; then
            LEVEL="minor"; REASON="rule changed in $UNSHIPPED"
        fi
    fi
fi

# Semver section 4: a 0.y.z API is unstable, so a breaking change raises y.
if [[ "$LEVEL" == "major" && "$MAJOR" -eq 0 ]]; then
    LEVEL="minor"
fi

case "$LEVEL" in
    major) TARGET="$((MAJOR + 1)).0.0" ;;
    minor) TARGET="${MAJOR}.$((MINOR + 1)).0" ;;
    patch) TARGET="${MAJOR}.${MINOR}.$((PATCH + 1))" ;;
esac

# Idempotent: keep a current version that already meets or passes the target.
CURRENT_CORE="${CURRENT%%[-+]*}"
if [[ "$CURRENT" == "$CURRENT_CORE" && "$(printf '%s\n%s\n' "$CURRENT" "$TARGET" | sort -V | tail -1)" == "$CURRENT" ]]; then
    dim "$PROJECT is already at $CURRENT (target $TARGET from base $BASE_VERSION, $LEVEL), no bump"
    exit 0
fi

if [[ "$DRY_RUN" == true ]]; then
    ok "Would bump $PROJECT: $CURRENT → $TARGET ($LEVEL from base $BASE_VERSION, $REASON)"
    exit 0
fi

perl -i -pe "s|<Version>\Q${CURRENT}\E</Version>|<Version>${TARGET}</Version>|" "$CSPROJ"
README="$PROJECT_DIR/README.md"
if [[ -f "$README" ]] && rg -q "Include=\"$PROJECT\" Version=\"" "$README"; then
    perl -i -pe "s|Include=\"\Q${PROJECT}\E\" Version=\"[^\"]*\"|Include=\"${PROJECT}\" Version=\"${TARGET}\"|g" "$README"
    ok "Updated $README install version to $TARGET"
fi
ok "Bumped $PROJECT: $CURRENT → $TARGET ($LEVEL from base $BASE_VERSION, $REASON)"
