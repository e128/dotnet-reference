# IDisposableAnalyzers Port Plan

*Created: 2026-12-06T15:56:11Z*

Replace the `IDisposableAnalyzers` 4.0.8 package in pugworks with E128 rules.
Pugworks loads the package in production projects only. The repository pins the
same version and applies every rule at error.

## Decision

- Port six rules: IDISP001, IDISP004, IDISP007, IDISP011, IDISP013, IDISP023.
- Skip twenty rules: fourteen owned by E128, CA, or S rules, and six design or
  style heuristics.
- Use narrow, evidence-first shapes for the four ownership rules. Report an
  unambiguous leak. Exclude a disposable passed as an argument, a using-scoped
  value captured by a local function, and a field assigned from a parameter.

The skip list and the reasons live in
[idisp-port-context.md](idisp-port-context.md). The task order lives in
[idisp-port-tasks.md](idisp-port-tasks.md).

## Target IDs

| Source | Target | Working title |
| ------ | ------ | ------------- |
| IDISP001 | E128286 | Created disposable is never disposed |
| IDISP004 | E128287 | Created disposable is discarded |
| IDISP007 | E128288 | Injected disposable is disposed |
| IDISP011 | E128289 | Disposed instance is returned |
| IDISP013 | E128290 | Task is returned from a using scope |
| IDISP023 | E128291 | Reference type used in finalizer context |

## Phases

1. Record the inventory, the skip decision, and the narrow shapes.
2. Port IDISP013 and IDISP023. Both are local syntax checks with no ownership
   model. Use them to settle the analyzer-test and fixer conventions.
3. Port IDISP011 and IDISP007. Both need a local disposal check and a symbol
   check on the returned value or the disposed receiver.
4. Port IDISP001 and IDISP004. Both need a local creation check and the
   ownership-transfer exclusions.
5. Run the parity probes against pugworks. Record every remaining suppression
   and its reason.
6. Release E128.Analyzers 3.17.0. Remove the package from pugworks, remap the
   suppressions, and run the pugworks gate.

## Success Criteria

- `scripts/check.sh` passes in this repository.
- Each ported rule has a parity row and a documented divergence.
- Every pugworks suppression either maps to a ported E128 rule or disappears
  with the skipped rule. IDISP001, 004, 007, and 011 map to E128286 to E128289.
  IDISP005, 014, 016, and 017 disappear with the package, because E128162 and
  E128004 own two of the shapes and the other two are design or style rules.
- Pugworks builds green with no `IDisposableAnalyzers` reference.
- All 28 IDISP suppressions clear. One new E128288 suppression names the view
  model's transient `IFileWatcher` as owned by the view model.

## Risks

- The ownership rules are interprocedural in the source package. A local E128
  rule reports a narrower shape. The plan accepts that divergence.
- IDISP004 still reports a process-global factory result such as
  `Terminal.Initialize()`. The site keeps a suppression with the E128 owner.
- The E128 package ships no build props. Any rule that needs an additional file
  must document the consumer setup. None of the six ported rules needs one.
