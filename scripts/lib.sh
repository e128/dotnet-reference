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

# Read lines on stdin and print a JSON array of the non-empty lines.
# Usage: printf '%s\n' "${items[@]+"${items[@]}"}" | json_lines_array
json_lines_array() {
    jq -R -s 'split("\n") | map(select(length > 0))'
}

# ── Allowlist reading ────────────────────────────
# Print the first field of every line in FILE, one per line. Comment and blank lines are skipped.
# A missing FILE prints nothing.
# Usage: read_allowlist FILE
read_allowlist() {
    [[ -f "$1" ]] || return 0
    rg -v '^#|^$' "$1" | awk '{print $1}' || true
}

# ── Directory lock ───────────────────────────────
# Take LOCK as a symbolic link whose target is the owner PID. `ln -s` creates the link and its
# content in one atomic step, so no reader ever sees a lock without an owner. (The earlier
# mkdir-then-write scheme had that gap, and a second process could reclaim a live lock.)
# A lock whose owner is gone is reclaimed under the LOCK.reclaim mutex, so two reclaimers
# cannot both enter. A directory lock with LOCK/pid from the earlier scheme is still read.
# Return 0 when the lock is held. Return 1 and set DIR_LOCK_OWNER when a live process owns it.
# Return 2 when the lock cannot be taken.
# The caller prints its own message and sets its own EXIT trap that calls release_dir_lock.
# Usage: acquire_dir_lock LOCK
DIR_LOCK_OWNER=""
acquire_dir_lock() {
    local lock="$1" gate="$1.reclaim" owner="" tries=0
    DIR_LOCK_OWNER=""
    [[ -d "$(dirname "$lock")" ]] || return 2

    while [[ $tries -lt 100 ]]; do
        tries=$((tries + 1))
        if [[ -d "$lock" && ! -L "$lock" ]]; then
            owner="$(cat "$lock/pid" 2>/dev/null || true)"
            if [[ -n "$owner" ]] && ps -p "$owner" > /dev/null 2>&1; then
                # shellcheck disable=SC2034 # Read by the sourcing scripts.
                DIR_LOCK_OWNER="$owner"
                return 1
            fi
            rm -f "$lock/pid"
            rmdir "$lock" 2>/dev/null || return 2
            continue
        fi
        if ln -s "$$" "$lock" 2>/dev/null; then
            return 0
        fi
        owner="$(readlink "$lock" 2>/dev/null || true)"
        if [[ -z "$owner" ]]; then
            continue
        fi
        if ps -p "$owner" > /dev/null 2>&1; then
            # shellcheck disable=SC2034 # Read by the sourcing scripts.
            DIR_LOCK_OWNER="$owner"
            return 1
        fi
        if mkdir "$gate" 2>/dev/null; then
            if [[ "$(readlink "$lock" 2>/dev/null || true)" == "$owner" ]]; then
                rm -f "$lock"
            fi
            rmdir "$gate"
            continue
        fi
        # A reclaimer holds the gate for a few milliseconds. A gate older than the retry budget
        # belongs to a killed reclaimer.
        if [[ $tries -gt 50 ]]; then
            rmdir "$gate" 2>/dev/null || true
        fi
        sleep 0.05
    done
    return 2
}

# Release the lock taken by acquire_dir_lock. A link that another process owns stays.
# Usage: release_dir_lock LOCK
release_dir_lock() {
    if [[ -L "$1" ]]; then
        if [[ "$(readlink "$1" 2>/dev/null || true)" == "$$" ]]; then
            rm -f "$1"
        fi
        return 0
    fi
    rm -f "$1/pid"
    rmdir "$1" 2>/dev/null || true
}

# ── Allowlist ratchet ────────────────────────────
# An allowlist freezes existing debt. Its entry count may fall, and it may never rise against the
# merge base unless the merge base already holds a "# ratchet-approved: COUNT REASON" line whose
# COUNT covers the new count. A marker added in the proposed change approves nothing, so an agent
# cannot approve its own growth. A maintainer lands the marker first, then the growth can ship.
# Set RATCHET_TREND to one summary line. Return 1 on unapproved growth.
# Usage: allowlist_ratchet FILE [BASE_SHA]
RATCHET_TREND=""
allowlist_ratchet() {
    local file="$1" root base rel now before base_text marker approved=0 count
    root="$(find_repo_root)"
    base="${2:-}"
    [[ -n "$base" ]] || base="$(merge_base_or_head "$(default_base_ref)")"
    rel="${file#"$root/"}"
    now="$(read_allowlist "$file" | wc -l | tr -d ' ')"
    base_text="$(git -C "$root" show "$base:$rel" 2>/dev/null || true)"
    before="$(printf '%s\n' "$base_text" | rg -c -v '^#|^$' || true)"
    before="${before:-0}"
    while IFS= read -r marker; do
        [[ -n "$marker" ]] || continue
        count="$(printf '%s\n' "$marker" | rg -o -r '$1' '^# ratchet-approved: ([0-9]+) +\S')"
        if [[ "$count" -gt "$approved" ]]; then approved="$count"; fi
    done < <(printf '%s\n' "$base_text" | rg '^# ratchet-approved: [0-9]+ +\S' 2>/dev/null || true)

    local delta=$((now - before)) sign=""
    if [[ $delta -ge 0 ]]; then sign="+"; fi
    # shellcheck disable=SC2034 # Read by the sourcing scripts.
    RATCHET_TREND="$rel: $now entries (base $before, $sign$delta)"
    if [[ $now -le $before ]]; then
        return 0
    fi
    if [[ $approved -ge $now ]]; then
        RATCHET_TREND+=", growth approved"
        return 0
    fi
    RATCHET_TREND+=", unapproved growth"
    return 1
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
# .opencode/tmp/ builds through this script too.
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

# ── Base ref ─────────────────────────────────────
# Print the default branch ref: origin/HEAD, then origin/main, then main. The last name prints even
# when no ref resolves, and merge_base_or_head then falls back to HEAD.
# Usage: default_base_ref
default_base_ref() {
    local root ref
    root="$(find_repo_root)"
    ref="$(git -C "$root" symbolic-ref -q --short refs/remotes/origin/HEAD 2>/dev/null || true)"
    if [[ -z "$ref" ]]; then
        for ref in origin/main main; do
            if git -C "$root" rev-parse --verify -q "$ref^{commit}" > /dev/null 2>&1; then
                break
            fi
        done
    fi
    printf '%s\n' "$ref"
}

# Print the merge base of REF and HEAD. Print HEAD when REF has no merge base, so a fresh clone
# still gets a change set.
# Usage: merge_base_or_head REF
merge_base_or_head() {
    local root
    root="$(find_repo_root)"
    git -C "$root" merge-base "$1" HEAD 2>/dev/null || git -C "$root" rev-parse HEAD
}

# ── Change set identity ──────────────────────────
# Hash the content of the change set from a base commit to the working tree.
# A temporary index makes the hash independent of the staging state, so a green
# check stays valid whether or not the files are staged.
# Usage: change_set_hash [BASE_REF]
change_set_hash() {
    local root base gitdir tmp tree
    root="$(find_repo_root)"
    base="${1:-}"
    [[ -n "$base" ]] || base="$(default_base_ref)"
    base="$(merge_base_or_head "$base")"
    gitdir="$(git -C "$root" rev-parse --absolute-git-dir)"
    tmp="$(mktemp "$gitdir/change-set.XXXXXX")"
    rm -f "$tmp"
    GIT_INDEX_FILE="$tmp" git -C "$root" read-tree "$base"
    GIT_INDEX_FILE="$tmp" git -C "$root" add --all
    tree="$(GIT_INDEX_FILE="$tmp" git -C "$root" write-tree)"
    rm -f "$tmp"
    printf '%s\n' "$tree"
}

# Hash the change set the way change_set_hash does, with lode/ and plans/ held at the base
# version. lode/decisions/ stays in, because the architecture tests read it. A Lode edit or a
# timestamp bump then leaves this hash alone, so check.sh reuses the build and test results.
# Ceiling: a deleted Lode file that a docs/ link names also keeps this hash. CI still runs the
# link test on every push.
# Usage: code_change_set_hash [BASE_REF]
code_change_set_hash() {
    local root base gitdir tmp tree
    root="$(find_repo_root)"
    base="${1:-}"
    [[ -n "$base" ]] || base="$(default_base_ref)"
    base="$(merge_base_or_head "$base")"
    gitdir="$(git -C "$root" rev-parse --absolute-git-dir)"
    tmp="$(mktemp "$gitdir/code-set.XXXXXX")"
    rm -f "$tmp"
    GIT_INDEX_FILE="$tmp" git -C "$root" read-tree "$base"
    GIT_INDEX_FILE="$tmp" git -C "$root" add --all -- . ':(exclude)lode' ':(exclude)plans'
    if [[ -d "$root/lode/decisions" ]]; then
        GIT_INDEX_FILE="$tmp" git -C "$root" add --all -- lode/decisions
    fi
    tree="$(GIT_INDEX_FILE="$tmp" git -C "$root" write-tree)"
    rm -f "$tmp"
    printf '%s\n' "$tree"
}

# ── Check stamp ──────────────────────────────────
# check.sh writes the stamp after a green run. commit.sh reads it to prove a check covers the tree.
# The file holds "hash TREE", "codehash TREE", and "gates TOKEN TOKEN ...". This block owns the
# format. The code hash comes from code_change_set_hash.
CHECK_STAMP_FILE=".opencode/tmp/check-pass"
CHECK_STAMP_HASH=""
CHECK_STAMP_CODE_HASH=""
CHECK_STAMP_GATES=""

# precommit.sh writes the staged tree here after a clean scan. commit.sh reuses the scan only
# when the staged tree still matches.
# shellcheck disable=SC2034 # Read by the sourcing scripts.
PRECOMMIT_STAMP_FILE=".opencode/tmp/precommit-pass"

# Read the stamp under ROOT into CHECK_STAMP_HASH, CHECK_STAMP_CODE_HASH, and CHECK_STAMP_GATES.
# All stay empty when no stamp exists. CHECK_STAMP_GATES carries a space on each side, so a match
# tests " NAME ".
# Usage: read_check_stamp ROOT
read_check_stamp() {
    local stamp="$1/$CHECK_STAMP_FILE" key value
    CHECK_STAMP_HASH=""
    CHECK_STAMP_CODE_HASH=""
    CHECK_STAMP_GATES=""
    [[ -f "$stamp" ]] || return 0
    while read -r key value; do
        # shellcheck disable=SC2034 # Read by the sourcing scripts.
        case "$key" in
            hash) CHECK_STAMP_HASH="$value" ;;
            codehash) CHECK_STAMP_CODE_HASH="$value" ;;
            gates) CHECK_STAMP_GATES=" $value " ;;
        esac
    done < "$stamp"
}

# True when the stamp read by read_check_stamp satisfies GATE. Gate `test` accepts a plain test
# token or any coverage token. Gate `test+coverage` needs the token for BASE. Any other gate needs
# its own token.
# Usage: stamp_satisfies GATE [BASE]
stamp_satisfies() {
    local gate="$1" base="${2:-}"
    if [[ "$gate" == test+coverage ]]; then
        [[ -n "$base" && "$CHECK_STAMP_GATES" == *" test+coverage@$base "* ]]
        return
    fi
    [[ "$CHECK_STAMP_GATES" == *" $gate "* ]] && return 0
    [[ "$gate" == test && "$CHECK_STAMP_GATES" == *" test+coverage@"* ]]
}

# Print TOKENS with the coverage token bound to BASE, ready for write_check_stamp.
# Usage: stamp_bind_coverage BASE TOKEN...
stamp_bind_coverage() {
    local base="$1" token out=()
    shift
    for token in "$@"; do
        if [[ "$token" == test+coverage ]]; then
            out+=("test+coverage@$base")
        else
            out+=("$token")
        fi
    done
    printf '%s' "${out[*]}"
}

# Write the stamp under ROOT through a temporary file, so a reader never sees half a stamp.
# Usage: write_check_stamp ROOT HASH GATES [CODE_HASH]
write_check_stamp() {
    local stamp="$1/$CHECK_STAMP_FILE" tmp="$1/$CHECK_STAMP_FILE.$$"
    {
        printf 'hash %s\n' "$2"
        if [[ -n "${4:-}" ]]; then
            printf 'codehash %s\n' "$4"
        fi
        printf 'gates %s\n' "$3"
    } > "$tmp" && mv "$tmp" "$stamp"
}

# ── Timestamp ────────────────────────────────────
iso_timestamp() {
    date -u +"%Y-%m-%dT%H:%M:%SZ"
}
