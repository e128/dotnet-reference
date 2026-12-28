# Rule Details: App Performance E128458 to E128460
*Updated: 2026-12-28T17:10:20Z*

Detection shape and code-fix behavior for the rules captured from the reference
app performance pass. The complete rule table lives in
`src/E128.Analyzers/README.md`.

## E128458: Ring-buffer snapshot copy

The analyzer matches one `for` loop in a block. The loop variable starts at
zero, increments by one, and tests `< take`. The body has exactly four
statements: a `CancellationToken.ThrowIfCancellationRequested` call, a wrap of
`index < 0` to `size - 1`, a copy `result[i] = source[index]`, and an index
decrement.

The matcher also requires the surrounding declarations. `source` is a
`List<T>`, `size` is `source.Count`, and `take` is `Math.Clamp(..., 0, size)`.
The target array uses `take` as its length. The index starts as `base - 1` in
the statement directly before the loop. `base` must be a field or local. No
tracked local may change between its declaration and the loop.

The code fix replaces the loop with a zero-count guard, one or two
`List<T>.CopyTo` segments, and `Array.Reverse`. The start is `base - take`.
The fixer picks unique `start` and `first` names and adds `using System;` when
`Array` is not in scope.

The rule stays silent for a loop without a per-element cancellation check, an
array source, a bound that is not clamped, an extra statement in the body, or a
tracked local written before the loop.

## E128459: Logging providers after minimum level

The analyzer finds a reduced extension call to
`LoggingBuilderExtensions.SetMinimumLevel` at `Warning`, `Error`, `Critical`,
or `None`. It scans the enclosing member or compilation unit for a
`ClearProviders` call on the same logging builder. The comparison follows
member chains, identifiers, and parentheses by symbol.

The rule stays silent for `Information` and lower, for a `ClearProviders` call
on a different builder, and for a chained
`ClearProviders().SetMinimumLevel(...)` call. It offers no code fix because
removing providers removes warning and error logs.

## E128460: Task.FromResult on a Task method

The rule reads the global option `e128_prefer_valuetask_return`. It is off by
default. When the value is `true`, the analyzer reads operation blocks for a
non-async ordinary method that returns `Task` or `Task<T>`. It reports the
method name when at least one return value is `Task.FromResult(...)` outside a
nested lambda or local function.

The rule stays silent without the option, for an async method, for an iterator,
for a `ValueTask` return, and for a `FromResult` call inside a nested function.
The rule gates on `ValueTask` and `ValueTask<T>` in the compilation. It offers
no code fix because the return type change alters the API contract.

## Tests

- `RingBufferSnapshotCopyAnalyzerTests`
- `RingBufferSnapshotCopyCodeFixTests`
- `LoggingProviderAfterMinimumLevelAnalyzerTests`
- `TaskFromResultValueTaskAnalyzerTests`

## Related

- [rule-details-performance-list-loops.md](rule-details-performance-list-loops.md): list and reduction loop rules
- [configuration.md](configuration.md): the `e128_prefer_valuetask_return` option
- [aspnet-core-performance.md](../aspnet-core-performance.md): request logging and provider cost
- [performance.md](../performance.md): service and ring-buffer measurements
