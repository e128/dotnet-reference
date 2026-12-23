#!/usr/bin/env bash
# Check every Microsoft.CodeAnalysis* pin that loads into a compiler host against its band.
# Usage: roslyn-band-check.sh [--self-test] [--help]
#
# A packed assembly loads into the host of its package folder, and a pin above that band fails
# with CS9057 on every consumer of the band. CodeStyle loads into this repository's SDK compiler,
# so its pin must not pass the SDK Roslyn version. Band drift reached consumers five times before
# this check covered every pin (finding A8-2 in plans/2026-12-22T234147Z-hardening-audit-report.md).
#
# PINS rows: project, package, band source.
#   lowest  the lowest analyzers/dotnet/roslynX.Y/cs folder in E128.Analyzers.csproj (major.minor equal)
#   union   the folder that packs E128.Analyzers.Union.dll (major.minor equal)
#   sdk     the Roslyn version of the SDK that global.json selects (major.minor at or below)
# EXEMPT lists the other Microsoft.CodeAnalysis* pins and why no host band applies. A new pin in
# Directory.Packages.props that sits in neither list fails the check.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

PINS=(
    "E128.Analyzers Microsoft.CodeAnalysis.CSharp lowest"
    "E128.Analyzers.CodeFixers Microsoft.CodeAnalysis.CSharp.Workspaces lowest"
    "E128.Analyzers.Union Microsoft.CodeAnalysis.CSharp union"
    "E128.Analyzers Microsoft.CodeAnalysis.CSharp.CodeStyle sdk"
)
EXEMPT=(
    "Microsoft.CodeAnalysis.Analyzers"               # meta-analyzer built against an older Roslyn
    "Microsoft.CodeAnalysis.BannedApiAnalyzers"      # meta-analyzer built against an older Roslyn
    "Microsoft.CodeAnalysis.PublicApiAnalyzers"      # meta-analyzer built against an older Roslyn
    "Microsoft.CodeAnalysis.CSharp.Analyzer.Testing" # test harness, runs in the test process
    "Microsoft.CodeAnalysis.CSharp.CodeFix.Testing"  # test harness, runs in the test process
)

# Print 0 when PIN fits BAND under MODE (equal or at-most), else 1.
# Usage: pin_fits PIN BAND MODE
pin_fits() {
    local pin="$1" band="$2" mode="$3" minor
    minor="$(printf '%s\n' "$pin" | cut -d. -f1-2)"
    case "$mode" in
        equal) [[ "$minor" == "$band" ]] ;;
        at-most) [[ "$(printf '%s\n%s\n' "$minor" "$band" | sort -V | tail -1)" == "$band" ]] ;;
        *) return 1 ;;
    esac
}

if [[ "${1:-}" == "--help" ]]; then
    sed -n '2,3p' "${BASH_SOURCE[0]}" | sed 's/^# //'
    exit 0
fi

if [[ "${1:-}" == "--self-test" ]]; then
    failures=0
    expect_fit() {
        local want="$1"
        shift
        if pin_fits "$@"; then got=0; else got=1; fi
        if [[ "$got" -eq "$want" ]]; then
            printf 'PASS %s\n' "$*"
        else
            printf 'FAIL %s: expected %s, got %s\n' "$*" "$want" "$got"
            failures=$((failures + 1))
        fi
    }
    expect_fit 0 5.9.0 5.9 equal
    expect_fit 1 5.10.0 5.9 equal
    expect_fit 0 5.12.0 5.12 equal
    expect_fit 1 5.13.0 5.12 equal
    expect_fit 0 5.12.0 5.12 at-most
    expect_fit 0 5.9.0 5.12 at-most
    expect_fit 1 5.13.0 5.12 at-most
    expect_fit 1 6.0.0 5.12 at-most
    [[ "$failures" -eq 0 ]]
    exit
fi
[[ $# -eq 0 ]] || { err "Unknown argument: $1"; exit 1; }

ROOT="$(find_repo_root)"
CSPROJ="$ROOT/src/E128.Analyzers/E128.Analyzers.csproj"

LOWEST_BAND="$(rg -o 'analyzers/dotnet/roslyn([0-9]+\.[0-9]+)/cs' -r '$1' "$CSPROJ" | sort -V | head -1)"
UNION_BAND="$(rg -U -o -r '$1' 'UnionOutputPath\)"\s*\n\s*Pack="true"\s*\n\s*PackagePath="analyzers/dotnet/roslyn([0-9]+\.[0-9]+)/cs"' "$CSPROJ" | sort -V | head -1)"

SDK_VERSION="$(cd "$ROOT" && dotnet --version)"
SDK_DIR="$(cd "$ROOT" && dotnet --list-sdks | awk -v v="$SDK_VERSION" '$1 == v { sub(/^[^[]*\[/, ""); sub(/\]$/, ""); print; exit }')"
SDK_BAND="$(rg -o -m1 -r '$1' '"Microsoft\.CodeAnalysis\.CSharp/([0-9]+\.[0-9]+)\.' "$SDK_DIR/$SDK_VERSION/Roslyn/bincore/csc.deps.json" 2>/dev/null || true)"

for name in LOWEST_BAND UNION_BAND SDK_BAND; do
    if [[ -z "${!name}" ]]; then
        err "Cannot resolve $name. The check reads $CSPROJ and the SDK compiler at $SDK_DIR/$SDK_VERSION."
        exit 1
    fi
done

# The consumer host guard in the package targets must name the lowest folder band.
GUARD_BAND="$(rg 'VersionLessThan' "$ROOT/src/E128.Analyzers/build/E128.Analyzers.targets" |
    rg -o "'[0-9]+\.[0-9]+'" | tr -d "'")"
if [[ "$GUARD_BAND" != "$LOWEST_BAND" ]]; then
    err "The package folder band is '$LOWEST_BAND' and the host guard band is '$GUARD_BAND'. They must match."
    exit 1
fi

declare -A VERSIONS=()
load_versions() {
    local project="$1" line
    [[ -n "${VERSIONS[$project]+set}" ]] && return 0
    line="$(dotnet msbuild "$ROOT/src/$project/$project.csproj" -nologo "${DOTNET_SAFEGUARDS[@]}" -getItem:PackageVersion |
        jq -r '.Items.PackageVersion[] | select(.Identity | startswith("Microsoft.CodeAnalysis")) | "\(.Identity)=\(.Version)"' |
        tr '\n' ' ')"
    VERSIONS[$project]=" $line"
}

failures=0
for row in "${PINS[@]}"; do
    read -r project package source <<< "$row"
    load_versions "$project"
    pin="$(printf '%s\n' "${VERSIONS[$project]}" | rg -o -r '$1' " $package=(\S+)" | head -1 || true)"
    case "$source" in
        lowest) band="$LOWEST_BAND"; mode=equal ;;
        union) band="$UNION_BAND"; mode=equal ;;
        sdk) band="$SDK_BAND"; mode=at-most ;;
    esac
    if [[ -z "$pin" ]]; then
        err "No $package version resolved for $project"
        failures=$((failures + 1))
    elif pin_fits "$pin" "$band" "$mode"; then
        ok "$project pins $package $pin ($source band $band)"
    else
        err "$project pins $package $pin outside the $source band $band. A host on that band fails with CS9057."
        failures=$((failures + 1))
    fi
done

# Every Microsoft.CodeAnalysis* pin must be classified, so a new pin cannot skip the check.
known=" ${EXEMPT[*]} "
for row in "${PINS[@]}"; do
    read -r _ package _ <<< "$row"
    known+="$package "
done
while IFS= read -r package; do
    if [[ "$known" != *" $package "* ]]; then
        err "Unclassified pin $package in Directory.Packages.props. Add it to PINS or EXEMPT in ${BASH_SOURCE[0]##*/}."
        failures=$((failures + 1))
    fi
done < <(rg -o -r '$1' 'PackageVersion Include="(Microsoft\.CodeAnalysis[^"]*)"' "$ROOT/Directory.Packages.props" | sort -u)

[[ "$failures" -eq 0 ]]
