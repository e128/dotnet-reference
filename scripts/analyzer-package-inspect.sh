#!/usr/bin/env bash
# Inspect a NuGet analyzer package: metadata, assets, and rule IDs.
# Usage: analyzer-package-inspect.sh <PackageId> [--version <ver>] [--json] [--rules-only]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
PACKAGE=""
VERSION=""
PREFIX=""
JSON=false
RULES_ONLY=false

usage() {
    printf 'Usage: analyzer-package-inspect.sh <PackageId> [--version <ver>] [--prefix <PREFIX>] [--json] [--rules-only]\n'
    printf '  Download a NuGet analyzer package and print its metadata, analyzer assets,\n'
    printf '  and rule IDs. The extracted files sit under .opencode/tmp/analyzer-packages/.\n'
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --version)
            VERSION="${2:-}"
            [[ -n "$VERSION" ]] || { err "--version needs a value"; exit 1; }
            shift 2
            ;;
        --prefix)
            PREFIX="${2:-}"
            [[ -n "$PREFIX" ]] || { err "--prefix needs a value"; exit 1; }
            shift 2
            ;;
        --json) JSON=true; shift ;;
        --rules-only) RULES_ONLY=true; shift ;;
        --help|-h) usage; exit 0 ;;
        -*)
            err "Unknown flag: $1"
            usage >&2
            exit 1
            ;;
        *)
            [[ -z "$PACKAGE" ]] || { err "Only one package ID is accepted"; exit 1; }
            PACKAGE="$1"
            shift
            ;;
    esac
done

[[ -n "$PACKAGE" ]] || { err "Package ID required"; usage >&2; exit 1; }
# The ID becomes a path segment and a URL query value. Any other character can
# escape the scratch directory or change the request.
[[ "$PACKAGE" =~ ^[A-Za-z0-9][A-Za-z0-9._-]*$ ]] || {
    err "Invalid package ID: $PACKAGE"
    exit 1
}
if [[ -n "$PREFIX" ]]; then
    [[ "$PREFIX" =~ ^[A-Z]+$ ]] || { err "--prefix must contain uppercase letters only"; exit 1; }
fi

for tool in curl jq unzip rg; do
    command -v "$tool" >/dev/null 2>&1 || { err "Missing tool: $tool"; exit 1; }
done

LOWER="$(printf '%s' "$PACKAGE" | tr '[:upper:]' '[:lower:]')"
SCRATCH="$ROOT/.opencode/tmp/analyzer-packages/$LOWER"

if [[ -z "$VERSION" ]]; then
    VERSION="$(curl -fsSL "https://azuresearch-usnc.nuget.org/query?q=packageid%3A${PACKAGE}&prerel=false" \
        | jq -r '.data[0].version // empty')"
    [[ -n "$VERSION" ]] || { err "Package not found on nuget.org: $PACKAGE"; exit 1; }
fi
# The version becomes a path segment and a URL value, whether a caller passes
# it or the search API returns it.
[[ "$VERSION" =~ ^[A-Za-z0-9][A-Za-z0-9.+-]*$ ]] || {
    err "Invalid version: $VERSION"
    exit 1
}

mkdir -p "$SCRATCH/$VERSION"
NUPKG="$SCRATCH/$VERSION/$LOWER.$VERSION.nupkg"

if [[ ! -f "$NUPKG" ]]; then
    info "Downloading $PACKAGE $VERSION" >&2
    curl -fsSL "https://api.nuget.org/v3-flatcontainer/$LOWER/$VERSION/$LOWER.$VERSION.nupkg" -o "$NUPKG"
fi

NUSPEC="$(unzip -Z1 "$NUPKG" | rg '\.nuspec$' | head -1)"
[[ -n "$NUSPEC" ]] || { err "No nuspec in $NUPKG"; exit 1; }
NUSPEC_XML="$(unzip -p "$NUPKG" "$NUSPEC")"

LICENSE="$(printf '%s' "$NUSPEC_XML" | rg -o '<license[^>]*>[^<]*</license>' | sed -E 's/<[^>]+>//g' | head -1 || true)"
if [[ -z "$LICENSE" ]]; then
    LICENSE="$(printf '%s' "$NUSPEC_XML" | rg -o '<licenseUrl>[^<]*</licenseUrl>' | sed -E 's/<[^>]+>//g' | head -1 || true)"
fi
PROJECT_URL="$(printf '%s' "$NUSPEC_XML" | rg -o '<projectUrl>[^<]*</projectUrl>' | sed -E 's/<[^>]+>//g' | head -1 || true)"
REPOSITORY="$(printf '%s' "$NUSPEC_XML" | rg -o '<repository[^>]*url="[^"]*"' | sed -E 's/.*url="([^"]*)"/\1/' | head -1 || true)"
DEV_DEPENDENCY="$(printf '%s' "$NUSPEC_XML" | rg -o '<developmentDependency>[^<]*' | sed -E 's/<[^>]+>//g' | head -1 || true)"

mapfile -t ASSETS < <(unzip -Z1 "$NUPKG" | rg '^analyzers/' | sed 's#/[^/]*$##' | sort -u)

RULES_DUMP="$SCRATCH/$VERSION/rules-dump.md"
: > "$RULES_DUMP"
while IFS= read -r member; do
    unzip -p "$NUPKG" "$member" >> "$RULES_DUMP"
    printf '\n' >> "$RULES_DUMP"
done < <(unzip -Z1 "$NUPKG" | rg -i 'AnalyzerReleases\.(Shipped|Unshipped)\.md$|(^|/)(README|readme)\.md$|^docs/.*\.md$' || true)

mapfile -t META_RULES < <({
    rg -o '^[A-Z][A-Z0-9]{1,5}[0-9]{2,4}' "$RULES_DUMP" || true
    rg -o '^\| *\[?([A-Z][A-Z0-9]{1,5}[0-9]{2,4})' -r '$1' "$RULES_DUMP" || true
    rg -o '^#+ *([A-Z][A-Z0-9]{1,5}[0-9]{2,4})' -r '$1' "$RULES_DUMP" || true
} | sort -u || true)

mapfile -t DLL_RULES < <(
    while IFS= read -r dll; do
        unzip -p "$NUPKG" "$dll" \
            | LC_ALL=C rg -ao '(?:[A-Z]\x00){2,5}(?:[0-9]\x00){2,4}' \
            | tr -d '\0' || true
    done < <(unzip -Z1 "$NUPKG" | rg '^analyzers/.*\.dll$' || true) \
        | sort -u
)

mapfile -t ALL_RULES < <(printf '%s\n' "${META_RULES[@]}" "${DLL_RULES[@]}" \
    | rg '^[A-Z][A-Z0-9]{1,5}[0-9]{2,4}$' \
    | sort -u || true)

if (( ${#META_RULES[@]} > 0 )); then
    RULE_SOURCE="metadata"
elif (( ${#DLL_RULES[@]} > 0 )); then
    RULE_SOURCE="dll"
else
    RULE_SOURCE="none"
fi

RULES=()
if [[ -n "$PREFIX" ]]; then
    mapfile -t RULES < <(printf '%s\n' "${ALL_RULES[@]}" | rg "^${PREFIX}[0-9]+$" || true)
elif (( ${#ALL_RULES[@]} > 0 )); then
    TOP_PREFIX="$(printf '%s\n' "${ALL_RULES[@]}" | sed -E 's/^([A-Z]+)[0-9]+$/\1/' | sort | uniq -c | sort -rn | awk 'NR == 1 { print $2 }')"
    TOP_COUNT="$(printf '%s\n' "${ALL_RULES[@]}" | sed -E 's/^([A-Z]+)[0-9]+$/\1/' | sort | uniq -c | sort -rn | awk 'NR == 1 { print $1 }')"
    if (( TOP_COUNT >= 3 )); then
        mapfile -t RULES < <(printf '%s\n' "${ALL_RULES[@]}" | rg "^${TOP_PREFIX}[0-9]+$" || true)
    else
        RULES=("${ALL_RULES[@]}")
    fi
fi

if [[ "$JSON" == true ]]; then
    if (( ${#ASSETS[@]} > 0 )); then
        assets_json="$(printf '%s\n' "${ASSETS[@]}" | jq -R . | jq -s .)"
    else
        assets_json='[]'
    fi
    if (( ${#RULES[@]} > 0 )); then
        rules_json="$(printf '%s\n' "${RULES[@]}" | jq -R . | jq -s .)"
    else
        rules_json='[]'
    fi
    jq -n \
        --arg id "$PACKAGE" \
        --arg version "$VERSION" \
        --arg license "$LICENSE" \
        --arg projectUrl "$PROJECT_URL" \
        --arg repository "$REPOSITORY" \
        --arg developmentDependency "$DEV_DEPENDENCY" \
        --arg ruleSource "$RULE_SOURCE" \
        --arg scratch "$SCRATCH/$VERSION" \
        --argjson assets "$assets_json" \
        --argjson rules "$rules_json" \
        '{id: $id, version: $version, license: $license, projectUrl: $projectUrl, repository: $repository, developmentDependency: $developmentDependency, ruleSource: $ruleSource, assets: $assets, rules: $rules, scratch: $scratch}'
    exit 0
fi

if [[ "$RULES_ONLY" == true ]]; then
    if (( ${#RULES[@]} > 0 )); then
        printf '%s\n' "${RULES[@]}"
    else
        err "No rule IDs found in package metadata"
    fi
    if [[ "$RULE_SOURCE" == "dll" ]]; then
        warn "Rule IDs came from analyzer DLL strings. They can include referenced IDs. Pass --prefix to narrow."
    fi
    exit 0
fi

printf '%s\n' "${BOLD}Package${RESET}: $PACKAGE"
printf '%s\n' "${BOLD}Version${RESET}: $VERSION"
printf '%s\n' "${BOLD}License${RESET}: ${LICENSE:-unknown}"
printf '%s\n' "${BOLD}Project${RESET}: ${PROJECT_URL:-unknown}"
printf '%s\n' "${BOLD}Repository${RESET}: ${REPOSITORY:-unknown}"
printf '%s\n' "${BOLD}Dev dependency${RESET}: ${DEV_DEPENDENCY:-unknown}"
printf '%s\n' "${BOLD}Scratch${RESET}: $SCRATCH/$VERSION"

printf '\n%s\n' "${BOLD}Analyzer assets${RESET}"
if (( ${#ASSETS[@]} > 0 )); then
    printf '  %s\n' "${ASSETS[@]}"
else
    printf '  none\n'
fi

printf '\n%s\n' "${BOLD}Rules${RESET} (${#RULES[@]}, source: $RULE_SOURCE)"
if (( ${#RULES[@]} > 0 )); then
    printf '  %s\n' "${RULES[@]}"
else
    printf '  none found in package metadata\n'
fi
if [[ "$RULE_SOURCE" == "dll" ]]; then
    warn "Rule IDs came from analyzer DLL strings. They can include referenced IDs. Pass --prefix to narrow."
fi

printf '\n%s\n' "${BOLD}Rule dump${RESET}: $RULES_DUMP"
