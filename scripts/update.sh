#!/usr/bin/env bash
# Check for outdated NuGet packages and optionally GitHub Actions versions.
# Usage: update.sh [--apply] [--actions] [--json]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
APPLY=false; JSON=false; ACTIONS=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --apply)   APPLY=true ;;
        --json)    JSON=true ;;
        --actions) ACTIONS=true ;;
        *)         err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

SOLUTION="$(find_solution)"

# ── NuGet packages ───────────────────────────────
PROPS="$ROOT/Directory.Packages.props"

if [[ "$APPLY" == true ]]; then
    # dotnet-outdated rewrites the central PackageVersion lines under CPM.
    # Lock the major version so it does not cross a .NET major, and revert the
    # file when the new graph does not restore.
    if [[ ! -f "$PROPS" ]]; then
        err "Central package file not found: $PROPS"
        exit 1
    fi
    backup="$(mktemp "${TMPDIR:-/tmp}/dp-backup.XXXXXX")"
    cp "$PROPS" "$backup"
    # The base analyzer build pins the lowest Roslyn band the package supports.
    # dotnet-outdated raises that band to the current pin and breaks the split.
    # Capture the base-band pins, then restore them after the upgrade.
    base_band=()
    while IFS= read -r line; do
        if [[ "$line" == *"!="* ]]; then
            continue
        fi
        pkg=$(printf '%s\n' "$line" | rg -o 'Include="[^"]+"' | head -1 || true)
        ver=$(printf '%s\n' "$line" | rg -o 'Version="[^"]+"' | head -1 || true)
        pkg="${pkg#Include=\"}"; pkg="${pkg%\"}"
        ver="${ver#Version=\"}"; ver="${ver%\"}"
        if [[ -n "$pkg" && -n "$ver" ]]; then
            base_band+=("$pkg=$ver")
        fi
    done < <(rg 'E128\.Analyzers' "$PROPS" || true)
    info "Updating outdated NuGet packages (version lock: major)..."
    # CodeStyle loads into this repository's SDK compiler, so its pin must stay at or below
    # the SDK Roslyn band. Excluding it stops an upgrade from crossing the band (CS9057).
    if ! dotnet outdated "$SOLUTION" --upgrade --version-lock Major \
        --exclude "Microsoft.CodeAnalysis.CSharp.CodeStyle" 2>&1; then
        cp "$backup" "$PROPS"
        rm -f "$backup"
        err "Package update failed. Reverted $PROPS."
        exit 1
    fi
    if [[ ${#base_band[@]} -gt 0 ]]; then
        pin_table=$(printf '%s;' "${base_band[@]}")
        pin_table="${pin_table%;}"
        tmp_props=$(mktemp)
        awk -v pins="$pin_table" '
            BEGIN { n = split(pins, a, ";"); for (i = 1; i <= n; i++) { split(a[i], kv, "="); map[kv[1]] = kv[2] } }
            $0 ~ /E128\.Analyzers/ && $0 !~ /!=/ {
                for (p in map) {
                    if (index($0, "Include=\"" p "\"") > 0) {
                        sub(/Version="[^"]*"/, "Version=\"" map[p] "\"")
                        break
                    }
                }
            }
            { print }
        ' "$PROPS" > "$tmp_props" && mv "$tmp_props" "$PROPS"
    fi
    if dotnet restore "$SOLUTION" "${DOTNET_SAFEGUARDS[@]}" >/dev/null 2>&1; then
        # dotnet-outdated drops the trailing newline when it rewrites the file.
        if [[ -s "$PROPS" && "$(tail -c 1 "$PROPS")" != "" ]]; then
            printf '\n' >> "$PROPS"
        fi
        info "Restore passed. Central versions updated."
        rm -f "$backup"
    else
        cp "$backup" "$PROPS"
        rm -f "$backup"
        err "Restore failed after update. Reverted $PROPS."
        exit 1
    fi
else
    if [[ "$JSON" == true ]]; then
        output=$(dotnet outdated "$SOLUTION" 2>&1 || true)
        outdated_count=$(printf '%s\n' "$output" | awk '/ -> /{print $1}' | sort -u | wc -l)
        outdated_count="${outdated_count// /}"
        json_object status=ok outdated="$outdated_count"
    else
        info "Checking NuGet packages..."
        if ! output=$(dotnet outdated "$SOLUTION" 2>&1); then
            err "dotnet outdated failed. Install it with: dotnet tool install -g dotnet-outdated-tool"
            printf '%s\n' "$output"
            exit 1
        fi
        printf '%s\n' "$output"
    fi
fi

# ── GitHub Actions ───────────────────────────────
if [[ "$ACTIONS" == true ]]; then
    echo
    info "Checking GitHub Actions versions..."
    WORKFLOW_DIR="$ROOT/.github/workflows"
    if [[ -d "$WORKFLOW_DIR" ]]; then
        # Extract uses: lines and show current versions
        rg -o 'uses:\s*\S+' "$WORKFLOW_DIR" --no-heading --no-filename 2>/dev/null | while IFS= read -r line; do
            action="${line#uses:}"
            action="${action# }"
            if [[ -n "$action" ]]; then
                printf "  %s\n" "$action"
            fi
        done
        dim "Check https://github.com/actions for latest versions"
    else
        dim "No .github/workflows/ directory found"
    fi
fi
