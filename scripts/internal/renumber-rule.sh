#!/usr/bin/env bash
# Renumber an unshipped rule ID across tracked files.
# Usage: renumber-rule.sh <old-id> <new-id> [--root <dir>] [--dry-run]
#
# Two branches can claim the same ID. Resolve the collision here instead of by
# hand, so the analyzer, the tests, the README rows, the release row, and a test
# file named after the rule all move together. The script refuses a shipped ID,
# an ID already in use, a malformed ID, and a no-op.
source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT=""
DRY_RUN=false
SELF_TEST=false
ARGS=()

while [[ $# -gt 0 ]]; do
    case "$1" in
        --root) ROOT="${2:-}"; [[ -n "$ROOT" ]] || { err "--root needs a value"; exit 1; }; shift 2 ;;
        --dry-run) DRY_RUN=true; shift ;;
        --self-test) SELF_TEST=true; shift ;;
        --help | -h)
            echo "Usage: renumber-rule.sh <old-id> <new-id> [--root <dir>] [--dry-run]"
            echo "  Rewrite an unshipped E128 rule ID in tracked files and rename a file that carries it."
            exit 0
            ;;
        -*) err "Unknown flag: $1"; exit 1 ;;
        *) ARGS+=("$1"); shift ;;
    esac
done

run_self_test() {
    local tmp rc=0
    tmp="$(mktemp -d)"
    mkdir -p "$tmp/src/E128.Analyzers"
    printf '%s\n' '## Shipped' > "$tmp/src/E128.Analyzers/AnalyzerReleases.Shipped.md"
    printf '%s\n' 'E128901' > "$tmp/src/E128.Analyzers/E128901Tests.cs"
    printf '%s\n' 'E128901' > "$tmp/README.md"
    git -C "$tmp" init -q
    git -C "$tmp" add -A
    git -C "$tmp" -c user.name=test -c user.email=test@example.com commit -qm init

    if bash "$0" E128901 E128902 --root "$tmp" > /dev/null 2>&1; then
        if [[ -f "$tmp/src/E128.Analyzers/E128902Tests.cs" ]] &&
            rg -q 'E128902' "$tmp/README.md" &&
            ! rg -q 'E128901' "$tmp/README.md"; then
            ok "self-test: a rule moves IDs and renames its file"
        else
            err "self-test: the rewrite was incomplete"
            rc=1
        fi
    else
        err "self-test: the renumber failed"
        rc=1
    fi

    if bash "$0" E128902 E128902 --root "$tmp" > /dev/null 2>&1; then
        err "self-test: a no-op passed"
        rc=1
    else
        ok "self-test: a no-op is refused"
    fi

    if bash "$0" E128903 E128904 --root "$tmp" > /dev/null 2>&1; then
        err "self-test: a malformed ID passed"
        rc=1
    else
        ok "self-test: a malformed ID is refused"
    fi

    printf '%s\n' 'E128902' > "$tmp/used.txt"
    git -C "$tmp" add used.txt
    git -C "$tmp" -c user.name=test -c user.email=test@example.com commit -qm used
    if bash "$0" E128905 E128902 --root "$tmp" > /dev/null 2>&1; then
        err "self-test: an ID in use passed"
        rc=1
    else
        ok "self-test: an ID in use is refused"
    fi

    printf '%s\n' 'E128906' >> "$tmp/src/E128.Analyzers/AnalyzerReleases.Shipped.md"
    git -C "$tmp" add -A
    git -C "$tmp" -c user.name=test -c user.email=test@example.com commit -qm shipped
    if bash "$0" E128906 E128907 --root "$tmp" > /dev/null 2>&1; then
        err "self-test: a shipped ID passed"
        rc=1
    else
        ok "self-test: a shipped ID is refused"
    fi

    rm -rf "$tmp"
    return "$rc"
}

if [[ "$SELF_TEST" == true ]]; then
    run_self_test
    exit $?
fi

[[ ${#ARGS[@]} -eq 2 ]] || { err "Expected <old-id> <new-id>"; exit 1; }
OLD="${ARGS[0]}"
NEW="${ARGS[1]}"
[[ -n "$ROOT" ]] || ROOT="$(find_repo_root)"
ROOT="$(cd "$ROOT" && pwd)"

ID_PATTERN='^E128[0-9]{3}$'
[[ "$OLD" =~ $ID_PATTERN ]] || { err "Old ID is not in the E128NNN form: $OLD"; exit 1; }
[[ "$NEW" =~ $ID_PATTERN ]] || { err "New ID is not in the E128NNN form: $NEW"; exit 1; }
[[ "$OLD" != "$NEW" ]] || { err "Old and new IDs are the same: $OLD"; exit 1; }

SHIPPED="$ROOT/src/E128.Analyzers/AnalyzerReleases.Shipped.md"
[[ -f "$SHIPPED" ]] || { err "Missing $SHIPPED. Refuse to renumber without the shipped record."; exit 1; }
if rg -q -F -- "$OLD" "$SHIPPED"; then
    err "$OLD is shipped and cannot be renumbered"
    exit 1
fi

if git -C "$ROOT" grep -q -F --untracked -- "$NEW"; then
    err "$NEW is already in use"
    exit 1
fi

# -z keeps a path with a newline or a non-ASCII character in one piece, and
# --untracked covers a rule that is written but not yet staged.
mapfile -d '' -t FILES < <(git -C "$ROOT" grep -z -l -I -F --untracked -- "$OLD" || true)
mapfile -d '' -t TRACKED < <(git -C "$ROOT" ls-files -z --cached --others --exclude-standard)
RENAME=()
for path in "${TRACKED[@]}"; do
    base="${path##*/}"
    case "$base" in
        *"$OLD"*) RENAME+=("$path") ;;
    esac
done

if [[ ${#FILES[@]} -eq 0 && ${#RENAME[@]} -eq 0 ]]; then
    err "$OLD does not appear in any tracked file"
    exit 1
fi

if [[ "$DRY_RUN" == true ]]; then
    printf 'Would rename %s to %s in %s file(s):\n' "$OLD" "$NEW" "${#FILES[@]}"
    printf '  %s\n' "${FILES[@]}"
    if [[ ${#RENAME[@]} -gt 0 ]]; then
        printf 'Would rename %s file(s):\n' "${#RENAME[@]}"
        printf '  %s\n' "${RENAME[@]}"
    fi
    exit 0
fi

for path in "${FILES[@]}"; do
    sd -F -- "$OLD" "$NEW" "$ROOT/$path"
done

for path in "${RENAME[@]}"; do
    directory="${path%/*}"
    [[ "$directory" == "$path" ]] && directory=""
    target_base="${path##*/}"
    target_base="${target_base//"$OLD"/"$NEW"}"
    if [[ -n "$directory" ]]; then
        target="$directory/$target_base"
    else
        target="$target_base"
    fi
    git -C "$ROOT" mv -- "$path" "$target"
done

printf 'Renumbered %s to %s in %s file(s). Run scripts/format.sh --changed and the build.\n' \
    "$OLD" "$NEW" "${#FILES[@]}"
