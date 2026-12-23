# Skipped Decisions 2026-12-23
*Updated: 2026-12-23T23:09:29Z*

The 2026-12-23 triage scored every capture in [capture-ledger.md](capture-ledger.md).
Promoted shapes moved to [index.md](index.md). The tables record the rest.

### Captures With an Installed Owner

| Shape | Owner |
|-------|-------|
| A path guard that flattens a multi-segment leaf with `Path.GetFileName` | E128222 and its fixer |
| A regex over untrusted input with unbounded backtracking | E128011, E128013, E128014, E128265, MA0009, MA0110 |
| A private helper declared with a concrete collection type | CA1859 |
| A repo-wide analyzer relaxation for one union declaration | The struct equality decision in [skipped-decisions.md](skipped-decisions.md) |
| Caching a degraded result and writing a shared cache file in place | E128422 and E128427 |

### Declined Capture-Ledger Shapes

| Shape | Reason |
|-------|--------|
| A symlinked occupant reads as absent in a link-aware guard | Library-specific helper contract. No static source shape |
| Probe or scratch class written into library code | Workflow rule. Not a code shape |
| Comment claims behavior that the body does not show | Documentation practice. No analyzer signal |
| Expected failure returned as a thrown exception | Architecture preference. Exceptions are a valid contract |
| Audit rules made redundant by a new runtime band | Maintenance workflow |
| E128287 fires on a library-owned process-global instance | The library owns the lifetime. A static rule cannot see the contract |
| S109 and S2339 leave a constant table unbuildable | Two third-party rules conflict. Resolve in consumer configuration |
| Style selector names a control type that was replaced | UI style selector. No Roslyn code shape |
| One resource cap shared across unrelated pipeline callers | Application design |
| Rerun every test class after a shared fixture shrinks | Test workflow |
| Per-channel color fuzz tolerance check | Domain algorithm detail |
| Unsupported markup tag leaks to plain output | Parser behavior specific to the domain |
| Inverting a nullable comparison guard | Current code is sound. Only a manual rewrite introduces the bug |
| Delete cache state keyed by content hash | Domain state design |
| Triage stream omits a local capture source | Domain design |
| Console logging provider missing from a CLI | Application policy. Many registration styles |
| Warning IDE diagnostic left at warning | Configuration workflow |
| Style option severity suffix hides a diagnostic row | Editorconfig semantics. A config check belongs in tooling |
| Plan fix pattern recorded outside the register | Workflow |
| One config option with two limits | Design principle |
| `Utf8JsonReader` property match ignores depth | Domain logic. The intended depth is not static |
| App-wide `DisableCsrfProtection` key for one endpoint | Config policy. The antiforgery rows in the open register own code shapes |
| `Dictionary<TKey, bool>` used only for membership | Score 2/5. Proving values carry no meaning needs local dataflow |
| Wrapper type missing from a `JsonSerializerContext` | IL2026 and IL3050 own AOT. Reflection fallback works otherwise |
