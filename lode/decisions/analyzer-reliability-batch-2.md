# Analyzer Reliability Decisions: 2026-12-06 Batch

*Updated: 2026-12-07T00:31:37Z*

## CommandActionDiscardsExitCodeAnalyzer
- Reads only an async lambda. A non-async lambda that returns Task of a result type binds the Task-of-int overload, so no result is discarded.
- Reports the discard, not the SetAction call. The fix returns the awaited value and declines a discard that is not the last statement.

## GuardPredicateReturnsTrueAnalyzer
- Reads the catch block's last statement only. A nested guard inside a conditional is out of scope.

## QuerySelectorAllMaterializationAnalyzer
- Reports only a live collection: document.All, GetElementsByTagName, and GetElementsByTagNameNS. QuerySelectorAll returns a static NodeList, so it stays silent.
- Keys the decision on the resolved method, because the return type does not separate the live and static forms.

## RedundantQuerySelectorAllMaterializationAnalyzer
- Reports a ToList directly in a foreach expression on a static QuerySelectorAll result. A ToList stored in a local is out of scope.

## TaskResultDiscardedByDelegateAnalyzer
- Exempts a lambda passed to Assert.ThrowsAsync, Assert.ThrowsAnyAsync, or Command.SetAction. Those APIs own the result or the exit code.

Related: [Decision Records](summary.md) explains how to use this page.
