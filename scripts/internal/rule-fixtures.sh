#!/usr/bin/env bash
# Extract C# code fences from a rule document into fixture files.
# Usage: rule-fixtures.sh --doc <url|file> --out <dir> [--json]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
DOC=""
OUT=""
JSON=false

usage() {
    printf 'Usage: rule-fixtures.sh --doc <url|file> --out <dir> [--json]\n'
    printf '  Extract C# code fences from a rule document. Each block becomes a file\n'
    printf '  under <dir>, and manifest.md records the nearest heading.\n'
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --doc)
            DOC="${2:-}"
            [[ -n "$DOC" ]] || { err "--doc needs a value"; exit 1; }
            shift 2
            ;;
        --out)
            OUT="${2:-}"
            [[ -n "$OUT" ]] || { err "--out needs a value"; exit 1; }
            shift 2
            ;;
        --json) JSON=true; shift ;;
        --help|-h) usage; exit 0 ;;
        *)
            err "Unknown flag: $1"
            usage >&2
            exit 1
            ;;
    esac
done

[[ -n "$DOC" ]] || { err "--doc is required"; usage >&2; exit 1; }
[[ -n "$OUT" ]] || { err "--out is required"; usage >&2; exit 1; }

if [[ "$DOC" =~ ^https?:// ]]; then
    CACHE="$ROOT/.opencode/tmp/rule-docs"
    mkdir -p "$CACHE"
    if command -v shasum >/dev/null 2>&1; then
        HASH="$(printf '%s' "$DOC" | shasum -a 256 | cut -c1-16)"
    else
        HASH="$(printf '%s' "$DOC" | sha256sum | cut -c1-16)"
    fi
    FILE="$CACHE/$HASH.md"
    if [[ ! -f "$FILE" ]]; then
        info "Downloading $DOC"
        curl -fsSL "$DOC" -o "$FILE"
    fi
else
    FILE="$DOC"
fi

[[ -f "$FILE" ]] || { err "Document not found: $FILE"; exit 1; }

mkdir -p "$OUT"
MANIFEST="$OUT/manifest.md"

if [[ "$FILE" != "$OUT/source.md" ]]; then
    cp "$FILE" "$OUT/source.md"
fi

{
    printf '# Rule Fixtures\n\n'
    printf 'Source: %s\n\n' "$DOC"
    printf '| Block | Heading | File |\n'
    printf '| ----- | ------- | ---- |\n'
} > "$MANIFEST"

awk -v out="$OUT" -v manifest="$MANIFEST" '
    function flush() {
        if (in_block && (lang == "csharp" || lang == "cs" || lang == "c#")) {
            n++
            file = sprintf("%s/block-%02d.cs", out, n)
            printf "%s", block > file
            close(file)
            printf "| %d | %s | block-%02d.cs |\n", n, heading, n >> manifest
        }
        in_block = 0
        block = ""
        lang = ""
    }
    /^#+ / {
        if (!in_block) {
            heading = $0
            sub(/^#+[ \t]*/, "", heading)
        }
    }
    /^```/ {
        if (!in_block) {
            in_block = 1
            lang = $0
            sub(/^```[ \t]*/, "", lang)
            sub(/[ \t]+$/, "", lang)
            block = ""
            next
        }
        flush()
        next
    }
    in_block {
        block = block $0 "\n"
    }
    END {
        flush()
    }
' "$FILE"

COUNT="$(fd -e cs --max-depth 1 . "$OUT" | wc -l | tr -d ' ')"

if [[ "$JSON" == true ]]; then
    jq -n --arg doc "$DOC" --arg out "$OUT" --argjson blocks "$COUNT" \
        '{doc: $doc, out: $out, blocks: $blocks}'
else
    ok "$COUNT C# fixture block(s) written to $OUT"
    printf 'Manifest: %s\n' "$MANIFEST"
fi
