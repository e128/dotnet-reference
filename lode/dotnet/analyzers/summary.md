# Analyzers Summary
*Updated: 2026-12-30T17:11:07Z*

`src/E128.Analyzers` holds every E128 Roslyn rule. `src/E128.Analyzers.CodeFixers`
holds the fix providers. The analyzer assembly targets `netstandard2.0` and
holds no Workspaces reference. Rules use semantic checks when the subject
requires symbols. A rule with a code fix reports only the shapes that its fix
can repair.

The 26 threading ports are E128299 to E128307 and E128309 to E128325.
E128308 stays unused. The source package stays installed, because the E128
rules are narrower. See
[rule-details-threading-ports.md](rule-details-threading-ports.md).

E128326 reads `Directory.Packages.props` as an additional file and aligns a
train package to the highest pin of its major line and `Condition` chain. See
[rule-details-package-alignment.md](rule-details-package-alignment.md).

## Reading Order

| Question                                         | File                                              |
| ------------------------------------------------ | ------------------------------------------------- |
| How do I add a rule?                             | [authoring.md](authoring.md)                      |
| How do I port a third-party rule?                | [porting-third-party-rules.md](porting-third-party-rules.md) |
| What does each threading port omit?              | [rule-details-threading-ports.md](rule-details-threading-ports.md) |
| Which pitfalls apply before I write a rule?      | [new-analyzer-checklist.md](new-analyzer-checklist.md) |
| How does the rule read a user option?            | [configuration.md](configuration.md)              |
| Which Roslyn API answers this question?          | [symbol-lookups.md](symbol-lookups.md)            |
| How do I test the rule?                          | [testing.md](testing.md)                          |
| How do I keep a rule fast?                       | [performance.md](performance.md)                  |
| How do I write the fix?                          | [code-fix-patterns.md](code-fix-patterns.md)      |
| What text may the fix write?                     | [code-fix-output.md](code-fix-output.md)          |
| Which edit API do I use?                         | [code-fix-techniques.md](code-fix-techniques.md)  |
| How is the package built and packed?             | [package-layout.md](package-layout.md)            |
| Which buffer rules exist?                        | [pooled-buffer-rules.md](pooled-buffer-rules.md)  |
| Which shared helper answers this?                | [shared-helpers.md](shared-helpers.md)            |
| Which E128 rules overlap a third-party rule?    | [redundant-rules.md](redundant-rules.md)          |
| What is the FIPS policy set?                     | [fips-rules.md](fips-rules.md)                    |
| How does the package pin rule work?              | [rule-details-package-alignment.md](rule-details-package-alignment.md) |
| Which shapes came from the 2026-12-15 harvest?   | [rule-details-harvest-2026-12-15.md](rule-details-harvest-2026-12-15.md) |
| Which shapes came from the 2026-12-16 harvest?   | [rule-details-harvest-2026-12-16.md](rule-details-harvest-2026-12-16.md) |

## Shared Invariants

- A rule reports a construct only after the semantic model confirms the symbol.
- A rule defaults to error severity only where policy demands a hard gate. The
  FIPS set and nine shipped exceptions default to Error.
  `AnalyzerStructureTests.ErrorSeverityIsAllowlisted` freezes the list, and
  [Analyzer Error Severity](../../decisions/analyzer-severity.md) records each
  reason.
- A code fix returns a changed document or offers no action. An offered fix
  never leaves the document unchanged.
- The fix and the analyzer read one table. The table is `internal static
  readonly` on the analyzer.
- To skip nested lambda and local function bodies, call
  `SyntaxBoundary.IsInsideNestedFunction`. The walk stops before the supplied
  boundary. The block order does not give the time that a nested body runs.
- The `ToCharArray` analyzer and code fix share
  `ToCharArrayCopyAnalyzer.IsIndexedOrIterated`. The predicate skips parentheses
  and accepts only the indexed or iterated expression.

## Related

- [../analyzers.md](../analyzers.md): analyzer strategy and the category map
- [../analyzer-candidates/catalog.md](../analyzer-candidates/catalog.md): the ID map and free IDs
- [../release-tracking.md](../release-tracking.md): Shipped and Unshipped files
