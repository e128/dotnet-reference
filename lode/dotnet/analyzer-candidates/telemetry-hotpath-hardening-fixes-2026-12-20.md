# Telemetry Hotpath Hardening Fix Candidates
*Updated: 2026-12-21T13:08:15Z*

This read captures the code fix patterns from the Hardening phases of the
`telemetry-hotpath-perf` plan on 2026-12-20. Perf candidates live in
[telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md). Friction candidate 11 lives in
[telemetry-hotpath-friction-fixes-2026-12-20.md](telemetry-hotpath-friction-fixes-2026-12-20.md).

## Verdict

| # | Shape | Score | Disposition |
| - | ----- | ----- | ----------- |
| 7 | Async fast path ignores a canceled token | 3/5 | implemented as E128426 |
| 8 | Shared cache file written in place instead of temp and atomic commit | 4/5 | implemented as E128422 |
| 9 | Faulted single-flight entry stays in the map | 3/5 | implemented as E128427 |
| 10 | Linear `LinkedList<T>.Remove(value)` on an unbounded waiter list | 3/5 | new |
| 12 | Cache decorator persists a fallback verdict after a judge failure | 2/5 | new, cataloged |
| 13 | Shared resilience rejection charged to per-host failure state | 2/5 | new, cataloged |
| 14 | Custom async gate accepts a non-positive capacity or threshold | 2/5 | new, cataloged |

Each score is frequency (0-2), coverage gap (0-1), expressibility (0-1), and value (0-1).

## Candidate 7: Async Fast Path Ignores A Canceled Token

**Score**: 3/5. Frequency 0, coverage gap 1, expressibility 1, value 1.

`HostDownloadGate.HostState.AcquireAsync` observes the caller token on the queued path,
but the free-slot path returned a lease without checking an already-canceled token. The
Hardening review found the hole as CR-07. A parallel localization fan-out could still
start downloads while slots were free after the operator canceled the run.

**Before**:
```csharp
public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
{
    HostWaiter waiter;
    lock (_lock)
    {
        if (_active < capacity)
        {
            _active++;
            return new Lease(this);
        }
```

**After**:
```csharp
public async Task<Lease> AcquireAsync(CancellationToken cancellationToken)
{
    cancellationToken.ThrowIfCancellationRequested();
    HostWaiter waiter;
    lock (_lock)
    {
```

**Why not covered**: E128330 owns cancellation swallowed by a broad catch, E128368 owns
an unfiltered loop exit, and E128040 owns framework concurrency limits. None checks
whether an uncontended fast path observes a canceled token.

**Implementation sketch**: For a method with a `CancellationToken` parameter, find a
synchronous fast path that returns a resource or enters a lock before any call that takes
the token. Report when no `ThrowIfCancellationRequested` or token-taking call precedes the
first return. Restrict the rule to methods that return a lease, wait handle, or acquired
resource so ordinary early returns stay silent.

**Code fixer**: Insert `cancellationToken.ThrowIfCancellationRequested();` as the first
statement. Register the fix only when every success return acquires a resource or waits,
because inserting the check into a method that returns a cached result changes its
contract.

**Evidence**: `src/Harvest/Extraction/Cleaning/HostDownloadGate.cs` `HostState.AcquireAsync`
in the Hardening commit (CR-07).

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Hardening).

## Candidate 8: Shared Cache File Written In Place

**Score**: 4/5. Frequency 1, coverage gap 1, expressibility 1, value 1.

`ClashVerdictCache.SaveAsync` opened its storage path with `File.Create` and serialized
the map directly. A canceled write or a second process truncated the shared file, and two
cache instances clobbered each other's entries. The Hardening fix writes a random temp
file, merges entries already on disk, commits through `AtomicFile.Commit`, and rethrows
cancellation. Directory creation moved inside the write catch so an unwritable path logs
and leaves the scan running (FR-01). Two more direct persistence writers remain in the
repository: `FileTranscriptCache.WriteAsync` and `WeaveSidecarStore.SaveSidecarAsync`.

**Before**:
```csharp
await using var stream = File.Create(_storagePath);
await JsonSerializer.SerializeAsync(stream, _entries, SerializerOptions, ct);
```

**After**:
```csharp
var temp = new FileInfo($"{_storagePath}.{Path.GetRandomFileName()}.tmp");
await using (var stream = File.Create(temp.FullName))
{
    await JsonSerializer.SerializeAsync(stream, snapshot, SerializerOptions, ct);
}

AtomicFile.Commit(temp, new FileInfo(_storagePath));
```

**Why not covered**: E128092 owns sync file IO, E128056 owns the exists-check race, and
E128227 owns unbounded HTTP body reads. No installed rule checks whether a persistent
shared file is written through a temp file and atomic commit.

**Implementation sketch**: Report `File.Create(path)` or a `File.WriteAll*` call that
writes a non-temp path in a method that serializes state. Exclude paths derived from
`Path.GetTempPath()`, strings with a random file name, and methods whose type never reads
the path back. Add a severity note for a path under `LocalApplicationData`.

**Code fixer**: Rewrite the direct create and serialize pair into a random temp file under
the same directory, then `AtomicFile.Commit(temp, target)` and delete the temp in a
`finally` block. Offer no fix when the method merges existing entries, handles
cancellation specially, or writes a path that is not local to the method.

**Evidence**: `src/LodeAudit.Core/Judging/ClashVerdictCache.cs` `SaveAsync` in the
Hardening commit (F-12, F-13, CR-09), `src/Harvest/YouTube/FileTranscriptCache.cs`
`WriteAsync`, and `src/Harvest/Weave/WeaveSidecarStore.cs` `SaveSidecarAsync`.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Hardening).

## Candidate 9: Faulted Single-Flight Entry Stays In The Map

**Score**: 3/5. Frequency 0, coverage gap 1, expressibility 1, value 1.

`UrlDownloadCache.MaterializeAsync` stores one `TaskCompletionSource` per target path so
concurrent files share a copy. When the copy threw, the catch completed the entry with the
exception and left the entry in the map (SS-01). Every later caller for that target then
observed the same fault with no retry. Concurrent copies to one target also raced on
`File.Create` before that per-target single-flight entry existed (CR-04). The fix removes
the faulted entry and writes through a temp file and atomic commit.

**Before**:
```csharp
catch (Exception ex)
{
    _ = candidate.Completion.TrySetException(ex);
    throw;
}
```

**After**:
```csharp
catch (Exception ex)
{
    _ = candidate.Completion.TrySetException(ex);
    _ = _materializations.TryRemove(target.FullName, out _);
    throw;
}
```

**Why not covered**: E128408 covers an argument captured by a `GetOrAdd` factory.
VSTHRD011 covers `Lazy<Task>`. No rule checks whether a single-flight map entry is
removed when its task faults.

**Implementation sketch**: Find a `ConcurrentDictionary<TKey, TValue>` whose value holds a
`Task`, `TaskCompletionSource`, or wrapper type. When a catch block in the same type
completes that entry with an exception and rethrows, report unless the catch calls
`TryRemove` or assigns a replacement entry. Skip types whose catch comments or method names
declare failure memoization.

**Code fixer**: Insert `_ = map.TryRemove(key, out _);` before `TrySetException`. Register
the fix only when the dictionary field, the key expression, and the catch block are all in
scope in one method. Leave a fault-memoizing cache to review.

**Evidence**: `src/Harvest/Extraction/Cleaning/UrlDownloadCache.cs` `MaterializeAsync` in
the Hardening commit (SS-01 and CR-04).

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Hardening).

## Candidate 10: Linear LinkedList Remove On An Unbounded Waiter List

**Score**: 3/5. Frequency 0, coverage gap 1, expressibility 1, value 1.

`HostDownloadGate.HostState` queued waiters in a `LinkedList<HostWaiter>` and called
`_waiters.Remove(waiter)` on cancellation, which scans the queue in O(waiters) on a hot
path. The fix stores the `LinkedListNode<HostWaiter>` returned by `AddLast` on the waiter
and removes by node in O(1). `MemoizedConversionCache` also calls `LinkedList<string>.Remove`
by value, but its list holds at most 32 entries, so it stays bounded and out of scope.

**Before**:
```csharp
_ = _waiters.AddLast(waiter);
...
_ = _waiters.Remove(waiter);
```

**After**:
```csharp
waiter.Node = _waiters.AddLast(waiter);
...
if (!granted && waiter.Node is { } node)
{
    _waiters.Remove(node);
```

**Why not covered**: E128066 reports a linear lookup inside a loop. This call runs outside
any loop and its cost depends on the queue length.

**Implementation sketch**: Report `LinkedList<T>.Remove(argument)` where the argument type is
`T` rather than `LinkedListNode<T>` and the receiver is a field or property. Raise the rule
only when the type calls `AddLast` with a discarded result and has no fixed-size eviction
bound, so a bounded LRU cache stays silent.

**Code fixer**: Add a `LinkedListNode<T>?` property on the stored type, assign it from
`AddLast`, and replace `Remove(value)` with `Remove(node)`. Keep the fixer off when the
list is passed to another method, because ownership of the node handle is unknown.

**Evidence**: `src/Harvest/Extraction/Cleaning/HostDownloadGate.cs` `HostState` in the
Hardening commit (F-09).

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Hardening).

## Cataloged Without Detail

**Candidate 12** scores 2/5: frequency 0, coverage gap 1, expressibility 0, value 1.
`ChatClashJudge` returned a non-null `Unjudged` verdict on a transient exception, and
`CachedClashJudge` persisted it as a real agreement forever (CR-01). The fix makes the
judge result nullable and skips the cache write for null. Static detection cannot tell a
deliberate fallback result from a transient failure result, so the rule waits for a
second cache decorator with the same fault.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Hardening).

**Candidate 13** scores 2/5: frequency 0, coverage gap 1, expressibility 0, value 1.
`ImageDownloader` charged every `ExecutionRejectedException` to the requested host, but
the resilience breaker is shared across hosts, so one bad host could mark healthy hosts
open (CR-03). The fix removes the failure charge on resilience rejections and counts only
transport failures. Proving that the breaker is shared needs dataflow across client
configuration, so report only a catch that updates a per-key failure counter.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Hardening).

**Candidate 14** scores 2/5: frequency 0, coverage gap 0, expressibility 1, value 1.
`HostDownloadGate` accepted a zero capacity that queued every request forever and a
zero failure threshold that opened the host at once (F-24). The constructor validates
both arguments. E128040 owns the framework concurrency limit check, so a new rule would
widen it to user-defined gate constructors. Keep the candidate until a second custom gate
appears.

**Source**: `session fix 2026-12-20` (telemetry-hotpath-perf Hardening).

## Related

- [index.md](index.md): open candidate rows
- [telemetry-hotpath-perf-fixes-2026-12-20.md](telemetry-hotpath-perf-fixes-2026-12-20.md): perf candidates 1 to 6
- [telemetry-hotpath-friction-fixes-2026-12-20.md](telemetry-hotpath-friction-fixes-2026-12-20.md): analyzer friction candidate 11
