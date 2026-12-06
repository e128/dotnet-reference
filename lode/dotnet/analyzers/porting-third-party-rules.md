# Porting Third-Party Rules
*Updated: 2026-12-06T16:41:48Z*

A port recreates a third-party analyzer rule as an E128 rule. The port uses the
published rule documentation as the specification. It does not copy source
code. The port gives the rule an E128 ID, tests, and a code fix when the
rewrite is mechanical.

## Decision Ladder

Use the first option that fits.

1. Adopt the package when it covers a broad family and the build cost is
   acceptable. See the
   [adoption decision](../../decisions/analyzer-package-adoption.md).
2. Port one rule when the package is too large, the license blocks adoption,
   or the rule fills a single gap.
3. Decline when an installed rule already owns the shape.

```mermaid
flowchart TD
    A[Third-party rule] --> B{Installed rule owns the shape?}
    B -->|Yes| C[Decline]
    B -->|No| D{Package adoption fits?}
    D -->|Yes| E[Adopt the package]
    D -->|No| F[Port the rule]
    F --> G[Write the source cases as tests]
    G --> H[Implement the E128 analyzer]
    H --> I[Run the parity check]
    I --> J[Record the owner and decision]
```

## Clean-Room Rule

- Read the rule documentation and the public tests. Do not read the source
  implementation before the tests are written.
- Write the E128 tests from the documented behavior.
- Record the source package, version, license, and URL.
- A copied implementation carries the source license. This repository prefers
  an independent implementation.
- Do not copy the source message text. Write the E128 message in the house
  voice.

## Owner Check

One owner per shape.

1. Search `src/E128.Analyzers` for the shape.
2. Search `.globalconfig` for the source rule.
3. If the source package stays installed, set the source rule to `none` with
   the E128 ID as the owner.
4. If the source package is not adopted, no `none` entry is needed.
5. Do not disable an E128 rule without approval.

## Tooling

| Tool | Purpose |
| ---- | ------- |
| `scripts/analyzer-package-inspect.sh <id>` | Downloads a package and lists its metadata, analyzer assets, and rule IDs. |
| `scripts/internal/rule-fixtures.sh --doc <url> --out <dir>` | Extracts C# code fences from a rule document into fixture files. |
| `scripts/internal/port-rule.sh ...` | Creates the analyzer, fixer, tests, port record, and release row.          |

The inspector prints the rule source. A `metadata` source comes from the package
README or release files. A `dll` source comes from analyzer DLL strings. DLL
strings can include referenced IDs, so pass `--prefix` to narrow the list.

```bash
scripts/analyzer-package-inspect.sh SecuritySharp.Analyzers --version 5.3.1 --prefix SES
scripts/internal/rule-fixtures.sh \
  --doc https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/SES1513.md \
  --out lode/tmp/ports/fixtures/SES1513
scripts/internal/port-rule.sh \
  --name DiscardedAuthorizationResult \
  --id E128275 \
  --category Security \
  --title 'Authorization result is discarded' \
  --message 'The authorization result is discarded. Check Succeeded before the protected operation.' \
  --source-package SecuritySharp.Analyzers \
  --source-version 5.3.1 \
  --source-rule SES1513 \
  --source-url https://github.com/glennawatson/RoslynCommonAnalyzers/blob/main/docs/rules/SES1513.md
```

The scaffold writes a no-op analyzer. Add `--fix` when the rewrite is
mechanical. The flag adds a no-op code fixer, a fixer test, and a `yes` in the
port record. The positive tests fail first. This is the normal Red phase.
Implement the detector and the fixer after the tests fail.

## Workflow

1. Run the inspector and confirm the rule ID and the source family.
2. Extract the source examples.
3. Scaffold the rule.
4. Replace the placeholder snippets with the source cases.
5. Implement the detector with the shared helpers.
6. Add a code fix only for a mechanical rewrite. Scaffold it with `--fix`.
7. Fill the parity matrix in the port record, then copy it into the rule-details page.
8. Set the source rule to `none` or drop the package.
9. Update release tracking, the README, the decision record, and this lode.
10. Run `scripts/test.sh <Name>AnalyzerTests` and `scripts/check.sh`.

## Parity Matrix

The working port record holds one row per source case. Copy the finished
matrix into the matching rule-details page.

| Source case | E128 test | Result |
| ----------- | --------- | ------ |
| A reported shape | `Reports_When...` | pass |
| A skipped shape | `Silent_When...` | pass |

A divergence is allowed when the E128 rule reports a narrower shape. Record the
reason and the evidence. The E128 rule must not report a wider shape.

## Invariants

- The E128 rule reports the same shape or a narrower one.
- The rule matches symbols, not names.
- The rule invents no policy value.
- The code fix returns a changed document or offers no action.
- The source package, version, license, and URL are recorded.
- The source rule has one owner.

## Ported

| Source rule | Package | Target | Status |
| ----------- | ------- | ------ | ------ |
| SES1513 | SecuritySharp.Analyzers | E128275 | Shipped in 3.14.0 |
| PSH1022 | PerformanceSharp.Analyzers | E128276 | Shipped in 3.14.0 |
| HCR087 | HttpClient.Resilience.Analyzers | E128277 | Shipped in 3.14.0 |
| DSA001 | DotnetSecurityAnalyzers | E128281 | In 3.16.0 |
| DSA003 | DotnetSecurityAnalyzers | E128282 | In 3.16.0 |
| DSA005 | DotnetSecurityAnalyzers | E128283 | In 3.16.0 |
| DSA006 | DotnetSecurityAnalyzers | E128284 | In 3.16.0 |
| DSA007 | DotnetSecurityAnalyzers | E128285 | In 3.16.0 |
| IDISP001 | IDisposableAnalyzers | E128286 | In 3.17.0 |
| IDISP004 | IDisposableAnalyzers | E128287 | In 3.17.0 |
| IDISP007 | IDisposableAnalyzers | E128288 | In 3.17.0 |
| IDISP011 | IDisposableAnalyzers | E128289 | In 3.17.0 |
| IDISP013 | IDisposableAnalyzers | E128290 | In 3.17.0 |
| IDISP023 | IDisposableAnalyzers | E128291 | In 3.17.0 |

The parity matrices and divergences live in
[Rule Details: Package Ports](rule-details-package-ports.md). The source
licenses live in [Analyzer Package Ports](../../decisions/analyzer-package-ports.md).

## Related

- [Authoring](authoring.md): registration, analysis API, and tests
- [New Analyzer Checklist](new-analyzer-checklist.md): pre-flight checks
- [Testing](testing.md): markup forms and the test harness
- [Code Fix Patterns](code-fix-patterns.md): fix structure
- [Analyzer Candidates](../analyzer-candidates/index.md): the open register
