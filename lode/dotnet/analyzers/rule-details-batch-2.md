# Rule Details: 2026-12-06 Batch

*Updated: 2026-12-07T00:27:25Z*

The 2026-12-06 batch ships E128292 to E128298. This page records the detection
shape and the limits for the three rules outside the security page.

## E128292: Guard Predicate Returns True From Catch

Reports a `bool` method, local function, or property whose name starts with a
guard prefix and whose `catch` block ends with `return true;`. The caller reads
`true` as a pass, so an exception in the check grants access. A `return false`,
a rethrow, and a non-guard name stay silent. No code fix applies.

## E128297: Command Action Discards the Exit Code

Reports an async `System.CommandLine` `Command.SetAction` lambda bound to the
`Func<..., Task>` overload that discards a `Task<int>` result, such as
`_ = await HandleAsync(...)` or a bare `await`. The process exit code stays 0.
A lambda bound to the `Task<int>` overload stays silent. The fix changes the
discard to `return await ...` and declines a discard that is not the last
statement.

## E128298: Redundant QuerySelectorAll Materialization

Reports `.ToList()` in a `foreach` expression over a static `QuerySelectorAll`
result when the loop body mutates the DOM. `QuerySelectorAll` already returns a
static `NodeList`, so the snapshot allocates for no benefit. A loop that only
reads, a live collection, and a list stored in a local stay silent. No code fix
applies.

## Related

- [rule-details-reliability.md](rule-details-reliability.md): the reliability rules
- [rule-details-performance.md](rule-details-performance.md): the performance rules
- [rule-details-security.md](rule-details-security.md): the security rules
- [shared-helpers.md](shared-helpers.md): the helpers these rules reuse
