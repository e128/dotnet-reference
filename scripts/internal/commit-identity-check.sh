#!/usr/bin/env bash
# Fail when a commit author or committer is not an approved repository identity.
# The scan covers main and every origin ref. Local-only branches are scratch
# space, and stale pre-rewrite branches there must not block a local ship.
# Usage: commit-identity-check.sh [--repo DIR] [--self-test]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

REPO=""
SELF_TEST=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --repo)
            REPO="${2:-}"
            shift 2
            ;;
        --self-test)
            SELF_TEST=true
            shift
            ;;
        -h | --help)
            printf 'Usage: commit-identity-check.sh [--repo DIR] [--self-test]\n'
            exit 0
            ;;
        *)
            err "Unknown flag: $1"
            exit 2
            ;;
    esac
done

ALLOWED_EMAILS=(
    "30500177+e128@users.noreply.github.com"
    "29139614+renovate[bot]@users.noreply.github.com"
    "noreply@github.com"
)

ALLOWED_NAMES=(
    "E128 maintainers"
    "renovate[bot]"
    "GitHub"
)

# A historical author name stays accepted through its git blob hash, so the
# personal name itself never appears in a committed file.
LEGACY_NAME_HASHES=(
    "f03b5d954d985e81df55bb2e95676d727ebfd91b"
)

SELF_TEST_DIR=""

cleanup() {
    if [[ -n "$SELF_TEST_DIR" ]]; then
        rm -rf "$SELF_TEST_DIR"
    fi
}

trap cleanup EXIT

name_approved() {
    local value="$1"
    if contains "$value" "${ALLOWED_NAMES[@]}"; then
        return 0
    fi

    local hash
    hash=$(printf '%s' "$value" | git hash-object --stdin)
    contains "$hash" "${LEGACY_NAME_HASHES[@]}"
}

contains() {
    local needle="$1"
    shift
    local item
    for item in "$@"; do
        if [[ "$item" == "$needle" ]]; then
            return 0
        fi
    done
    return 1
}

check_configured_identity() {
    local repo="$1"
    local name email
    local failed=0

    name=$(git -C "$repo" config user.name || true)
    email=$(git -C "$repo" config user.email || true)

    if [[ -n "$email" ]] && ! contains "$email" "${ALLOWED_EMAILS[@]}"; then
        err "Configured commit email is not approved: $email"
        failed=1
    fi

    if [[ -n "$name" ]] && ! name_approved "$name"; then
        err "Configured commit name is not approved: $name"
        failed=1
    fi

    return "$failed"
}

scan() {
    local repo="$1"
    local violations=0
    local value
    local refs=()

    # Scan the durable refs only: main and every origin ref. A repo with no
    # main branch and no origin remote, for example the self-test fixture,
    # falls back to HEAD.
    mapfile -t refs < <(git -C "$repo" for-each-ref --format='%(refname)' refs/heads/main refs/remotes/origin)
    if [[ ${#refs[@]} -eq 0 ]]; then
        refs=("HEAD")
    fi

    while IFS= read -r value; do
        [[ -z "$value" ]] && continue
        if ! contains "$value" "${ALLOWED_EMAILS[@]}"; then
            err "Unapproved commit email: $value"
            violations=$((violations + 1))
        fi
    done < <(git -C "$repo" log "${refs[@]}" --format='%ae%n%ce' | sort -u)

    while IFS= read -r value; do
        [[ -z "$value" ]] && continue
        if ! name_approved "$value"; then
            err "Unapproved commit name: $value"
            violations=$((violations + 1))
        fi
    done < <(git -C "$repo" log "${refs[@]}" --format='%an%n%cn' | sort -u)

    [[ "$violations" -eq 0 ]]
}

self_test() {
    SELF_TEST_DIR="$(mktemp -d "${TMPDIR:-/tmp}/e128-identity.XXXXXX")"
    local dir="$SELF_TEST_DIR"

    git -C "$dir" init -q
    git -C "$dir" config user.name "E128 maintainers"
    git -C "$dir" config user.email "30500177+e128@users.noreply.github.com"
    git -C "$dir" commit -q --allow-empty -m init

    if ! check_configured_identity "$dir"; then
        err "self-test: an approved configured identity failed"
        return 1
    fi

    if ! scan "$dir"; then
        err "self-test: an approved identity failed"
        return 1
    fi

    git -C "$dir" -c user.name="E128 maintainers" \
        -c user.email="person@example.com" \
        commit -q --allow-empty -m bad-email

    if scan "$dir" 2> /dev/null; then
        err "self-test: an unapproved email passed"
        return 1
    fi

    git -C "$dir" -c user.name="Person" \
        -c user.email="30500177+e128@users.noreply.github.com" \
        commit -q --allow-empty -m bad-name

    if scan "$dir" 2> /dev/null; then
        err "self-test: an unapproved name passed"
        return 1
    fi

    git -C "$dir" config user.email "person@example.com"

    if check_configured_identity "$dir" 2> /dev/null; then
        err "self-test: an unapproved configured email passed"
        return 1
    fi

    ok "self-test: 5 cases passed"
}

if [[ "$SELF_TEST" == true ]]; then
    self_test
    exit $?
fi

if [[ -z "$REPO" ]]; then
    REPO="$(find_repo_root)"
fi

if ! git -C "$REPO" rev-parse --git-dir > /dev/null 2>&1; then
    err "Not a git repository: $REPO"
    exit 2
fi

if ! check_configured_identity "$REPO"; then
    err "Configured git identity is not approved. Set user.name and user.email for this repository."
    exit 1
fi

if ! scan "$REPO"; then
    err "Commit identity policy failed. Use 'E128 maintainers <30500177+e128@users.noreply.github.com>'."
    exit 1
fi

ok "Commit identities are approved"
