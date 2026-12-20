#!/usr/bin/env bash
# Sync Claude Code agent definitions into the Codex custom agent mirror.
# Usage: codex-agents.sh [sync|check] [--json]
set -euo pipefail

REPO_ROOT="$(git rev-parse --show-toplevel)"
SRC_DIR="$REPO_ROOT/.claude/agents"
DST_DIR="$REPO_ROOT/.codex/agents"

MODE="check"
JSON=false

while [[ $# -gt 0 ]]; do
  case "$1" in
    sync) MODE="sync"; shift ;;
    check) MODE="check"; shift ;;
    --json|-j) JSON=true; shift ;;
    -*) echo "Unknown flag: $1" >&2; exit 1 ;;
    *) echo "Unexpected argument: $1" >&2; exit 1 ;;
  esac
done

[[ -d "$SRC_DIR" ]] || { echo "Source directory not found: $SRC_DIR" >&2; exit 1; }

# Escape a value for a TOML basic string.
escape_basic() {
  local value="$1"
  value="${value//\\/\\\\}"
  value="${value//\"/\\\"}"
  printf '%s' "$value"
}

# Rewrite one Claude Code agent file as a Codex custom agent TOML file.
# Keeps description and body verbatim. Drops Claude-only frontmatter fields.
transform_agent() {
  local src="$1" dst="$2"
  local name="" description="" description_mode=false
  local body="" line key rest
  local -a body_lines=()
  local in_fm=false done_fm=false
  local trimmed

  while IFS= read -r line || [[ -n "$line" ]]; do
    if [[ "$done_fm" == false ]]; then
      if [[ "$line" == "---" ]]; then
        if [[ "$in_fm" == true ]]; then
          done_fm=true
        else
          in_fm=true
        fi
        continue
      fi
      if [[ "$in_fm" != true ]]; then
        continue
      fi
      if [[ "$line" =~ ^([A-Za-z][A-Za-z0-9_-]*):(.*)$ ]]; then
        key="${BASH_REMATCH[1]}"
        rest="${BASH_REMATCH[2]}"
        description_mode=false
        case "$key" in
          name) name="${rest#"${rest%%[![:space:]]*}"}" ;;
          description)
            rest="${rest#"${rest%%[![:space:]]*}"}"
            if [[ "$rest" == ">" || "$rest" == "|" || -z "$rest" ]]; then
              description_mode=true
            else
              description="$rest"
            fi
            ;;
        esac
        continue
      fi
      if [[ "$description_mode" == true ]]; then
        trimmed="${line#"${line%%[![:space:]]*}"}"
        [[ -z "$trimmed" ]] && continue
        if [[ -z "$description" ]]; then
          description="$trimmed"
        else
          description+=" $trimmed"
        fi
      fi
      continue
    fi
    body_lines+=("$line")
  done < "$src"

  if [[ -z "$name" ]]; then
    name="$(basename "$src" .md)"
  fi

  body="$(printf '%s\n' "${body_lines[@]}")"

  local asset sed_args=()
  for asset in "${ASSET_NAMES[@]}"; do
    sed_args+=(-e "s|](${asset}/|](.claude/agents/${asset}/|g")
  done
  if [[ ${#sed_args[@]} -gt 0 ]]; then
    body="$(printf '%s\n' "$body" | sed "${sed_args[@]}")"
  fi

  local safe_name safe_description safe_body
  safe_name="$(escape_basic "$name")"
  safe_description="$(escape_basic "$description")"
  safe_body="$(escape_basic "$body")"

  mkdir -p "$(dirname "$dst")"
  {
    printf 'name = "%s"\n' "$safe_name"
    printf 'description = """\n%s\n"""\n' "$safe_description"
    printf 'developer_instructions = """\n%s\n"""\n' "$safe_body"
  } > "$dst"
}

emit_result() {
  local status="$1" generated="$2" differences="$3"
  if $JSON; then
    jq -nc \
      --arg status "$status" \
      --argjson generated "$generated" \
      --argjson differences "$differences" \
      '{status: $status, generated: $generated, differences: $differences}'
  else
    echo "$status: generated=$generated differences=$differences"
  fi
}

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

TMP_AGENTS="$TMP_DIR/agents"
mkdir -p "$TMP_AGENTS"

shopt -s nullglob
ASSET_NAMES=()
for asset_dir in "$SRC_DIR"/*/; do
  [[ -d "$asset_dir" ]] || continue
  ASSET_NAMES+=("$(basename "$asset_dir")")
done

GENERATED=0
for src in "$SRC_DIR"/*.md; do
  name="$(basename "$src" .md)"
  transform_agent "$src" "$TMP_AGENTS/$name.toml"
  GENERATED=$((GENERATED + 1))
done
[[ "$GENERATED" -gt 0 ]] || { echo "No agent files found in $SRC_DIR" >&2; exit 1; }

report_diff() {
  diff -rq "$DST_DIR" "$TMP_AGENTS" 2>/dev/null || true
}

DIFF_COUNT="$({ report_diff; } | wc -l | tr -d ' ')"

if [[ "$MODE" == "sync" ]]; then
  rm -rf "$DST_DIR"
  mkdir -p "$DST_DIR"
  cp -R "$TMP_AGENTS/." "$DST_DIR/"
  emit_result "ok" "$GENERATED" 0
else
  if [[ "$DIFF_COUNT" -eq 0 ]]; then
    emit_result "clean" 0 0
  else
    if $JSON; then
      emit_result "stale" 0 "$DIFF_COUNT"
    else
      echo "Codex agent mirror is stale ($DIFF_COUNT differences). Run: scripts/internal/codex-agents.sh sync" >&2
      report_diff
      exit 1
    fi
  fi
fi
