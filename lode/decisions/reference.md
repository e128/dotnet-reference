# Reference App Decisions
*Updated: 2026-12-02T14:05:52Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## CliApp
- CliApp's result union closes the case list, and each case maps to its own exit code. The null arm is the empty case the compiler requires.

## InMemoryGreetingRepository
- Returns greetings in reverse save order. Concurrent requests can receive timestamps in a different order before they acquire the repository lock. It binds the list and its last index once because the JIT cannot hoist a field read across the indexer call.
- Stores a bounded ring under the same lock used for reads. Each save at capacity replaces the oldest retained greeting.
- Keeps the invariant `_next == Count % capacity`. Before the ring fills, `_next` is the append slot. Once full, `_next` is the oldest slot. Reads walk back from `_next - 1` and wrap at zero.
- Copies the capacity from `GreetingOptions.MaxRetainedGreetings` at construction. Later option changes do not change the ring capacity.

## GreetingService
- Treats a null name as "use the default" and a present but blank name as an expected failure.
- Rejects names longer than `GreetingOptions.MaxNameLength` before the repository saves a greeting. The length counts UTF-16 code units.

## Greeter
- Uses the default greeting for a null name and rejects a present but blank name.

## Program
- Keeps per-request Information logs out of the request path because each costs a console write and a lock per request.
- Binds `GreetingOptions` to the `Greetings` configuration section and validates the limits at startup. The binding and validation live in `GreetingOptionsRegistration`.
- Uses generated configuration binding because the Web project supports NativeAOT.
- Limits request bodies through Kestrel before JSON binding. The limit covers bodies with a content length and chunked bodies.
- Rejects query counts outside `1..MaxRecentCount`. An omitted count uses `DefaultRecentCount`.

## GreetingOptions
- Defaults cap names at 256 UTF-16 code units, retained greetings at 10000, query counts at 100, and request bodies at 16384 bytes.
- The default query count is 10. Every limit must be positive, and the default query count must not exceed the maximum.
- The original service and repository constructors use these defaults. Overloads accept options and copy the limits they use.
- Body-size tests use `WebApplicationFactory.UseKestrel` because the in-process test server does not enforce Kestrel request limits.
- Validation tests build a plain `ServiceCollection` from `GreetingOptionsRegistration`. The `WebApplicationFactory` start path races between the validation failure and provider disposal. It can surface `ObjectDisposedException` in place of `OptionsValidationException`.

Related: [Decision Records](summary.md) explains how to use this page.
