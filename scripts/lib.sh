#!/usr/bin/env bash
# Shared library for E128.Reference bash scripts.
# Source this file: source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

# macOS ships Bash 3.2 at /bin/bash. The scripts use Bash 4+ features such as mapfile. When the
# current interpreter is older, re-exec under Homebrew Bash so the caller's PATH order does not
# decide which Bash runs. A missing Homebrew Bash falls through and the script reports its own error.
if [[ "${BASH_VERSINFO[0]:-0}" -lt 4 ]]; then
    for candidate in "${HOMEBREW_PREFIX:-/opt/homebrew}/bin/bash" /opt/homebrew/bin/bash /usr/local/bin/bash; do
        if [[ -x "$candidate" ]]; then
            exec "$candidate" "$0" "$@"
        fi
    done
fi

set -euo pipefail

# ── Colors ───────────────────────────────────────
if [[ -t 1 ]]; then
    RED='\033[0;31m'
    GREEN='\033[0;32m'
    YELLOW='\033[0;33m'
    BLUE='\033[0;34m'
    DIM='\033[2m'
    BOLD='\033[1m'
    RESET='\033[0m'
else
    # BOLD is used only by the sourcing scripts, never inside this file.
    # shellcheck disable=SC2034
    RED='' GREEN='' YELLOW='' BLUE='' DIM='' BOLD='' RESET=''
fi

# ── Logging ──────────────────────────────────────
info()  { printf "${BLUE}▸${RESET} %s\n" "$*"; }
ok()    { printf "${GREEN}✓${RESET} %s\n" "$*"; }
warn()  { printf "${YELLOW}⚠${RESET} %s\n" "$*" >&2; }
err()   { printf "${RED}✗${RESET} %s\n" "$*" >&2; }
dim()   { printf "${DIM}%s${RESET}\n" "$*"; }

# ── MSBuild safeguards ───────────────────────────
# These settings stop MSBuild worker nodes and the Roslyn compiler server from outliving a command.
# Directory.Build.props sets UseSharedCompilation=true. A command-line property overrides it, and an
# environment variable does not, so every build, test, and restore call passes the property.
# The environment variable covers node reuse for every MSBuild process, including nested ones.
export MSBUILDDISABLENODEREUSE=1
# shellcheck disable=SC2034 # Used by the sourcing scripts.
DOTNET_SAFEGUARDS=(-nodeReuse:false -p:UseSharedCompilation=false)
# Under Microsoft.Testing.Platform, dotnet test forwards -nodeReuse:false to the test app, which rejects
# it. Tests take the property only.
# shellcheck disable=SC2034 # Used by the sourcing scripts.
DOTNET_TEST_SAFEGUARDS=(-p:UseSharedCompilation=false)

# ── Solution discovery ───────────────────────────
# Find the .slnx file relative to the repo root.
find_solution() {
    local root
    root="$(find_repo_root)"
    local slnx
    slnx="$(fd -e slnx --max-depth 1 . "$root" 2>/dev/null | head -1)"
    if [[ -z "$slnx" ]]; then
        err "No .slnx file found in $root"
        return 1
    fi
    echo "$slnx"
}

# Find the repo root (directory containing .git/)
find_repo_root() {
    git rev-parse --show-toplevel 2>/dev/null || {
        err "Not inside a git repository"
        return 1
    }
}

# ── JSON helpers ─────────────────────────────────
# Emit a JSON object from key=value pairs.
# Usage: json_object status=ok count=5 message="hello world"
json_object() {
    local first=true
    printf '{'
    for pair in "$@"; do
        local key="${pair%%=*}"
        local val="${pair#*=}"
        if [[ "$first" == true ]]; then
            first=false
        else
            printf ','
        fi
        # Auto-detect numbers and booleans
        if [[ "$val" =~ ^[0-9]+$ ]]; then
            printf '"%s":%s' "$key" "$val"
        elif [[ "$val" == "true" || "$val" == "false" || "$val" == "null" ]]; then
            printf '"%s":%s' "$key" "$val"
        else
            printf '"%s":"%s"' "$key" "${val//\"/\\\"}"
        fi
    done
    printf '}\n'
}

# ── PII / email detection ────────────────────────
# Email addr-spec (POSIX ERE). Placeholder domains are filtered by the helpers below.
# The local part must start with an alphanumeric character. That rule stops a
# diff marker from acting as the whole local part, so a scan of `git diff` output
# no longer reads the added line `+@AGENTS.md` as the address `+@AGENTS.md`.
# A real address still matches, because the match starts after the marker.
EMAIL_REGEX='[A-Za-z0-9][A-Za-z0-9._%+-]*@[A-Za-z0-9.-]+\.[A-Za-z]{2,}'

# Echo every real email found in the given text, one per line.
# example.com/.org/.net placeholders are intentionally excluded.
real_emails_in() {
    grep -oE "$EMAIL_REGEX" <<<"${1:-}" 2>/dev/null \
        | grep -viE '@example\.(com|org|net)$' || true
}

# Return 0 if the text contains a non-placeholder email, else 1.
contains_real_email() {
    [[ -n "$(real_emails_in "${1:-}")" ]]
}

# ── Argument parsing helpers ─────────────────────
# Check if a flag is present in args.
has_flag() {
    local flag="$1"
    shift
    for arg in "$@"; do
        [[ "$arg" == "$flag" ]] && return 0
    done
    return 1
}

# Get a named option value from args (e.g., --project foo).
get_option() {
    local name="$1"
    shift
    while [[ $# -gt 0 ]]; do
        if [[ "$1" == "$name" && $# -gt 1 ]]; then
            echo "$2"
            return 0
        fi
        shift
    done
    return 1
}

# ── Project resolution ───────────────────────────
# Fuzzy-match a project name against src/, tests/ and benchmarks/ directories.
# A path to a .csproj file passes through unchanged, so a scratch probe under
# .claude/tmp/ builds through this script too.
resolve_project() {
    local name="$1"
    if [[ "$name" == *.csproj && -f "$name" ]]; then
        printf '%s\n' "$name"
        return
    fi
    local root
    root="$(find_repo_root)"
    local match
    match="$(fd -t d --max-depth 2 "$name" "$root/src" "$root/tests" "$root/benchmarks" 2>/dev/null | head -1)"
    if [[ -n "$match" ]]; then
        fd -e csproj --max-depth 1 . "$match" 2>/dev/null | head -1
    fi
}

# ── Changed files ────────────────────────────────
# Get list of .cs files changed in the working tree (staged + unstaged).
changed_cs_files() {
    local root
    root="$(find_repo_root)"
    {
        git -C "$root" diff --name-only --diff-filter=d HEAD -- '*.cs' 2>/dev/null
        git -C "$root" diff --name-only --diff-filter=d --cached HEAD -- '*.cs' 2>/dev/null
    } | sort -u
}

# ── Change set identity ──────────────────────────
# Hash the content of the change set from a base commit to the working tree.
# A temporary index makes the hash independent of the staging state, so a green
# check stays valid whether or not the files are staged.
# Usage: change_set_hash [BASE_REF]
change_set_hash() {
    local root base default_ref gitdir tmp tree
    root="$(find_repo_root)"
    base="${1:-}"
    if [[ -z "$base" ]]; then
        default_ref="$(git -C "$root" symbolic-ref -q --short refs/remotes/origin/HEAD 2>/dev/null || true)"
        base="${default_ref:-origin/main}"
    fi
    base="$(git -C "$root" merge-base "$base" HEAD 2>/dev/null || git -C "$root" rev-parse HEAD)"
    gitdir="$(git -C "$root" rev-parse --absolute-git-dir)"
    tmp="$(mktemp "$gitdir/change-set.XXXXXX")"
    rm -f "$tmp"
    GIT_INDEX_FILE="$tmp" git -C "$root" read-tree "$base"
    GIT_INDEX_FILE="$tmp" git -C "$root" add --all
    tree="$(GIT_INDEX_FILE="$tmp" git -C "$root" write-tree)"
    rm -f "$tmp"
    printf '%s\n' "$tree"
}

# ── Timestamp ────────────────────────────────────
iso_timestamp() {
    date -u +"%Y-%m-%dT%H:%M:%SZ"
}
