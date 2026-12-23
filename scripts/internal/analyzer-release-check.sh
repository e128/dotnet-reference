#!/usr/bin/env bash
# Validate analyzer release files (Unshipped/Shipped) against source DiagnosticId constants.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

JSON_MODE=false
BASE=""
BASE_GIVEN=false
while [[ $# -gt 0 ]]; do
    case "$1" in
        --json) JSON_MODE=true ;;
        --base)
            [[ $# -ge 2 ]] || { err "--base needs a ref"; exit 1; }
            BASE="$2"; BASE_GIVEN=true; shift ;;
        --help|-h)
            echo "Usage: analyzer-release-check.sh [--base REF] [--json]"
            echo "Reports: missing Unshipped entries, duplicates, orphans, and a version that"
            echo "is missing, equal to, below, or not semver against REF when analyzer sources changed."
            exit 0
            ;;
        *) err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

ROOT="$(find_repo_root)"
# Rules ship from assemblies on different Roslyn bands. All three directories are analyzer source.
ANALYZER_SOURCE_PATHS=(src/E128.Analyzers src/E128.Analyzers.Union src/E128.Analyzers.CodeFixers)
# The package README follows a version bump. Editing it alone does not cause one.
ANALYZER_README_PATH="src/E128.Analyzers/README.md"
ANALYZER_DIR="$ROOT/${ANALYZER_SOURCE_PATHS[0]}"
ANALYZER_SOURCE_DIRS=()
for analyzer_path in "${ANALYZER_SOURCE_PATHS[@]}"; do
    ANALYZER_SOURCE_DIRS+=("$ROOT/$analyzer_path")
done
VERSION_FILE="src/E128.Analyzers/E128.Analyzers.csproj"
UNSHIPPED="$ANALYZER_DIR/AnalyzerReleases.Unshipped.md"
SHIPPED="$ANALYZER_DIR/AnalyzerReleases.Shipped.md"

if [[ ! -d "$ANALYZER_DIR" ]]; then
    if $JSON_MODE; then
        printf '{"status":"skip","reason":"no analyzer directory"}\n'
    else
        dim "No analyzer directory found — skipping"
    fi
    exit 0
fi

json_escape() {
    local value="$1"
    value="${value//\\/\\\\}"
    value="${value//\"/\\\"}"
    value="${value//$'\n'/\\n}"
    value="${value//$'\r'/\\r}"
    value="${value//$'\t'/\\t}"
    printf '%s' "$value"
}

fail_gate() {
    if $JSON_MODE; then
        printf '{"status":"error","reason":"%s"}\n' "$(json_escape "$1")"
    else
        err "$1"
    fi
    exit 1
}

# The checks below read source IDs through rg. A missing rg would yield an empty
# ID set and pass, so stop instead.
command -v rg > /dev/null 2>&1 || fail_gate "rg is not installed: install ripgrep before the release check"

# 0. Version bump. A source change that ships without a higher Version publishes nothing,
# because the publish workflow skips a version that already exists. The gate compares
# the Version values by semver precedence against the base. It makes no network request.
SEMVER_TOOL="${SEMVER_TOOL:-$ROOT/tools/semver-compare/Program.cs}"
SEMVER_ORDER=0
SEMVER_ERROR=""

# Print the first <Version> value on stdin with the surrounding space trimmed.
read_version() {
    awk 'match($0, /<Version>[^<]*<\/Version>/) {
        value = substr($0, RSTART + 9, RLENGTH - 19)
        gsub(/^[[:space:]]+|[[:space:]]+$/, "", value)
        print value
        exit
    }'
}

# Set SEMVER_ORDER to 1, 0, or -1 as $1 sorts above, equal to, or below $2 by semver
# precedence. Build metadata is ignored. Return 1 when the comparison cannot run or
# either value is not semver, and keep the tool output in SEMVER_ERROR. The
# comparison lives in tools/semver-compare, which keeps a self-test and a
# CsCheck property test beside the rule. Swallowing the tool's stderr once turned
# a missing SDK into a misreported "not semver" verdict.
semver_compare() {
    local out
    if ! out="$(dotnet run "$SEMVER_TOOL" -- compare "$1" "$2" 2>&1)"; then
        SEMVER_ERROR="$out"
        return 1
    fi
    SEMVER_ORDER="${out##*$'\n'}"
    return 0
}

version_bump="skipped"
base_version=""
current_version=""
if $BASE_GIVEN; then
    # An unresolvable base would make the diff below fail and read as "no change".
    [[ -n "$BASE" ]] || fail_gate "The base ref is empty. Pass a commit, then retry."
    git -C "$ROOT" rev-parse --verify -q "$BASE^{commit}" > /dev/null \
        || fail_gate "Cannot resolve the base ref '$BASE'. Fetch it, then retry."

    # Tracked changes against the base, plus files no commit holds yet.
    source_changes="$({
        git -C "$ROOT" diff --name-only "$BASE" -- "${ANALYZER_SOURCE_PATHS[@]}"
        git -C "$ROOT" diff --cached --name-only "$BASE" -- "${ANALYZER_SOURCE_PATHS[@]}"
        git -C "$ROOT" ls-files --others --exclude-standard -- "${ANALYZER_SOURCE_PATHS[@]}"
    } | awk 'NF' | awk -v skip="$ANALYZER_README_PATH" '$0 != skip')"

    if [[ -n "$source_changes" ]]; then
        if [[ -f "$ROOT/$VERSION_FILE" ]]; then
            current_version="$(read_version < "$ROOT/$VERSION_FILE")"
        fi
        base_version="$(git -C "$ROOT" show "$BASE:$VERSION_FILE" 2> /dev/null | read_version || true)"
        if ! semver_compare "$current_version" "$base_version"; then
            if [[ "$SEMVER_ERROR" == *"not semver:"* ]]; then
                version_bump="invalid"
            else
                fail_gate "The semver compare tool failed to run: ${SEMVER_ERROR:-no output}. Check the dotnet SDK, then retry."
            fi
        elif [[ "$SEMVER_ORDER" -gt 0 ]]; then
            version_bump="ok"
        elif [[ "$SEMVER_ORDER" -eq 0 ]]; then
            version_bump="missing"
        else
            version_bump="decreased"
        fi
    fi
fi

# 1. Extract all DiagnosticId constants from source
source_ids=()
while IFS= read -r id; do
    source_ids+=("$id")
done < <(rg -o '"E128\d{3}"' "${ANALYZER_SOURCE_DIRS[@]}" --no-filename 2>/dev/null | tr -d '"' | sort -u)

# 2. Extract IDs from the table rows of the New Rules section.
# A rule under Changed Rules is already shipped, so its old Shipped entry is
# expected and must not count as a duplicate. Only the first column of a row
# counts, so an ID named in a Notes cell is never read as a rule. A file that
# has none of the New, Changed, or Removed headers is not a release file, so
# the check fails.
unshipped_ids=()
if [[ -f "$UNSHIPPED" ]]; then
    if ! awk '/^### (New|Changed|Removed) Rules[[:space:]]*$/ { found = 1 } END { exit !found }' "$UNSHIPPED"; then
        err "$UNSHIPPED has no New, Changed, or Removed Rules header."
        exit 1
    fi
    while IFS= read -r id; do
        unshipped_ids+=("$id")
    done < <(awk '/^### / { in_new = ($0 ~ /^### New Rules[[:space:]]*$/); next } in_new && /^E128[0-9][0-9][0-9][[:space:]]*\|/ { id = $0; sub(/[[:space:]]*\|.*/, "", id); print id }' "$UNSHIPPED" | sort -u)
fi

# 3. Extract IDs from Shipped.md. A row under Removed Rules is not shipped, so a
#    later rule must not reuse that ID. New and Changed rows both name a live rule.
shipped_ids=()
removed_ids=()
if [[ -f "$SHIPPED" ]]; then
    while IFS= read -r id; do
        shipped_ids+=("$id")
    done < <(awk '
        /^### / { section = $0; next }
        section ~ /^### (New|Changed) Rules/ && /^E128[0-9][0-9][0-9][[:space:]]*\|/ {
            id = $0
            sub(/[[:space:]]*\|.*/, "", id)
            print id
        }' "$SHIPPED" | sort -u)

    while IFS= read -r id; do
        removed_ids+=("$id")
    done < <(awk '
        /^### / { section = $0; next }
        section ~ /^### Removed Rules/ && /^E128[0-9][0-9][0-9][[:space:]]*\|/ {
            id = $0
            sub(/[[:space:]]*\|.*/, "", id)
            print id
        }' "$SHIPPED" | sort -u)
fi

# 4. Combine Unshipped + Shipped for comparison
declare -A all_released=()
for id in "${unshipped_ids[@]+"${unshipped_ids[@]}"}"; do
    all_released["$id"]="unshipped"
done
for id in "${shipped_ids[@]+"${shipped_ids[@]}"}"; do
    if [[ -v "all_released[$id]" ]]; then
        all_released["$id"]="both"
    else
        all_released["$id"]="shipped"
    fi
done

# 5. Find missing: in source but not in Unshipped or Shipped
missing=()
for id in "${source_ids[@]+"${source_ids[@]}"}"; do
    if [[ ! -v "all_released[$id]" ]]; then
        missing+=("$id")
    fi
done

# 5a. Find reused: in source and also under a Removed Rules section. A removed
#     ID stays retired, so a later rule must take a new number.
reused=()
declare -A removed_set=()
for id in "${removed_ids[@]+"${removed_ids[@]}"}"; do
    removed_set["$id"]=1
done
for id in "${source_ids[@]+"${source_ids[@]}"}"; do
    if [[ -v "removed_set[$id]" ]]; then
        reused+=("$id")
    fi
done

# 6. Find duplicates: in both Unshipped AND Shipped
duplicates=()
for id in "${!all_released[@]}"; do
    if [[ "${all_released[$id]}" == "both" ]]; then
        duplicates+=("$id")
    fi
done

# 7. Find orphans: in Unshipped but not in source
orphans=()
declare -A source_set=()
for id in "${source_ids[@]+"${source_ids[@]}"}"; do
    source_set["$id"]=1
done
for id in "${unshipped_ids[@]+"${unshipped_ids[@]}"}"; do
    if [[ ! -v "source_set[$id]" ]]; then
        orphans+=("$id")
    fi
done

# Sort arrays for consistent output
if [[ ${#missing[@]} -gt 0 ]]; then
    mapfile -t missing < <(printf '%s\n' "${missing[@]}" | sort)
fi
if [[ ${#duplicates[@]} -gt 0 ]]; then
    mapfile -t duplicates < <(printf '%s\n' "${duplicates[@]}" | sort)
fi
if [[ ${#orphans[@]} -gt 0 ]]; then
    mapfile -t orphans < <(printf '%s\n' "${orphans[@]}" | sort)
fi
if [[ ${#reused[@]} -gt 0 ]]; then
    mapfile -t reused < <(printf '%s\n' "${reused[@]}" | sort)
fi

# 8. Report
has_issues=false
[[ ${#missing[@]} -gt 0 || ${#duplicates[@]} -gt 0 || ${#orphans[@]} -gt 0 || ${#reused[@]} -gt 0 || "$version_bump" == "missing" || "$version_bump" == "decreased" || "$version_bump" == "invalid" ]] && has_issues=true

if $JSON_MODE; then
    to_json_array() {
        local first=true
        printf '['
        for item in "$@"; do
            [[ -z "$item" ]] && continue
            $first || printf ','
            printf '"%s"' "$item"
            first=false
        done
        printf ']'
    }

    printf '{"status":"%s","source_ids":%d,"unshipped_ids":%d,"shipped_ids":%d,"version_bump":"%s","base_version":"%s","current_version":"%s",' \
        "$( $has_issues && echo "issues" || echo "clean" )" \
        "${#source_ids[@]}" "${#unshipped_ids[@]}" "${#shipped_ids[@]}" "$version_bump" \
        "$(json_escape "$base_version")" "$(json_escape "$current_version")"
    printf '"missing":%s,' "$(to_json_array "${missing[@]+"${missing[@]}"}")"
    printf '"duplicates":%s,' "$(to_json_array "${duplicates[@]+"${duplicates[@]}"}")"
    printf '"orphans":%s,' "$(to_json_array "${orphans[@]+"${orphans[@]}"}")"
    printf '"removed":%s,' "$(to_json_array "${removed_ids[@]+"${removed_ids[@]}"}")"
    printf '"reused":%s}\n' "$(to_json_array "${reused[@]+"${reused[@]}"}")"
else
    info "Source IDs: ${#source_ids[@]}, Unshipped: ${#unshipped_ids[@]}, Shipped: ${#shipped_ids[@]}"

    if [[ ${#missing[@]} -gt 0 ]]; then
        err "Missing from release files (in source, not in Unshipped or Shipped):"
        for id in "${missing[@]}"; do
            printf "  %s\n" "$id"
        done
    fi

    if [[ ${#duplicates[@]} -gt 0 ]]; then
        warn "Duplicates (in both Unshipped AND Shipped — remove from Unshipped):"
        for id in "${duplicates[@]}"; do
            printf "  %s\n" "$id"
        done
    fi

    if [[ ${#orphans[@]} -gt 0 ]]; then
        warn "Orphans (in Unshipped but no source defines them):"
        for id in "${orphans[@]}"; do
            printf "  %s\n" "$id"
        done
    fi

    if [[ ${#reused[@]} -gt 0 ]]; then
        err "Reused removed IDs (a removed rule must never return):"
        for id in "${reused[@]}"; do
            printf "  %s\n" "$id"
        done
    fi

    case "$version_bump" in
        missing)
            err "Analyzer sources changed but <Version> still equals the base ($base_version). Run scripts/internal/version-bump.sh E128.Analyzers --base \"$BASE\""
            ;;
        decreased)
            err "Analyzer sources changed but <Version> $current_version sorts below the base $base_version. Raise it above the base."
            ;;
        invalid)
            err "Analyzer sources changed but <Version> is missing or not semver (current '$current_version', base '$base_version')."
            ;;
    esac

    if ! $has_issues; then
        ok "Analyzer release files are consistent"
    fi
fi

$has_issues && exit 1 || exit 0
