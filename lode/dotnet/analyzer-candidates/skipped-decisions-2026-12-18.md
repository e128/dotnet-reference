# Analyzer Candidates: Skipped Decisions, 2026-12-18
*Updated: 2026-12-18T12:41:27Z*

Two open register rows declined on 2026-12-18. The earlier decisions live in
[skipped-decisions.md](skipped-decisions.md), and the open side lives in
[index.md](index.md).

## E128049: Verify the suppression justification claim

**Pattern**: a `#pragma warning disable E128049` justification that names
HttpClientFactory or JSON union reflection after the code drops that arm.

**Why skipped**: the compiler filters a pragma suppression after the analyzer
reports. An analyzer cannot flag a diagnostic with the same ID inside the
pragma span. The proposed check also reads `AddHttpClient<T>` calls and JSON
attributes in one compilation only. A registration in another assembly would
cause a false report. The rule stays a gate that requires a written
justification.

**Evidence**: four of five pugworks suppressions carry a stale reason. That is
a comment cleanup, not a rule defect.

**Source**: `client triage pugworks`, closed 2026-12-18.

## E128093: Walk caller chains to a synchronous-only contract

**Pattern**: an E128093 report inside a synchronous helper whose only caller
chain ends in a synchronous-only override or interface member.

**Why skipped**: an analyzer has no whole-program call graph. A syntax scan of
the current compilation misses external callers. It also gives no safe answer
when a helper has several callers, because one async-capable caller makes the
helper changeable. A documented caller-contract comment has the same pragma
limit as E128049. A justified `#pragma warning disable E128093` already covers
this case.

**Evidence**: five pugworks suppressions sit in synchronous helpers below a
synchronous-only contract member.

**Source**: `client triage pugworks`, closed 2026-12-18.
