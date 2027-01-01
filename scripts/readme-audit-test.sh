#!/usr/bin/env bash
# Behavior tests for readme-audit.sh --fix.
# Usage: readme-audit-test.sh [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    echo "Usage: readme-audit-test.sh"
    echo "  Run readme-audit.sh against a throwaway repository fixture."
    exit 0
fi

SCRIPTS_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SCRATCH="$SCRIPTS_DIR/../.opencode/tmp"
mkdir -p "$SCRATCH"
SANDBOX="$(mktemp -d "$SCRATCH/readme-audit-test.XXXXXX")"
trap 'rm -rf "${SANDBOX:?}"' EXIT
REPO="$SANDBOX/repo"
FAILURES=0
OUT=""

setup_fixture() {
    mkdir -p "$REPO/src/E128.Foo" "$REPO/scripts"
    git -C "$REPO" init -q
    git -C "$REPO" config user.name "Fixture User"
    git -C "$REPO" config user.email "fixture@example.com"
    printf '%s\n' '<Project><PropertyGroup><PackageId>E128.Foo</PackageId><Version>2.0.0</Version></PropertyGroup></Project>' > "$REPO/src/E128.Foo/E128.Foo.csproj"
    printf '%s\n' '<PackageReference Include="E128.Foo" Version="1.0.0" />' > "$REPO/src/E128.Foo/README.md"
    printf '%s\n' '{"sdk":{"version":"11.0.100"}}' > "$REPO/global.json"
    printf '%s\n' '| .NET SDK | 10.0+ |' '| **E128.Foo** | fixture project |' > "$REPO/README.md"
    printf '%s\n' '<Solution><Project Path="src/E128.Foo/E128.Foo.csproj" /></Solution>' > "$REPO/Fixture.slnx"
    cat > "$REPO/scripts/readme-table-diff.sh" <<'STUB'
#!/usr/bin/env bash
if [[ -f "$(dirname "$0")/../drift.flag" ]]; then
    printf '{"drift":true,"missing_from_readme":["E128999"],"extra_in_readme":[],"code_fix_mismatches":[]}\n'
else
    printf '{"drift":false,"missing_from_readme":[],"extra_in_readme":[],"code_fix_mismatches":[]}\n'
fi
STUB
    chmod +x "$REPO/scripts/readme-table-diff.sh"
}

run_audit() {
    OUT="$(cd "$REPO" && bash "$SCRIPTS_DIR/internal/readme-audit.sh" "$@" 2>&1)" || true
}

expect_json() {
    local desc=$1 expr=$2
    if ! printf '%s\n' "$OUT" | jq -e "$expr" > /dev/null 2>&1; then
        err "FAIL: $desc"
        printf '%s\n' "$OUT" | tail -10 >&2
        FAILURES=$((FAILURES + 1))
    fi
}

expect_file() {
    local desc=$1 file=$2 text=$3
    if ! grep -Fq "$text" "$REPO/$file"; then
        err "FAIL: $desc (missing '$text' in $file)"
        FAILURES=$((FAILURES + 1))
    fi
}

setup_fixture

run_audit --json
expect_json "initial audit finds two findings" '.status == "drift" and .count == 2 and (.applied | length) == 0'

run_audit --json --fix
expect_json "fix clears mechanical drift" '.status == "clean" and .count == 0 and (.applied | length) == 2'
expect_file "install version fixed" src/E128.Foo/README.md 'Version="2.0.0"'
expect_file "sdk band fixed" README.md '| .NET SDK | 11.0+ |'

run_audit --json --fix
expect_json "second fix is a no-op" '.status == "clean" and .count == 0 and (.applied | length) == 0'

touch "$REPO/drift.flag"
run_audit --json --fix
expect_json "structural drift remains reported" '.status == "drift" and .count == 2 and (.applied | length) == 0 and (.findings[0].check == "analyzer rule table")'

rm -f "$REPO/drift.flag"
printf '%s\n' '| .NET SDK | 10.0+ |' '| **E128.Foo** | fixture project |' > "$REPO/README.md"
run_audit --fix
if [[ "$OUT" != *"fixed README.md:"* || "$OUT" != *"README audit clean"* ]]; then
    err "FAIL: human fix output"
    printf '%s\n' "$OUT" | tail -10 >&2
    FAILURES=$((FAILURES + 1))
fi

if [[ "$FAILURES" -gt 0 ]]; then
    err "$FAILURES failure(s)"
    exit 1
fi
ok "readme-audit tests passed"
