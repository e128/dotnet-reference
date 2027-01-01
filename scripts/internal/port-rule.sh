#!/usr/bin/env bash
# Scaffold an E128 analyzer, optional code fixer, tests, and port record from a third-party rule.
# Usage: port-rule.sh --name <Name> --id <E128NNN> --category <Category> --title <text> --message <text> --source-package <id> --source-version <ver> --source-rule <ID> --source-url <url> [--description <text>] [--severity Warning] [--fix] [--dry-run]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/../lib.sh"

ROOT="$(find_repo_root)"
NAME=""
ID=""
CATEGORY=""
TITLE=""
MESSAGE=""
DESCRIPTION=""
SOURCE_PACKAGE=""
SOURCE_VERSION=""
SOURCE_RULE=""
SOURCE_URL=""
SEVERITY="Warning"
DRY_RUN=false
CODE_FIX=false

usage() {
    printf 'Usage: port-rule.sh --name <Name> --id <E128NNN> --category <Category> \\\n'
    printf '  --title <text> --message <text> --source-package <id> --source-version <ver> \\\n'
    printf '  --source-rule <ID> --source-url <url> [--description <text>] \\\n'
    printf '  [--severity Warning|Error|Info] [--fix] [--dry-run]\n'
    printf '  Create an analyzer, a code fixer, tests, a port record, and a release-tracking row.\n'
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --name) NAME="${2:-}"; shift 2 ;;
        --id) ID="${2:-}"; shift 2 ;;
        --category) CATEGORY="${2:-}"; shift 2 ;;
        --title) TITLE="${2:-}"; shift 2 ;;
        --message) MESSAGE="${2:-}"; shift 2 ;;
        --description) DESCRIPTION="${2:-}"; shift 2 ;;
        --source-package) SOURCE_PACKAGE="${2:-}"; shift 2 ;;
        --source-version) SOURCE_VERSION="${2:-}"; shift 2 ;;
        --source-rule) SOURCE_RULE="${2:-}"; shift 2 ;;
        --source-url) SOURCE_URL="${2:-}"; shift 2 ;;
        --severity) SEVERITY="${2:-}"; shift 2 ;;
        --fix) CODE_FIX=true; shift ;;
        --dry-run) DRY_RUN=true; shift ;;
        --help|-h) usage; exit 0 ;;
        *)
            err "Unknown flag: $1"
            usage >&2
            exit 1
            ;;
    esac
done

[[ -n "$NAME" ]] || { err "--name is required"; exit 1; }
[[ -n "$ID" ]] || { err "--id is required"; exit 1; }
[[ -n "$CATEGORY" ]] || { err "--category is required"; exit 1; }
[[ -n "$TITLE" ]] || { err "--title is required"; exit 1; }
[[ -n "$MESSAGE" ]] || { err "--message is required"; exit 1; }
[[ -n "$SOURCE_PACKAGE" ]] || { err "--source-package is required"; exit 1; }
[[ -n "$SOURCE_VERSION" ]] || { err "--source-version is required"; exit 1; }
[[ -n "$SOURCE_RULE" ]] || { err "--source-rule is required"; exit 1; }
[[ -n "$SOURCE_URL" ]] || { err "--source-url is required"; exit 1; }

[[ "$NAME" =~ ^[A-Z][A-Za-z0-9]*$ ]] || { err "--name must be PascalCase"; exit 1; }
[[ "$ID" =~ ^E128[0-9]{3}$ ]] || { err "--id must match E128NNN"; exit 1; }
[[ "$SOURCE_URL" =~ ^https:// ]] || { err "--source-url must start with https://"; exit 1; }

# The analyzer directories are the category list, so a new folder needs no edit here.
[[ "$CATEGORY" =~ ^[A-Z][A-Za-z]*$ ]] \
    || { err "--category must be an analyzer directory name, for example Reliability"; exit 1; }
compgen -G "$ROOT/src/E128.Analyzers/$CATEGORY/*Analyzer.cs" > /dev/null \
    || { err "--category has no analyzer directory under src/E128.Analyzers: $CATEGORY"; exit 1; }

case "$SEVERITY" in
    Warning|Error|Info) ;;
    *) err "--severity must be Warning, Error, or Info"; exit 1 ;;
esac

for value in "$TITLE" "$MESSAGE" "$DESCRIPTION"; do
    [[ -z "$value" ]] && continue
    [[ "$value" != *'"'* && "$value" != *'\'* && "$value" != *'<'* && "$value" != *'>'* && "$value" != *'&'* ]] \
        || { err "Title, message, and description must not contain double quotes, backslashes, angle brackets, or ampersands"; exit 1; }
done
[[ "$TITLE" != *'|'* ]] || { err "--title must not contain a pipe"; exit 1; }

# RS1032: a single-sentence diagnostic message must not end with a period.
if [[ "$MESSAGE" =~ ^[^.!?]+\.$ ]]; then
    MESSAGE="${MESSAGE%.}"
fi

CATEGORY_LOWER="$(printf '%s' "$CATEGORY" | tr '[:upper:]' '[:lower:]')"
CATEGORY_STRING="E128-$CATEGORY"
TIMESTAMP="$(iso_timestamp)"
DESCRIPTION="${DESCRIPTION:-Ported from $SOURCE_PACKAGE $SOURCE_RULE.}"

ANALYZER_FILE="$ROOT/src/E128.Analyzers/$CATEGORY/${NAME}Analyzer.cs"
TEST_FILE="$ROOT/tests/E128.Analyzers.Tests/${NAME}AnalyzerTests.cs"
FIXER_FILE="$ROOT/src/E128.Analyzers.CodeFixers/$CATEGORY/${NAME}CodeFixProvider.cs"
FIX_TEST_FILE="$ROOT/tests/E128.Analyzers.Tests/${NAME}CodeFixTests.cs"
MANIFEST_FILE="$ROOT/lode/tmp/ports/${NAME}.md"
RELEASE_FILE="$ROOT/src/E128.Analyzers/AnalyzerReleases.Unshipped.md"

if rg -q --fixed-strings "$ID" "$ROOT/src/E128.Analyzers/AnalyzerReleases.Shipped.md" \
        "$ROOT/src/E128.Analyzers/AnalyzerReleases.Unshipped.md" 2>/dev/null; then
    err "$ID is already in the release tracking files"
    exit 1
fi

if rg -q --fixed-strings "$ID" "$ROOT/src/E128.Analyzers" "$ROOT/src/E128.Analyzers.Union" --glob '*.cs' 2>/dev/null; then
    err "$ID is already used in analyzer source"
    exit 1
fi

[[ ! -e "$ANALYZER_FILE" ]] || { err "Analyzer already exists: $ANALYZER_FILE"; exit 1; }
[[ ! -e "$TEST_FILE" ]] || { err "Test already exists: $TEST_FILE"; exit 1; }
[[ ! -e "$MANIFEST_FILE" ]] || { err "Port record already exists: $MANIFEST_FILE"; exit 1; }

if [[ "$CODE_FIX" == true ]]; then
    [[ ! -e "$FIXER_FILE" ]] || { err "Code fixer already exists: $FIXER_FILE"; exit 1; }
    [[ ! -e "$FIX_TEST_FILE" ]] || { err "Code fix test already exists: $FIX_TEST_FILE"; exit 1; }
fi

ANALYZER_CONTENT="$(cat <<EOF
using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.$CATEGORY;

/// <summary>
///     $ID: $TITLE. Ported from $SOURCE_PACKAGE $SOURCE_RULE.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ${NAME}Analyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "$ID";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "$TITLE",
        "$MESSAGE",
        "$CATEGORY_STRING",
        DiagnosticSeverity.$SEVERITY,
        true,
        "$DESCRIPTION");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
    }
}
EOF
)"

TEST_CONTENT="$(cat <<EOF
using System.Threading.Tasks;
using E128.Analyzers.$CATEGORY;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ${NAME}AnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSourceShapeAppears()
    {
        return AnalyzerTestRunner.VerifyAsync<${NAME}Analyzer>("""
                           class C
                           {
                               void M()
                               {
                                   {|$ID:System.Console.WriteLine();|}
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheShapeIsAbsent()
    {
        return AnalyzerTestRunner.VerifyAsync<${NAME}Analyzer>("""
                           class C
                           {
                               void M()
                               {
                               }
                           }
                           """);
    }
}
EOF
)"

FIXER_CONTENT="$(cat <<EOF
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.$CATEGORY;

/// <summary>
///     Code fix for $ID: $TITLE.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(${NAME}CodeFixProvider))]
[Shared]
public sealed class ${NAME}CodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [${NAME}Analyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<InvocationExpressionSyntax>(
            context,
            root,
            "$TITLE",
            nameof(${NAME}CodeFixProvider),
            (node, cancellationToken) => ApplyFixAsync(context.Document, node, cancellationToken),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        InvocationExpressionSyntax node,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = node.WithoutTrivia().WithTriviaFrom(node);
        return document.WithSyntaxRoot(root.ReplaceNode(node, replacement));
    }
}
EOF
)"

FIX_TEST_CONTENT="$(cat <<EOF
using System.Threading.Tasks;
using E128.Analyzers.$CATEGORY;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ${NAME}CodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<${NAME}Analyzer, ${NAME}CodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheSourceShape()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M()
                {
                    {|$ID:System.Console.WriteLine();|}
                }
            }
            """,
            """
            class C
            {
                void M()
                {
                    System.Console.WriteLine();
                }
            }
            """);
    }
}
EOF
)"

MANIFEST_CONTENT="$(cat <<'EOF'
# __NAME__ Port Record
*Updated: __TIMESTAMP__*

## Source

- Package: __SOURCE_PACKAGE__ __SOURCE_VERSION__
- Rule: __SOURCE_RULE__
- Docs: __SOURCE_URL__
- License: record from `scripts/analyzer-package-inspect.sh`
- Original severity: record from the source rule doc

## Target

- Rule ID: __ID__
- Category: __CATEGORY_STRING__
- Severity: __SEVERITY__
- Code fix: __CODE_FIX__

## Clean-Room Checklist

- [ ] Read the source rule docs and tests, not the source implementation.
- [ ] Replace the placeholder test snippets with the documented cases.
- [ ] Implement the detector with the E128 helpers and symbol checks.
- [ ] Compare the report span with the source rule.
- [ ] Record every intentional divergence.
__FIX_CHECKLIST__- [ ] Set the source rule to `none` in `.globalconfig` with __ID__ as the owner, or drop the source package.
- [ ] Add the README rule row and section.
- [ ] Record the source package, version, license, and URL in `lode/decisions/analyzer-__CATEGORY_LOWER__.md`.

## Source Examples

Run `scripts/internal/rule-fixtures.sh --doc __SOURCE_URL__ --out lode/tmp/ports/fixtures/__SOURCE_RULE__` and link the fixture directory here.

## Parity Matrix

| Source case | E128 test | Result |
| ----------- | --------- | ------ |
| Pending | Pending | Pending |

## Divergences

- None yet.
EOF
)"

if [[ "$CODE_FIX" == true ]]; then
    CODE_FIX_LABEL="yes"
    FIX_CHECKLIST_LINE="- [ ] Implement the code fix. Test each accept and decline branch."$'\n'
else
    CODE_FIX_LABEL="no"
    FIX_CHECKLIST_LINE="- [ ] No code fix: record why the rewrite needs a human decision."$'\n'
fi

MANIFEST_CONTENT="${MANIFEST_CONTENT//__NAME__/$NAME}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__TIMESTAMP__/$TIMESTAMP}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__SOURCE_PACKAGE__/$SOURCE_PACKAGE}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__SOURCE_VERSION__/$SOURCE_VERSION}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__SOURCE_RULE__/$SOURCE_RULE}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__SOURCE_URL__/$SOURCE_URL}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__ID__/$ID}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__CATEGORY_STRING__/$CATEGORY_STRING}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__CATEGORY_LOWER__/$CATEGORY_LOWER}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__SEVERITY__/$SEVERITY}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__CODE_FIX__/$CODE_FIX_LABEL}"
MANIFEST_CONTENT="${MANIFEST_CONTENT//__FIX_CHECKLIST__/$FIX_CHECKLIST_LINE}"

RELEASE_ROW="$ID | $CATEGORY_STRING | $SEVERITY | Ported from $SOURCE_PACKAGE $SOURCE_RULE."

emit() {
    local path="$1"
    local content="$2"
    if [[ "$DRY_RUN" == true ]]; then
        printf '\n===== %s =====\n%s\n' "$path" "$content"
    else
        mkdir -p "$(dirname "$path")"
        printf '%s\n' "$content" > "$path"
        ok "Wrote $path"
    fi
}

emit "$ANALYZER_FILE" "$ANALYZER_CONTENT"
emit "$TEST_FILE" "$TEST_CONTENT"
emit "$MANIFEST_FILE" "$MANIFEST_CONTENT"

if [[ "$CODE_FIX" == true ]]; then
    emit "$FIXER_FILE" "$FIXER_CONTENT"
    emit "$FIX_TEST_FILE" "$FIX_TEST_CONTENT"
fi

if [[ "$DRY_RUN" == true ]]; then
    printf '\nRelease row: %s\n' "$RELEASE_ROW"
else
    mkdir -p "$ROOT/.opencode/tmp"
    TMP="$(mktemp "$ROOT/.opencode/tmp/port-rule.XXXXXX")"
    awk -v row="$RELEASE_ROW" '
        /^### New Rules$/ { in_new = 1 }
        /^### / && !/^### New Rules$/ { in_new = 0 }
        { print }
        in_new && /^Rule ID \| Category \| Severity \| Notes$/ {
            if ((getline nextline) > 0) {
                print nextline
                print row
                in_new = 0
            }
        }
    ' "$RELEASE_FILE" > "$TMP"
    mv "$TMP" "$RELEASE_FILE"
    ok "Added $ID to $RELEASE_FILE"
fi

printf '\n%s\n' "${BOLD}Next steps${RESET}"
printf '  1. Replace the placeholder snippets in %s with the source cases.\n' "$TEST_FILE"
printf '  2. Implement %s.\n' "$ANALYZER_FILE"
if [[ "$CODE_FIX" == true ]]; then
    printf '  3. Implement %s and its accept and decline branches.\n' "$FIXER_FILE"
    printf '  4. Replace the placeholder source cases in %s.\n' "$FIX_TEST_FILE"
    printf '  5. Add the README row: | %s | %s | Yes |\n' "$ID" "$TITLE"
    printf '  6. Run scripts/test.sh %sAnalyzerTests and scripts/test.sh %sCodeFixTests.\n' "$NAME" "$NAME"
    printf '  7. Run scripts/check.sh.\n'
    printf '  8. Set %s to none in .globalconfig with %s as the owner.\n' "$SOURCE_RULE" "$ID"
else
    printf '  3. Add the README row: | %s | %s | No |\n' "$ID" "$TITLE"
    printf '  4. Run scripts/test.sh %sAnalyzerTests.\n' "$NAME"
    printf '  5. Run scripts/check.sh.\n'
    printf '  6. Set %s to none in .globalconfig with %s as the owner.\n' "$SOURCE_RULE" "$ID"
fi
