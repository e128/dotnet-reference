#!/usr/bin/env bash
# Audit README claims against the repository source of truth.
# Compares install-snippet versions, the SDK requirement, the root project
# table, and the two generated table diffs. Pure string compare and set-diff,
# so it needs no judgment. With --fix, apply the line-level findings and
# report what remains.
#
# Usage: readme-audit.sh [--json] [--fix] [--help]
#
# The exit status is 0 whether or not drift is found. Read `status` from the
# output. A caller that treated a drift finding as a script failure would never
# see the finding list.
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
JSON=false
FIX=false

for arg in "$@"; do
    case "$arg" in
        --json) JSON=true ;;
        --fix) FIX=true ;;
        -h | --help)
            cat <<'EOF'
readme-audit.sh — README claims against the source of truth

Options:
  --json   Emit {"status":"clean|drift","count":N,"findings":[...],"applied":[...]}
  --fix    Apply line-level fixes (install version, SDK requirement) and re-audit
  --help   Show this help

Each finding carries: file, line, check, expected, actual. Line 0 means the
finding points at a table row set, not one line. --fix reports structural
findings (line 0) as remaining because they need judgment.
EOF
            exit 0
            ;;
        *)
            err "Unknown flag: $arg"
            exit 1
            ;;
    esac
done

FINDINGS="$(mktemp)"
APPLIED="$(mktemp)"
trap 'rm -f "$FINDINGS" "$APPLIED"' EXIT

add_finding() {
    printf '%s\t%s\t%s\t%s\t%s\n' "$1" "$2" "$3" "$4" "$5" >> "$FINDINGS"
}

add_applied() {
    printf '%s\t%s\t%s\t%s\t%s\n' "$1" "$2" "$3" "$4" "$5" >> "$APPLIED"
}

apply_fix() {
    local file=$1 line=$2 check=$3 expected=$4 actual=$5
    local path="$file"
    [[ "$path" == /* ]] || path="$ROOT/$path"
    [[ -f "$path" ]] || return 1
    [[ "$line" =~ ^[0-9]+$ && "$line" -gt 0 ]] || return 1
    local -a lines
    mapfile -t lines < "$path"
    local index=$((line - 1))
    [[ $index -lt ${#lines[@]} ]] || return 1
    local text="${lines[$index]}"
    local new=""
    case "$check" in
        "SDK requirement")
            new="${text/$actual/$expected}"
            ;;
        install\ version\ for\ *)
            new="${text/Version=\"$actual\"/Version=\"$expected\"}"
            ;;
        *)
            return 1
            ;;
    esac
    [[ "$new" != "$text" ]] || return 1
    lines[$index]="$new"
    local tmp
    tmp="$(mktemp)"
    printf '%s\n' "${lines[@]}" > "$tmp"
    cat "$tmp" > "$path"
    rm -f "$tmp"
    return 0
}

collect_findings() {
    : > "$FINDINGS"

    # ── Install snippet version ──────────────────────
    # A packable project README must quote the csproj version.
    for csproj in "$ROOT"/src/*/*.csproj; do
        [[ -f "$csproj" ]] || continue
        readme="$(dirname "$csproj")/README.md"
        [[ -f "$readme" ]] || continue

        package="$(rg -o -r '$1' '<PackageId>([^<]+)</PackageId>' "$csproj" --no-filename | head -1 || true)"
        version="$(rg -o -r '$1' '<Version>([^<]+)</Version>' "$csproj" --no-filename | head -1 || true)"
        [[ -n "$package" && -n "$version" ]] || continue

        while IFS= read -r hit; do
            [[ -n "$hit" ]] || continue
            line="${hit%%:*}"
            text="${hit#*:}"
            documented="$(printf '%s' "$text" | rg -o -r '$1' 'Version="([^"]+)"' || true)"
            [[ "$documented" == "$version" ]] ||
                add_finding "$readme" "$line" "install version for $package" "$version" "$documented"
        done < <(rg -n --no-heading "Include=\"$package\" Version=\"" "$readme" || true)
    done

    # ── SDK requirement ──────────────────────────────
    sdk="$(jq -r '.sdk.version' "$ROOT/global.json")"
    sdk_band="${sdk%.*}"
    sdk_hit="$(rg -n --no-heading '^\| *\.NET SDK *\| *[0-9]+\.[0-9]+\+' "$ROOT/README.md" | head -1 || true)"
    if [[ -n "$sdk_hit" ]]; then
        line="${sdk_hit%%:*}"
        text="${sdk_hit#*:}"
        documented="$(printf '%s' "$text" | rg -o -r '$1' '\| *([0-9]+\.[0-9]+)\+' || true)"
        [[ "$documented" == "$sdk_band" ]] ||
            add_finding "README.md" "$line" "SDK requirement" "$sdk_band+" "$documented+"
    fi

    # ── Project table ────────────────────────────────
    # A row whose bolded name carries a dot is a project claim. The other rows name
    # tools and documents, so they stay out of the set.
    solution="$(fd -e slnx -1 . "$ROOT" | head -1)"
    solution_projects="$(rg -o -r '$1' 'Path="[^"]*/([^/"]+)\.csproj"' "$solution" | sort -u)"
    readme_projects="$(rg -o -r '$1' '^\| \*\*([A-Za-z0-9.]+)\*\*' "$ROOT/README.md" | rg '\.' | sort -u || true)"

    while IFS= read -r name; do
        [[ -n "$name" ]] || continue
        rg -qxF "$name" <<< "$readme_projects" ||
            add_finding "README.md" "0" "project table omits $name" "$name" "absent"
    done <<< "$solution_projects"

    while IFS= read -r name; do
        [[ -n "$name" ]] || continue
        rg -qxF "$name" <<< "$solution_projects" ||
            add_finding "README.md" "0" "project table lists unknown $name" "absent" "$name"
    done <<< "$readme_projects"

    # ── Generated tables ─────────────────────────────
    analyzer_json="$("$ROOT/scripts/readme-table-diff.sh" --analyzer --json)"
    if [[ "$(jq -r '.drift' <<< "$analyzer_json")" == "true" ]]; then
        while IFS= read -r item; do
            add_finding "src/E128.Analyzers/README.md" "0" "analyzer rule table" "in sync" "$item"
        done < <(jq -r '[(.missing_from_readme[]?), (.extra_in_readme[]?), (.code_fix_mismatches[]?)] | .[] | tostring' <<< "$analyzer_json")
    fi

    scripts_json="$("$ROOT/scripts/readme-table-diff.sh" --json)"
    if [[ "$(jq -r '.drift' <<< "$scripts_json")" == "true" ]]; then
        while IFS= read -r item; do
            add_finding "scripts/README.md" "0" "script table" "in sync" "$item"
        done < <(jq -r '[(.missing_from_readme[]?), (.extra_in_readme[]?)] | .[] | tostring' <<< "$scripts_json")
    fi
}

collect_findings

if [[ "$FIX" == true ]]; then
    while IFS=$'\t' read -r file line check expected actual; do
        [[ -n "$file" ]] || continue
        apply_fix "$file" "$line" "$check" "$expected" "$actual" || continue
        add_applied "$file" "$line" "$check" "$expected" "$actual"
    done < "$FINDINGS"
    collect_findings
fi

# ── Report ───────────────────────────────────────
count="$(awk 'END { print NR + 0 }' "$FINDINGS")"
applied_count="$(awk 'END { print NR + 0 }' "$APPLIED")"
status="clean"
((count == 0)) || status="drift"

if $JSON; then
    findings_json="$(jq -Rn '[inputs | split("\t") | {file: .[0], line: .[1], check: .[2], expected: .[3], actual: .[4]}]' < "$FINDINGS")"
    applied_json="$(jq -Rn '[inputs | split("\t") | {file: .[0], line: .[1], check: .[2], expected: .[3], actual: .[4]}]' < "$APPLIED")"
    printf '{"status":"%s","count":%s,"findings":%s,"applied":%s}\n' \
        "$status" "$count" "$findings_json" "$applied_json"
else
    while IFS=$'\t' read -r file line check expected actual; do
        [[ -n "$file" ]] || continue
        printf 'fixed %s:%s: %s (expected %s, found %s)\n' "$file" "$line" "$check" "$expected" "$actual"
    done < "$APPLIED"
    if ((count == 0)); then
        if ((applied_count > 0)); then
            ok "README audit clean ($applied_count fixed)"
        else
            ok "README audit clean"
        fi
    else
        while IFS=$'\t' read -r file line check expected actual; do
            [[ -n "$file" ]] || continue
            printf '%s:%s: %s (expected %s, found %s)\n' "$file" "$line" "$check" "$expected" "$actual"
        done < "$FINDINGS"
    fi
fi
