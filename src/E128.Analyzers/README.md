# E128.Analyzers

Roslyn analyzers and code fixes that enforce opinionated .NET conventions at compile time. Catch design, reliability, performance, and style issues before they reach code review.

Full documentation lives at [e128.github.io/dotnet-reference](https://e128.github.io/dotnet-reference/):
install steps, the rule catalog, code fixes, configuration, and the changelog.

## Purpose

A main purpose of this project is to reduce coding LLM slop. A model without guardrails fires a slop cannon. These rules turn that cannon into a slop rifle, so each generated change stays small and targeted.

## Installation

```xml
<PackageReference Include="E128.Analyzers" Version="3.50.0" PrivateAssets="all" />
```

> `PrivateAssets="all"` keeps the analyzers out of your consumers' dependency graph.

### Supported hosts

The analyzer assemblies target `netstandard2.0`, and the package carries no
dependency of its own. The package holds one build per Roslyn band:

- `analyzers/dotnet/roslyn5.9/cs` holds the base rules. Roslyn 5.9 and above
  load it, which covers the .NET SDK 10.0 and later.
- `analyzers/dotnet/roslyn5.12/cs` holds the base rules plus the union rules.
  Only a Roslyn 5.12 host loads it, which means the .NET SDK 11.0 and later.

The SDK selects one folder per package, so a host below Roslyn 5.9 loads
nothing. Roslyn reports that as CS9057, one diagnostic per project, and a
repository with `TreatWarningsAsErrors` turns it into a build failure. The
package reports it earlier as the `E128PKG0001` error and names the host
version.

E128220, E128221, and E128433 to E128437 read C# 15 union and extension
syntax. A Roslyn 5.9 compiler cannot parse that syntax, so those rules are
absent on a .NET SDK 10.0 host. Every other rule runs on both hosts.

The rules read syntax and symbols, so they work on any C# project. A rule stays
silent where the target framework cannot express what it looks for.

Versions 3.5.0 through 3.5.4 shipped a base build that referenced Roslyn 5.12,
so a .NET SDK 10.0 host rejects them with CS9057. Use 3.5.5 or later on SDK
10.0, or stay on 3.4.2 until you upgrade.

## Transitive Pinning Guidance

If your library uses Central Package Management with transitive pinning, review
its package dependencies before publishing. NuGet can promote pinned transitive
packages to explicit dependencies in the generated `.nuspec`.

E128.Analyzers prints guidance during `Pack` when the C# project enables central
transitive pinning and emits package dependencies. The message uses high
importance, so normal pack output shows it. It is not a warning or an error.
Enabled pinning alone does not prove that NuGet promoted a dependency.

The message stays silent during ordinary builds and design-time builds. It also
stays silent for non-packable projects and `SuppressDependenciesWhenPacking=true`.
It also runs for a multi-target project. Quiet verbosity can hide the message.

1. Prefer an upstream package update that removes the need for a pin.
2. Pin a version at least as high as the requested dependency version. NuGet rejects downgrades with `NU1109`.
3. Document each pin with its reason, advisory or issue reference, and removal condition.
4. Review the generated `.nuspec` for dependencies that the pin adds.
5. Run NuGet Audit for direct and transitive dependencies. Use `NuGetAuditMode=all` when you need explicit configuration.
6. When the upstream dependency meets the removal condition, remove the temporary pin.
7. Choose global or per-project pinning according to the projects that need it.

Do not hide a runtime dependency with `PrivateAssets="all"` just to remove it
from your package metadata. Consumers can then resolve an older vulnerable
version or miss a required dependency. The installation example uses
`PrivateAssets="all"` because E128.Analyzers is a development-only dependency.

See [NuGet Transitive Pinning](https://learn.microsoft.com/nuget/consume-packages/central-package-management#transitive-pinning-and-pack)
and [NuGet Audit](https://learn.microsoft.com/nuget/concepts/auditing-packages).

## Rule Retirement

Version 3.0.0 removes E128160, which reported redirected process streams that were not read before a wait.
E128223 reports the separate read-then-wait pattern.

## Rules

All rules default to **Warning** severity unless noted. Every rule includes a code fix unless noted.

### Design

| Rule    | Title                                                                                                | Code Fix |
| ------- | ---------------------------------------------------------------------------------------------------- | -------- |
| E128001 | Use `FileInfo`/`DirectoryInfo` instead of `string` paths                                             | Yes      |
| E128003 | Use `TimeProvider` instead of `DateTime.Now` / `DateTimeOffset.Now`                                  | Yes      |
| E128004 | Use `IHttpClientFactory` instead of `new HttpClient()`                                               | Yes      |
| E128005 | Seal classes that have no subclasses                                                                 | Yes      |
| E128007 | Avoid `async void` methods (non-event-handler)                                                       | Yes      |
| E128008 | Avoid sync-over-async (`.Result` / `.GetAwaiter().GetResult()`)                                      | Yes      |
| E128017 | Use primary constructor parameter directly                                                           | Yes      |
| E128019 | Do not pass `CancellationToken` by `in` reference                                                    | Yes      |
| E128021 | Do not use `in` modifier with ref struct parameters (default: Error)                                 | Yes      |
| E128030 | Do not compare `FileSystemInfo` types by reference                                   | Yes      |
| E128032 | Concrete-only DI registration with available interface                                               | Yes      |
| E128036 | `Task.Run` wrapping async lambda — unnecessary thread pool hop                                       | Yes      |
| E128042 | `Convert.ToInt32`/`ToInt64` wrapping `ExecuteScalar` without null guard                              | Yes      |
| E128044 | Type implements `IAsyncDisposable` but not `IDisposable`                                             | Yes      |
| E128045 | Avoid direct `System.Console` usage                                                                  | No       |
| E128046 | Class has excessive user-defined inheritance depth                                                   | No       |
| E128048 | Use `switch` instead of if/else-if chain on enum values                                              | Yes      |
| E128049 | Avoid `[DynamicallyAccessedMembers]` — suppress with justification if required                       | Yes      |
| E128050 | Use `TimeSpan` for time-duration values to avoid unit ambiguity (default: Error)                     | Yes      |
| E128052 | Use immutable collection interface instead of mutable concrete type (default: Info)                  | Yes      |
| E128053 | Use collection of `FileInfo`/`DirectoryInfo` instead of collection of `string` for file system paths | Yes      |
| E128058 | Return `List<T>` via `.AsReadOnly()` when exposing as `IReadOnlyList<T>`                             | Yes      |
| E128059 | Interface method parameter is unused in implementation (default: Error)                              | Yes      |
| E128060 | Return `Dictionary<K,V>` via `.AsReadOnly()` when exposing as `IReadOnlyDictionary<K,V>`             | Yes      |
| E128061 | Use an immutable type for static readonly arrays                                                     | Yes      |
| E128074 | Readonly struct property should use `init` accessor                                                  | Yes      |
| E128080 | Use `ByteSize` for data-size values to avoid unit ambiguity (default: Error)                         | Yes      |
| E128082 | Do not unwrap `ByteSize` via cast                                                                    | Yes      |
| E128087 | Static numeric field should not be incremented with ++/--                                            | Yes      |
| E128218 | State encoded across several members (default: Info)                                                 | Yes      |
| E128219 | Memberless abstract base with all derivation in one assembly should be closed                        | Yes      |
| E128220 | Union switch ends in a discard or var arm instead of a null arm                                      | Yes      |
| E128221 | Union Value read or case cast outside a pattern match                                                | No       |
| E128433 | Extension indexer on an array or string is ignored                                                   | No       |
| E128435 | Union or closed-hierarchy switch statement omits a case type                                         | No       |
| E128436 | Union or closed-hierarchy switch expression has no null arm                                          | No       |
| E128225 | Abstract base with members is a closed hierarchy                                                     | Yes      |
| E128232 | The `dynamic` keyword defeats compile-time type checking                                             | No       |
| E128257 | Bound options property is not public                                                 | No       |
| E128259 | Type name is the plural of a sibling type (default: Info)                              | No       |
| E128262 | IHttpContextAccessor injected into a plain service (default: Info)                   | No       |
| E128309 | Avoid `async void` event handlers and local functions (E128007 owns other methods)                   | No       |
| E128338 | Configuration read outside the composition root                                                        | No       |
| E128343 | Mutable static state in a controller or authentication handler                                         | No       |
| E128365 | Return a result type instead of a tuple with a nullable error string                                 | No       |
| E128421 | Bound options property type is not configuration-bindable                                            | No       |

### Reliability

| Rule    | Title                                                                                 | Code Fix |
| ------- | ------------------------------------------------------------------------------------- | -------- |
| E128011 | `[GeneratedRegex]` missing `matchTimeoutMilliseconds`                                 | Yes      |
| E128012 | `RegexOptions.Compiled` is redundant in `[GeneratedRegex]`                            | Yes      |
| E128013 | `[GeneratedRegex]` pattern has repeated wildcards                                     | Yes      |
| E128014 | `[GeneratedRegex]` pattern has a repeated group that can split across iterations      | Yes      |
| E128016 | `DateTime.Parse`/`ParseExact` missing `DateTimeStyles` parameter                      | Yes      |
| E128020 | Do not use `in` modifier with mutable structs                                         | Yes      |
| E128023 | Avoid hardcoded `/tmp` path                                                           | Yes      |
| E128028 | `Task.FromResult` wraps sync I/O that has an async alternative                        | Yes      |
| E128031 | `AddSingleton` factory returns `IDisposable`                                          | Yes      |
| E128033 | Options class bound via `.Bind()` has init-only property                              | Yes      |
| E128034 | Constructor `new`s a DI-registered type — inject via DI instead                       | No       |
| E128035 | Concrete-type DI dependency without direct registration                               | Yes      |
| E128037 | Unbounded `Task.WhenAll` over async `Select` or a `Task.Run` list                      | No       |
| E128038 | `Task.WhenAll` async lambda missing `CancellationToken` propagation                   | Yes      |
| E128039 | Catch filter must exclude `OperationCanceledException`                                | Yes      |
| E128040 | Concurrency limit must be positive                                                    | Yes      |
| E128041 | `JsonDocument.RootElement` must not escape the document's `using` scope               | No       |
| E128051 | Broad catch in async `HttpClient` method missing `OperationCanceledException` handler | Yes      |
| E128056 | File existence check TOCTOU race condition                                            | Yes      |
| E128057 | Unprotected cleanup in finally block                                                  | Yes      |
| E128064 | Disk write-then-read round-trip — use the in-memory value instead of reading back     | Yes      |
| E128070 | Pool `Rent()` capacity must be bounded — guard with `Math.Min`                        | Yes      |
| E128076 | Materialize `QuerySelectorAll` result before iterating                                | Yes      |
| E128077 | `TextContent` string match requires a preceding length guard                          | Yes      |
| E128078 | `GetAttribute("href")` on element that does not carry href                            | No       |
| E128079 | `CompositeDetection` with single generic ID selector lacks specificity                | No       |
| E128086 | `ArrayPool` buffer used as `SqliteParameter` value without `Size`                     | Yes      |
| E128089 | Avoid bare `.Parse()` — use `TryParse` to handle invalid input                        | No       |
| E128092 | Use async `File.*Async` overload instead of sync method                               | Yes      |
| E128093 | Use async `DbConnection`/`DbCommand` `*Async` overload instead of sync method         | Yes      |
| E128096 | Detect synchronous call to async local function via `.Result` or `.Wait()`            | Yes      |
| E128099 | Wait for process exit with a provable timeout                                         | Yes      |
| E128100 | Catch filter reads negated token state on `OperationCanceledException`                | Yes      |
| E128101 | Verify process output file exists before use                                          | Yes      |
| E128103 | DI resolve or named HttpClient resolve with no registration                           | No       |
| E128109 | `stackalloc` must be bounded and outside loops                                        | Yes      |
| E128110 | Zero a pooled buffer before `Return`                                                  | Yes      |
| E128111 | Pooled buffer used after `Return`                                                     | No       |
| E128154 | Singleton service depends on a scoped service or DbContext                            | No       |
| E128155 | Mutating the loop source inside its own foreach                                       | Yes      |
| E128159 | TaskCompletionSource without RunContinuationsAsynchronously                           | Yes      |
| E128161 | Path.Combine with a rooted or parent segment                                          | Yes      |
| E128162 | Local used after an explicit Dispose                                                  | No       |
| E128163 | ImmutableArray field left at its default                                              | Yes      |
| E128170 | `Split(...)[n]` index with no length guard                                            | No       |
| E128171 | Committed `Assert.Fail` red-phase stub                                                | No       |
| E128172 | `catch` swallows an assertion failure                                                 | Yes      |
| E128173 | `[SuppressMessage]` or `[ExcludeFromCodeCoverage]` with no justification              | No       |
| E128174 | Constructor past the `e128_max_ctor_dependencies` ceiling                             | No       |
| E128175 | `SemaphoreSlim` wait with no `finally` release guarantee                              | Yes      |
| E128176 | Event subscription that keeps the subscriber alive                                    | Yes      |
| E128177 | Report a record member with a mutable collection type                                 | No       |
| E128178 | Report two members that map to one JSON property name (default: Error)                | No       |
| E128179 | Options type bound from configuration with no validation call                         | Yes      |
| E128181 | HttpClient.Timeout set to an infinite value hangs the caller                          | No       |
| E128182 | IAsyncEnumerable value enumerated twice                                               | No       |
| E128183 | Task.WhenAny result is never awaited                                                  | No       |
| E128186 | Await inside a finally block                                                          | No       |
| E128188 | Exception filter reads the message text                                               | No       |
| E128189 | GCHandle with no Free call                                                            | Yes      |
| E128190 | FileStream created without asynchronous I/O                                           | Yes      |
| E128192 | GetBuffer on a MemoryStream with a hidden buffer                                      | No       |
| E128193 | Disposable field overwritten in a loop without a dispose                              | No       |
| E128194 | Lazy<T> field without thread safety                                                   | Yes      |
| E128195 | Configuration key absent from the appsettings files                                   | No       |
| E128196 | JsonSerializerOptions mutated after first use                                         | No       |
| E128197 | Fixed day count used as a calendar month                              | No       |
| E128198 | Substring count built from a length minus a constant                                  | No       |
| E128234 | A FileStream position is shared across parallel readers                               | No       |
| E128238 | Array comparison uses reference equality, not element equality                        | Yes      |
| E128239 | `Stream.Read` count discarded before a later buffer read                              | No       |
| E128240 | Blocking call inside a `lock` body                                                    | No       |
| E128243 | Span over a list invalidated by a later mutation                                      | No       |
| E128244 | Zero guard after the division                                                         | No       |
| E128245 | Enum cast outside the member set                                                      | No       |
| E128246 | Flags member value is not a power of two                                              | No       |
| E128248 | Loop counter is a `float` or `double`                                                 | No       |
| E128250 | Private field assignment overwritten before a read                                    | Yes      |
| E128251 | Loop has no exit path                                                                 | No       |
| E128258 | Service lookup throws a generic exception with no key                                  | No       |
| E128260 | Retained memory is read after its owner is disposed                                   | No       |
| E128269 | Declaration syntax read without a syntax tree check                                   | Yes      |
| E128270 | Rented pooled buffer is never returned                                                | Yes      |
| E128273 | Multiline regex uses a whitespace escape across a line boundary                       | No       |
| E128274 | Synchronous directory enumeration inside an async method                              | No       |
| E128277 | HttpClient BaseAddress path is missing a trailing slash                             | No       |
| E128278 | Async call is not awaited inside a using block                                        | No       |
| E128279 | Nested task from TaskFactory.StartNew is not unwrapped                                | No       |
| E128280 | Task result is discarded by the delegate conversion                                   | No       |
| E128292 | Guard predicate returns true from a catch block                                       | No       |
| E128297 | Command action discards the exit code                                                 | Yes      |
| E128299 | `using` resource is a `Task` of a disposable result                                   | Yes      |
| E128301 | Legacy thread-switching call such as `Dispatcher.Invoke`                              | No       |
| E128302 | `Task.Wait`, `WaitAll`, `WaitAny`, or `GetResult` on a configured awaiter             | No       |
| E128303 | Await or return of a `Task` that the function did not start                           | No       |
| E128304 | Discarded `SwitchToMainThreadAsync` awaitable                                         | Yes      |
| E128305 | Main-thread type used before a thread check                                           | No       |
| E128306 | `Lazy<Task>` or `JoinableTaskFactory.Run` inside a `Lazy` factory                     | No       |
| E128307 | Call omits the `JoinableTaskFactory` overload                                         | No       |
| E128310 | Async lambda converts to a void delegate                                              | No       |
| E128311 | `JoinableTaskFactory.Run` or `Join` in a non-public member                            | No       |
| E128312 | Blocking call inside an async context                                                 | Yes      |
| E128313 | Public sync method blocks in `Run` and has no async option                            | No       |
| E128314 | `ContinueWith` or `StartNew` without a `TaskScheduler`                                | No       |
| E128315 | `AsyncEventHandler` invoked directly                                                  | No       |
| E128316 | Thread assertion inside a conditional or loop body                                    | No       |
| E128317 | Thread assertion in an async method                                                   | Yes      |
| E128318 | Dropped awaitable in a function that is not async                                     | No       |
| E128319 | Type implements only the VS `IAsyncDisposable`                        | Yes      |
| E128320 | Type test on only the VS `IAsyncDisposable`                           | No       |
| E128321 | `null` returned from a `Task`-returning member                                        | Yes      |
| E128322 | `JoinableTaskContext` created with a null `SynchronizationContext`                    | Yes      |
| E128323 | `ThreadStatic` on an instance member                                                  | No       |
| E128324 | `ThreadStatic` member written in a type initializer                                   | No       |
| E128325 | Async method whose only await ends the body (default: Info)                           | Yes      |
| E128326 | Core package version below its group in `Directory.Packages.props`                    | Yes      |
| E128327 | Search result used as an index without a miss guard                                   | No       |
| E128328 | Exception message text drives control flow                                            | No       |
| E128329 | Positional selection from an unordered collection                                     | No       |
| E128330 | Broad catch converts cancellation into a failure                                       | No       |
| E128332 | Delegate invoked inside a lock                                                        | No       |
| E128333 | Parsed enum value is not validated                                                    | No       |
| E128334 | Multi-byte `BitConverter` call has no explicit byte order                             | No       |
| E128335 | Runtime hash code used outside equality                                               | No       |
| E128336 | Health check implementation has no registration                                       | No       |
| E128337 | Timer created outside a `TimeProvider`                                                | No       |
| E128344 | Signed `Math.Abs` result used in modulo                                               | No       |
| E128350 | Unobserved task result                                                                | No       |
| E128351 | Type with a disposable field should implement IDisposable                             | No       |
| E128352 | Property returns a created disposable                                                 | No       |
| E128353 | Return type does not indicate disposal                                                | No       |
| E128354 | Member mixes injected and created ownership                                           | No       |
| E128355 | Member returns a created and a cached disposable                                      | No       |
| E128356 | Dispose a disposable asynchronously                                                   | No       |
| E128357 | Do not use a finalizer                                                                | No       |
| E128358 | Prefer a using statement                                                              | No       |
| E128359 | Dispose the previous value before reassignment                                        | No       |
| E128360 | Do not lock on a publicly accessible instance                                         | No       |
| E128366 | Redirected process stream is never read                                                | No       |
| E128367 | Cancelled process wait leaves the child running                                        | No       |
| E128368 | Unfiltered cancellation catch swallows caller cancellation                              | No       |
| E128369 | Async lambda passed to a synchronous overload                                          | Yes      |
| E128376 | Symbol identity compared by display string                                             | No       |
| E128378 | KeepNoTrivia removal drops directive lines                                             | Yes      |
| E128385 | Placeholder await of a completed task                                                  | No       |
| E128386 | Blocking wait in a synchronous function                                                | No       |
| E128387 | Task.Run wraps a single log call                                                       | No       |
| E128388 | Add IDisposable interface                                                              | No       |
| E128389 | Call Dispose(true)                                                                     | No       |
| E128390 | Call Dispose(false)                                                                    | No       |
| E128391 | SuppressFinalize on a sealed type                                                      | No       |
| E128392 | Seal a class with no virtual DisposeAsyncCore                                          | No       |
| E128393 | Equals parameter without NotNullWhen                                                   | No       |
| E128394 | Rethrow of a stored exception without ExceptionDispatchInfo                            | No       |
| E128395 | Unsigned or int arithmetic that wraps before widening to long                          | No       |
| E128396 | Exception message passed to a log method without the exception                         | No       |
| E128397 | Assembly.GetTypes without a ReflectionTypeLoadException handler                        | No       |
| E128412 | Required JSON constructor parameter has no default                                     | Yes      |
| E128413 | HttpClient timeout at or below the pipeline timeout                                    | No       |
| E128414 | JsonElement parsed through a document or serializer                                    | Yes      |
| E128419 | Closed type serialized without InferClosedTypePolymorphism                             | Yes      |
| E128420 | HybridCache entry created without explicit options                                     | No       |
| E128422 | Shared state file is written in place                                                 | Yes      |
| E128423 | FindNode omits the innermost tie break for an invocation                          | Yes      |
| E128424 | Timeout CancellationTokenSource is not linked to the caller token                 | No       |
| E128426 | Async fast path ignores a canceled token                                          | Yes      |
| E128427 | Faulted single-flight entry stays in the map                                      | Yes      |
| E128429 | Process kill catch omits documented exceptions                                    | Yes      |
| E128431 | JSON source context mismatches HTTP JSON options                                  | Yes      |
| E128437 | Union with multiple object-shaped cases has no JSON classifier                    | No       |
| E128464 | Task.WhenEach item is never observed                                               | No       |
| E128465 | Bounded channel TryWrite result is discarded                                       | No       |
| E128466 | Channel writer is never completed                                                  | No       |
| E128467 | Parallel body mutates a non-concurrent collection                                  | No       |
| E128468 | Field write follows value task source completion                                   | No       |
| E128471 | Keyed HttpClient registered with the Transient lifetime                            | No       |
| E128475 | Frozen conversion drops the source comparer                                        | No       |
| E128476 | Alternate lookup comparer does not support the alternate key                       | No       |
| E128483 | Discarded task callee catches only specific exceptions                             | No       |

### Performance

| Rule    | Title                                                                                                            | Code Fix |
| ------- | ---------------------------------------------------------------------------------------------------------------- | -------- |
| E128009 | Use `MinBy`/`MaxBy` instead of `OrderBy().First()`                                                               | Yes      |
| E128010 | Pass `HttpCompletionOption.ResponseHeadersRead` to `HttpClient` calls                                            | Yes      |
| E128015 | Use string interpolation instead of `string.Format`                                                              | Yes      |
| E128018 | Use `ToArray()` instead of `ToList()` for read-only `foreach`                                                    | Yes      |
| E128026 | Redundant `HashSet` allocation in `FrozenSet` creation                                                           | Yes      |
| E128027 | Use `FrozenSet`/`FrozenDictionary` for static readonly collections                                               | Yes      |
| E128029 | Replace multi-string OR-chain with `HashSet.Contains`                                                            | Yes      |
| E128066 | Linear lookup inside loop creates O(n²) complexity                                                               | Yes      |
| E128067 | String concatenation in loop creates O(n²) allocations                                                           | Yes      |
| E128068 | Sort operation inside loop creates O(n² log n) complexity                                                        | Yes      |
| E128069 | `List.Insert(0, ...)` in loop creates O(n²) complexity                                                           | No       |
| E128072 | Prefer `SHA256.HashData()` over `SHA256.Create()` (default: Info)                                                | Yes      |
| E128081 | Use `StringBuilderPool` instead of `new StringBuilder()` (default: Info)                                         | No       |
| E128083 | Use `ImmutableCollectionsMarshal.AsImmutableArray` instead of `ImmutableArray.Create/CreateRange` with `ToArray` | Yes      |
| E128084 | Use `CollectionsMarshal.AsSpan` instead of `List.GetRange`, a list indexer loop, or a value-type `foreach`       | Yes      |
| E128085 | Use `foreach` + `AddRange` instead of `SelectMany.ToList`                                                        | Yes      |
| E128098 | Collapse chained or looped `string.Replace` calls into a single pass                                             | Yes      |
| E128102 | Use `SearchValues<char>` for `IndexOfAny` scans                                                                  | Yes      |
| E128106 | Index a collection with a bound taken from a different collection                                                | No       |
| E128116 | Do not use `MethodImplOptions.AggressiveOptimization`                                                            | Yes      |
| E128117 | Use `LibraryImport` instead of `DllImport`                                                                       | Yes      |
| E128121 | Use `SequenceEqual` instead of an element-by-element loop                                                        | Yes      |
| E128122 | Guard an expensive log argument with `IsEnabled`                                                                 | Yes      |
| E128123 | Use `[GeneratedRegex]` for a constant pattern                                                                    | Yes      |
| E128124 | Cache `SearchValues` in a static readonly field                                                                  | Yes      |
| E128131 | Parse UTF-8 bytes with the span overload instead of a decoded string                                             | Yes      |
| E128132 | Do not use a culture-aware comparer for a collection key                                                         | Yes      |
| E128133 | Use an alternate lookup instead of a temporary string key                                                        | Yes      |
| E128134 | Use `BitOperations.PopCount` instead of a shift loop                                                             | Yes      |
| E128135 | Use `TensorPrimitives` instead of a reduction loop                                                           | Yes      |
| E128140 | Use `Span.Fill`/`Clear`/`CopyTo` instead of an element loop                                                      | Yes      |
| E128141 | Use a `u8` literal instead of `Encoding.UTF8.GetBytes`                                                           | Yes      |
| E128152 | Complexity past the `e128_max_complexity` ceiling (nested loops, recursion)                                      | Yes      |
| E128153 | List.RemoveAt(0) in loop creates O(n²) complexity                                                               | No       |
| E128180 | Entity Framework Core query executed inside a loop                                                               | No       |
| E128185 | Entity Framework Core SaveChanges inside a loop                                                                  | No       |
| E128187 | Parallel.ForEachAsync without a degree cap (default: Info)                                                       | No       |
| E128203 | HTTP request inside a loop creates N+1 round trips                                                               | No       |
| E128204 | Database command inside a loop runs one round trip per iteration                                                 | No       |
| E128205 | Collection filled in a loop has a known final count                                                              | Yes      |
| E128206 | Empty loop body spins the CPU                                                                                    | No       |
| E128207 | Reflection lookup inside a loop                                                                                  | Yes      |
| E128208 | `ContainsKey` then indexer on a `ConcurrentDictionary`                                                           | Yes      |
| E128209 | `GetBytes(...).Length` inside a loop allocates a byte array for its length                                       | Yes      |
| E128210 | `new Regex` inside a loop with a loop-invariant pattern                                                          | Yes      |
| E128211 | `Task.Delay` in a loop has no cancellation token                                                                | No       |
| E128212 | `ToCharArray` result used only for indexing or iteration                                                        | Yes      |
| E128213 | `Activator.CreateInstance` inside a loop                                                                        | No       |
| E128214 | HTTP handler does not enable automatic decompression                                                            | No       |
| E128215 | `StringBuilder` created without capacity for a known append count                                               | Yes      |
| E128216 | Unbounded channel can grow without limit                                                                        | No       |
| E128217 | Large struct passed or returned by value                                                                         | Yes      |
| E128223 | Hand-rolled child-process capture (use `Process.RunAndCaptureText`)                                             | No       |
| E128224 | Read-only `MemoryStream` over a string or byte array                                                            | No       |
| E128226 | Comparer set built by constructor and `Add` loop                                                                | Yes      |
| E128271 | MemoryStream round trip copies a byte array                                                     | No       |
| E128229 | Middleware binds the `Func<Task>` next delegate                                                                | Yes      |
| E128230 | Static files served through the runtime pipeline                                                               | No       |
| E128231 | `string.Split` result enumerated without a stored array                                                        | Yes      |
| E128233 | Parallel.For runs one delegate per item                                                                          | Yes      |
| E128235 | Readonly field re-read inside a loop                                                                             | Yes      |
| E128247 | A readonly field copies its mutable struct on every call                                                        | No       |
| E128249 | `Array.Resize` or `Concat` regrows an array inside a loop                                                       | No       |
| E128253 | Struct dictionary or set key without `IEquatable<T>`                                                            | No       |
| E128255 | Use `TensorPrimitives` instead of an element-wise loop                                                           | Yes      |
| E128276 | Use `EventArgs.Empty` instead of a new `EventArgs`                                                              | Yes      |
| E128298 | Redundant `QuerySelectorAll` materialization before an enumerate-and-remove loop                                | No       |
| E128331 | Enumerate the concurrent dictionary instead of its `Keys` or `Values`                                            | Yes      |
| E128339 | Enum reflection call inside a loop                                                                                | No       |
| E128340 | Params array parameter is only read                                                                               | Yes      |
| E128341 | Small fixed size buffer allocated on the heap                                                                     | No       |
| E128342 | Redundant `ToList` or `ToArray` call                                                                              | Yes      |
| E128361 | Use Span membership instead of IndexOf membership comparison                                                     | Yes      |
| E128362 | Unnecessary async and await                                                                                      | No       |
| E128345 | Large temporary array allocated per call                                                                          | No       |
| E128371 | `ToArray` copy before a span overload                                                             | No       |
| E128372 | Certificate `RawData` allocates a copy                                                            | Yes      |
| E128373 | gRPC metadata key is not lowercase                                                                | Yes      |
| E128377 | Type resolution runs for every node                                                                               | No       |
| E128399 | Struct equality uses default `ValueType.Equals`                                                                   | No       |
| E128400 | Generic switch boxes nullable and enum values                                                                     | No       |
| E128401 | Interpolated exception message built inline in a hot method                                                       | Yes      |
| E128402 | Throw helper method lacks `[DoesNotReturn]`                                                                        | Yes      |
| E128403 | `decimal.GetBits` allocates an `int` array                                                                         | Yes      |
| E128404 | `Convert.ChangeType` inside a loop                                                                                | No       |
| E128405 | `Expression` delegate compiled once in generic code never tiers                                                    | No       |
| E128406 | `stackalloc` byte buffer round-trip through `BitConverter`                                                        | No       |
| E128407 | `BigInteger` arithmetic in a 128-bit conversion                                                                   | No       |
| E128408 | `ConcurrentDictionary.GetOrAdd` factory lambda captures a per-call argument                                       | Yes      |
| E128409 | Non-generic `IEnumerator` or `IEnumerable` enumeration boxes value-type elements                                  | No       |
| E128410 | Generic virtual method call on a hot path                                                                         | No       |
| E128411 | Async method awaits a ValueTask after synchronous work                                            | No       |
| E128415 | `StringBuilder` snapshot through `ToString` plus `Clear`                                                          | Yes      |
| E128416 | `IPAddress.TryParse` with a discarded result                                                                    | Yes      |
| E128417 | Prefix-count loop reimplements `CommonPrefixLength`                                                             | Yes      |
| E128418 | First-match loop reimplements a `MemoryExtensions` search                                                       | Yes      |
| E128425 | Benchmark body constructs a target with side-effecting setup                                                    | No       |
| E128430 | Concurrent dictionary count gate before TryGetValue is redundant                                                  | Yes      |
| E128432 | Minimal API handler wraps the result value                                                                        | Yes      |
| E128434 | Deferred sequence extension indexer inside a loop                                                                 | No       |
| E128458 | Ring-buffer snapshot copies one element at a time                                                                 | Yes      |
| E128459 | Logging providers remain after raising the minimum log level                                                      | No       |
| E128460 | Non-async Task method returns Task.FromResult                                                                     | No       |
| E128461 | Pass the PipeReader to JsonSerializer (default: Info)                                                             | No       |
| E128462 | Serialize JSON directly to UTF-8 bytes (default: Info)                                                             | Yes      |
| E128469 | Task.WhenAny drain loop can use Task.WhenEach (default: Info)                                                      | No       |
| E128470 | RegisterWaitForSingleObject captures the ExecutionContext (default: Info)                                          | No       |
| E128472 | HTTP JSON options disable the generated serialization fast path (default: Info)                                    | No       |
| E128473 | UTF-8 text result sets the default status code (default: Info)                                                     | No       |
| E128474 | Typed header collection read only to test for values (default: Info)                                               | No       |
| E128477 | Use Convert.ToHexString instead of a per-byte hex loop (default: Info)                                             | No       |
| E128481 | Regular expression creates matches just to count them (default: Info)                                              | No       |

### Security

| Rule    | Title                                                                          | Code Fix |
| ------- | ------------------------------------------------------------------------------ | -------- |
| E128071 | Use an approved cryptographic algorithm                                        | Yes      |
| E128075 | Use `RandomNumberGenerator` instead of `Random` in crypto context              | Yes      |
| E128091 | Use `ArgumentList` instead of a built `Arguments` string on `ProcessStartInfo` | Yes      |
| E128142 | Do not instantiate a Managed or CNG cryptography type                          | Yes      |
| E128143 | Use an RSA key of at least 3072 bits or an approved curve                      | No       |
| E128144 | Use an authenticated cipher mode                                               | No       |
| E128145 | Use a strong PBKDF2 configuration                                              | No       |
| E128146 | Use TLS 1.2 or later                                                           | Yes      |
| E128147 | RNGCryptoServiceProvider is deprecated                                         | Yes      |
| E128148 | Do not use a cipher excluded by policy                                         | No       |
| E128149 | Use the full 16-byte AES-GCM tag                                               | Yes      |
| E128150 | Do not use SHA-3, SHAKE or KMAC                                                | Yes      |
| E128151 | Use an HMAC key at least as long as the hash output                            | No       |
| E128156 | HttpClient certificate validation accepts every certificate (default: Error)   | Yes      |
| E128157 | Fixed-time comparison of a secret-derived value                                | Yes      |
| E128164 | Hardcoded absolute URL in source                                               | No       |
| E128165 | Hardcoded secret or connection string in source                                | No       |
| E128166 | Sensitive value passed to a logger call                                        | No       |
| E128167 | Deferred-work comment with no work-item reference                              | No       |
| E128168 | Skipped test with no work-item reference in its reason                         | No       |
| E128169 | `[Obsolete]` with no message                                                   | No       |
| E128184 | Recursive delete outside a proven safe root                    | No       |
| E128191 | PFX import without EphemeralKeySet                                             | No       |
| E128202 | Unvalidated JWT claims used as an identity                                     | No       |
| E128222 | `Path.Combine` of a root `.FullName` and an uncontained leaf                   | Yes      |
| E128227 | HTTP body read without a size bound                                            | Yes      |
| E128228 | Token validation flag set to constant false                                    | No       |
| E128241 | CORS policy allows any origin with credentials                                 | No       |
| E128242 | Antiforgery missing on a state-changing action                                 | Yes      |
| E128256 | Local filesystem path passed to a logger call                                  | Yes      |
| E128263 | Containment test compares a root with no directory separator                   | Yes      |
| E128264 | `[GeneratedRegex]` repeated group has overlapping alternatives                 | No       |
| E128265 | Non-constant regex pattern with no timeout                                     | No       |
| E128266 | Certificate chain result ignored or policy weakened                            | Yes      |
| E128267 | Decompression loop has no output bound                                         | Yes      |
| E128268 | Symmetric key set from a text encoding                                         | No       |
| E128272 | Post-quantum migration review (opt-in)                           | No       |
| E128275 | Authorization result is discarded                                              | No       |
| E128281 | Endpoint has no authorization                                                  | Yes      |
| E128282 | JWT signing key is hardcoded                                                   | No       |
| E128283 | Security cookie is weakened                                                    | Yes      |
| E128284 | Secret stored in appsettings                                                   | No       |
| E128285 | Password is hardcoded                                                          | No       |
| E128286 | Created disposable is never disposed                                           | No       |
| E128287 | Created disposable is discarded                                                | No       |
| E128288 | Injected disposable is disposed                                                | No       |
| E128289 | Disposed instance is returned                                                  | No       |
| E128290 | Task is returned from a using scope                                            | No       |
| E128291 | Reference type used in finalizer context                                       | No       |
| E128293 | Type is activated from a run-time name or bytes                                | No       |
| E128294 | gRPC detailed errors are enabled                                               | No       |
| E128295 | gRPC call credentials are sent over a plaintext channel                        | No       |
| E128296 | Cipher uses a literal or reused IV or nonce                                    | No       |
| E128346 | Forwarded headers trust boundary removed                                       | No       |
| E128347 | Database connection without enforced TLS                                       | No       |
| E128348 | Sensitive diagnostics enabled outside development                              | No       |
| E128349 | Fixed salt in password-based key derivation                                    | No       |
| E128379 | RSA use where a post-quantum algorithm is available (default: Error)            | No       |
| E128380 | Secret member printed by record ToString                                       | No       |
| E128381 | Unzeroed key and password buffers (default: Info)                              | No       |
| E128382 | Remote query string built by interpolation                                     | No       |
| E128383 | Credentials formatted into an ODBC connection string                           | No       |
| E128384 | Regex replacement string built from a runtime value                            | No       |
| E128482 | Route group overrides endpoint antiforgery requirement                         | No       |

### Style

| Rule    | Title                                                                                   | Code Fix |
| ------- | --------------------------------------------------------------------------------------- | -------- |
| E128002 | Use `string.Empty` instead of `""`                                                      | Yes      |
| E128006 | Explicit UTF-8 encoding                                                                 | Yes      |
| E128024 | Non-XML-doc comment above method declaration                                            | Yes      |
| E128025 | Use `Path.GetRandomFileName()` instead of `Guid.NewGuid()` in temp paths                | Yes      |
| E128043 | Do not use the null-forgiving operator                                                  | Yes      |
| E128047 | `#pragma warning disable` without justification comment                                 | Yes      |
| E128055 | Unbalanced `#pragma warning disable` without matching restore                           | Yes      |
| E128063 | Mid-name underscore in private static member (IDE1006 rename artifact) (default: Error, silent in test code) | Yes      |
| E128065 | `#pragma warning disable` with multiple IDs — use one pragma per ID                     | Yes      |
| E128363 | Method too long                                                                         | No       |
| E128094 | `#pragma warning disable` before file-scoped namespace (default: Error)                 | Yes      |
| E128300 | Async suffix does not match the return type (code fix renames private methods only)     | Yes      |
| E128374 | Variable is named underscore                                                            | No       |
| E128398 | Elapsed time measured by wall-clock subtraction                         | Yes      |

### Testing

| Rule    | Title                                                                 | Code Fix |
| ------- | --------------------------------------------------------------------- | -------- |
| E128054 | Class creates temp directory without cleanup interface                | Yes      |
| E128062 | Test uses outdated `ReferenceAssemblies` — does not match project TFM | Yes      |
| E128073 | Test method missing `[Trait("Category", ...)]` attribute              | Yes      |
| E128097 | Comment inside test code                                              | Yes      |
| E128104 | Assertion with literal operands                                       | No       |
| E128105 | Test method calls an out-of-repo resolver without a skip guard        | No       |
| E128107 | Test matches one low-value test condition (off by default)            | Yes      |
| E128364 | Sealed class passed to NSubstitute                                    | No       |
| E128108 | Test matches two or more low-value test conditions (off by default)   | Yes      |
| E128236 | A test waits a fixed delay instead of a signal                        | No       |
| E128237 | A test is disabled outside the xUnit Skip form                        | No       |
| E128375 | Test data source is named by a string                                 | No       |
| E128428 | Test method returns early when a fixture is missing                   | No       |

### Maintainability

| Rule    | Title                                                   | Code Fix |
| ------- | ------------------------------------------------------- | -------- |
| E128088 | Switch over an enum does not case every member          | Yes      |
| E128090 | Avoid reflection in test methods (default: Info)        | No       |
| E128199 | Method calls itself directly (default: Info)            | No       |
| E128201 | Conditional directives past the ceiling (default: Info) | No       |

### Unsafe

| Rule    | Title                                                                                                | Code Fix |
| ------- | ---------------------------------------------------------------------------------------------------- | -------- |
| E128112 | Do not reinterpret one type as another with `Unsafe.As`                                               | Yes      |
| E128113 | Use the unaligned `Unsafe` read and write methods                                                    | Yes      |
| E128114 | Index the array instead of bypassing its bounds check                                                | Yes      |
| E128115 | Do not reinterpret between `bool` and `int`                                                          | Yes      |
| E128118 | Do not reinterpret bytes as a non-blittable type                                                     | Yes      |
| E128119 | Use an inline array instead of a fixed-size buffer                                                   | Yes      |
| E128120 | Do not skip local initialization without a measured reason                                           | Yes      |
| E128125 | Pin the object explicitly with `fixed`                                                               | No       |
| E128126 | Do not write to a string through a fixed pointer                                                     | No       |
| E128127 | Do not create a null managed reference                                                               | No       |
| E128128 | Keep the delegate alive while native code holds its function pointer                                 | No       |
| E128129 | Do not move a type that holds references through `Unsafe`                                            | No       |
| E128136 | Do not pair a pointer parameter with a separate length parameter                                     | No       |
| E128137 | Do not bind to a non-public BCL member through reflection                                            | No       |
| E128138 | Do not build dynamic methods with raw IL                                                             | No       |
| E128139 | Do not move a non-blittable type through an unaligned access                                         | Yes      |
| E128200 | Do not declare a function pointer type                                                               | Yes      |
| E128254 | Do not write a static readonly field through reflection                                              | No       |
| E128261 | Byte-wise access of a padded struct                                                                  | No       |
| E128370 | Pointer from a `fixed` statement escapes its scope                                                   | No       |

## What each rule catches

### E128001 &mdash; File system path types

Flags a `string` parameter that reaches a file or directory constructor, such as `FileInfo` or `StreamReader`.
The parameter can reach the constructor directly or through a `Path` call.
A local that the method assigns again does not count as an alias of the parameter.
The rule skips overrides, interface implementations, and strings that only feed static `File` or `Directory` methods.

For empty bodies and positional record parameters, the rule checks the name instead.
It matches path words such as `dir` and also accepts compounds such as `filepath`.
For `Option<string>` and `Argument<string>`, it also accepts file words such as `filename` and exact names such as `input` and `output`.
Names such as `direction`, `--profile`, and `--output-format` stay silent when the rule checks the name.

```csharp
// Before (warns)
void Save(string filePath)
{
    var file = new FileInfo(filePath);
}

// After
void Save(FileInfo file) { }

// Silent: File.ReadAllText accepts no FileInfo
void Load(string filePath) => File.ReadAllText(filePath);
```

### E128003 &mdash; TimeProvider over DateTime

Flags `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today`, `DateTimeOffset.Now`, and `DateTimeOffset.UtcNow`. These are untestable, so inject `TimeProvider` via DI instead. A static field initializer and a `nameof` operand stay silent. The code fix maps `Now` to `GetLocalNow().LocalDateTime` and `Today` to `GetLocalNow().LocalDateTime.Date`, which keeps the local time zone.

```csharp
// Before (warns)
var now = DateTime.UtcNow;

// After — inject TimeProvider
var now = timeProvider.GetUtcNow().UtcDateTime;
```

### E128004 &mdash; IHttpClientFactory

Flags `new HttpClient()`. Direct instantiation leaks sockets and ignores DI-managed handlers.

The code fix replaces the call with `CreateClient()` on an `IHttpClientFactory` field. It reuses a nonnullable factory field only when every constructor assigns that field from a parameter before any other work. A new factory assignment goes first in the constructor body. The fix applies only in an instance member of a class with a supported constructor. It declines a class with a custom base type unless the class is sealed and declares no override or interface implementation. It also declines initializers, static code, structs, records, a name that a local or parameter shadows, and unsupported constructor shapes. Fix All is unavailable.

### E128005 &mdash; Sealed by default

Flags an unsealed, concrete class that extends a class other than `object` and has no subclasses in the compilation.
The rule skips records and classes that appear as generic constraints.
The code fix declines a class that introduces a `virtual` or `protected` member. It can still seal a class that overrides an inherited member.

```csharp
public abstract class Service { }

// Before (warns)
public class MyService : Service { }

// After
public sealed class MyService : Service { }
```

### E128007 &mdash; Async void

Flags `async void` methods that are not event handlers. Exceptions in `async void` crash the process. The code fix declines an override and any interface implementation, because the return type must match the interface member.

```csharp
// Before (warns)
async void LoadData() { await db.QueryAsync(); }

// After
async Task LoadData() { await db.QueryAsync(); }
```

### E128008 &mdash; Sync-over-async

Flags `.Result` and `.GetAwaiter().GetResult()` on tasks. These block the calling thread and risk deadlocks. A `GetAwaiter()` call that `GetResult()` does not follow stays silent, and so does a `nameof` operand. E128302 reports `.Wait()`. The code fix declines an override, an interface implementation, an iterator, a `ref` return, and a method with a by-reference parameter, because the method cannot become `async`.

The rule stays silent inside a synchronous-only contract. A method that overrides a base member, or implements an interface member, whose owning type declares no `Async` sibling cannot make its body async. This is the same guard E128093 uses. `IPostConfigureOptions<T>.PostConfigure` and `IDisposable.Dispose` are examples. A plain synchronous method still warns, because it can become async.

```csharp
// Before (warns)
var data = httpClient.GetAsync("/api").Result;

// After
var data = await httpClient.GetAsync("/api");
```

```csharp
// Before (warns) inside a plain method
public void Configure()
{
    var data = httpClient.GetAsync("/api").Result;
}

// Stays silent inside a synchronous-only interface implementation
class OptionsConfig : IPostConfigureOptions<MyOptions>
{
    public void PostConfigure(string? name, MyOptions options)
    {
        _ = Task.Run(() => LoadAsync()).GetAwaiter().GetResult();
    }
}
```

### E128009 &mdash; OrderBy + First

Flags `OrderBy(...).First()`, `OrderBy(...).FirstOrDefault()`, and the `OrderByDescending` forms. `MinBy`/`MaxBy` run in O(n) instead of O(n log n). The rule binds both calls to `System.Linq.Enumerable`, so a project extension named `First` or `OrderBy` stays silent. The fix checks empty-sequence behavior: `First()` requires non-nullable value-type elements, while `FirstOrDefault()` requires reference-type or nullable elements. It declines a reference-type or nullable key for every shape, because `MinBy` and `MaxBy` skip a null key while `OrderBy` sorts it first.

```csharp
// Before (warns)
var cheapest = products.OrderBy(p => p.Price).First();

// After
var cheapest = products.MinBy(p => p.Price);
```

### E128010 &mdash; HttpClient response buffering

Flags `HttpClient.GetAsync` and `HttpClient.SendAsync` calls that use an overload without `HttpCompletionOption`.
These overloads buffer the response body before the task completes.
The fix adds `ResponseHeadersRead` if the resulting call binds to a compatible overload.
With `ResponseHeadersRead`, the task can complete before the body arrives. If you need the body, read it before you dispose the response.

```csharp
// Before (warns)
var response = await client.GetAsync("/large-file");

// After
var response = await client.GetAsync("/large-file", HttpCompletionOption.ResponseHeadersRead);
```

### E128015 &mdash; String interpolation over string.Format

Flags `string.Format(...)` calls that can be replaced with string interpolation (`$"..."`). Interpolation is faster (avoids boxing and parsing) and more readable. The provider overload keeps its culture: the fix emits `string.Create(provider, $"...")` so the provider argument survives the rewrite.

```csharp
// Before (warns)
var msg = string.Format("Hello, {0}!", name);

// After
var msg = $"Hello, {name}!";
```

### E128016 &mdash; DateTime.Parse roundtrip

Flags `DateTime.Parse` and `DateTime.ParseExact` calls missing a `DateTimeStyles` parameter. Without `DateTimeStyles.RoundtripKind`, parsing an ISO 8601 UTC string silently converts it to local time.

```csharp
// Before (warns)
var dt = DateTime.Parse(isoString);

// After
var dt = DateTime.Parse(isoString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
```

### E128017 &mdash; Primary constructor backing field

Flags fields that are identity assignments from primary constructor parameters. Use the parameter directly in method bodies instead of creating a redundant backing field.

```csharp
// Before (warns)
public class Service(ILogger logger)
{
    private readonly ILogger _logger = logger;
    public void Run() => _logger.LogInformation("running");
}

// After
public class Service(ILogger logger)
{
    public void Run() => logger.LogInformation("running");
}
```

### E128018 &mdash; ToList in foreach

Flags `ToList()` calls used only as the source of a `foreach` loop. `ToArray()` allocates less memory for read-only iteration.

```csharp
// Before (warns)
foreach (var item in items.ToList()) { }

// After
foreach (var item in items.ToArray()) { }
```

### E128019 &mdash; CancellationToken by `in` reference

Flags `in CancellationToken` parameters. The `in` modifier makes `CancellationToken` a by-ref parameter, which breaks reflection-based frameworks (e.g., Microsoft.Extensions.AI). `CancellationToken` is a small struct &mdash; pass it by value.

```csharp
// Before (warns)
async Task RunAsync(in CancellationToken ct) { }

// After
async Task RunAsync(CancellationToken ct) { }
```

### E128020 &mdash; `in` modifier with mutable structs

Flags `in` on mutable (non-readonly) struct parameters. The compiler creates a hidden defensive copy on every member access, silently changing behavior.

```csharp
// Before (warns)
void Process(in Batch<Activity> batch) { }

// After
void Process(Batch<Activity> batch) { }
```

### E128021 &mdash; `in` modifier with ref structs

Flags `in` on ref struct parameters (`Span<T>`, `ReadOnlySpan<T>`, etc.). Ref structs are already passed by reference &mdash; `in` is redundant and a compile error on extension method `this` parameters. Default severity: **Error**.

```csharp
// Before (error)
void Read(in ReadOnlySpan<byte> buffer) { }

// After
void Read(ReadOnlySpan<byte> buffer) { }
```

### E128023 &mdash; Hardcoded /tmp path

Flags string literals equal to `"/tmp"` or starting with `"/tmp/"` (and Windows equivalents). Use `Path.GetTempPath()` for cross-platform compatibility.

```csharp
// Before (warns)
var path = "/tmp/my-file.txt";

// After
var path = Path.Combine(Path.GetTempPath(), "my-file.txt");
```

The fix rewrites the bare temp root, or a remainder that is exactly one file name. It declines a remainder with more than one segment, because collapsing it would change the directory. It also declines a literal in a context that requires a compile-time constant, such as a `const` declaration, an attribute argument, a default parameter value, or a switch label.

### E128024 &mdash; Non-XML-doc comment above method

Flags `//` comments immediately preceding method or local function declarations. Use `/// <summary>` XML doc comments for documentation, or remove the comment entirely.

```csharp
// Before (warns)
// Does the thing
void DoThing() { }

// After (option 1: XML doc)
/// <summary>Does the thing.</summary>
void DoThing() { }

// After (option 2: remove)
void DoThing() { }
```

The analyzer is `NonXmlDocCommentAnalyzer` in `Style/NonXmlDocCommentAnalyzer.cs`. It skips a member whose leading trivia holds a `#pragma warning disable` directive (a `restore` does not skip), because the comment explains the suppression. The old review notes call this analyzer `XmlDocCommentAnalyzer`, which does not exist.

### E128025 &mdash; Guid.NewGuid() in temp paths

Flags `Guid.NewGuid()` inside string interpolation within `Path.Combine` or `Path.GetTempPath` calls. Use `Path.GetRandomFileName()` instead.

```csharp
// Before (warns)
var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.tmp");

// After
var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
```

### E128026 &mdash; Redundant HashSet in FrozenSet

Flags `new HashSet<T>(...).ToFrozenSet()` &mdash; the intermediate `HashSet` allocation is unnecessary. Pass the collection directly to `ToFrozenSet()`.

```csharp
// Before (warns)
var set = new HashSet<string>(items).ToFrozenSet();

// After
var set = items.ToFrozenSet();
```

### E128027 &mdash; Static readonly frozen collections

Flags `static readonly HashSet<T>` and `static readonly Dictionary<TKey, TValue>` fields initialized at declaration. Frozen collections trade construction time for optimized read access &mdash; ideal for process-lifetime fields. Requires .NET 8+.

```csharp
// Before (warns)
private static readonly HashSet<string> AllowedMethods = new(StringComparer.Ordinal) { "GET", "POST" };

// After
private static readonly FrozenSet<string> AllowedMethods = new HashSet<string>(StringComparer.Ordinal) { "GET", "POST" }.ToFrozenSet();
```

### E128028 &mdash; Task.FromResult wrapping sync I/O

Flags methods that return `Task.FromResult` or `ValueTask.FromResult` while also calling synchronous I/O methods that have async equivalents (e.g., `File.ReadAllText` instead of `File.ReadAllTextAsync`). Does not flag early-return guards, null-object implementations, or methods that already use `await`. The rule stays silent when the target framework has no async member for the pair, for example `File.ReadAllTextAsync` on `netstandard2.0`.

```csharp
// Before (warns)
public Task<string> ReadConfig(string path)
{
    var content = File.ReadAllText(path);
    return Task.FromResult(content);
}

// After
public async Task<string> ReadConfig(string path)
{
    return await File.ReadAllTextAsync(path);
}
```

### E128029 &mdash; Multi-string OR-chain

Flags 3+ `||`-chained string equality tests on the same operand. Replace with `HashSet<string>.Contains()` for cleaner code and O(1) lookup.

```csharp
// Before (warns)
if (method == "GET" || method == "POST" || method == "PUT") { }

// After
private static readonly FrozenSet<string> AllowedMethods = ...;
if (AllowedMethods.Contains(method)) { }
```

A lambda that converts to `Expression<T>` and an `IQueryable` query clause stay silent. Replacing the chain would change the expression tree or the provider translation.

### E128030

### E128030 &mdash; FileSystemInfo reference equality

Flags `==`, `!=`, and `.Equals()` comparisons on `FileInfo` and `DirectoryInfo`. These types do not override `Equals` or `operator==`, so comparisons use reference equality from `System.Object` &mdash; two objects pointing to the same path are never equal. Compare `.FullName` instead. Default severity: **Warning**.

```csharp
// Before (warns)
if (fileA == fileB) { }

// After
if (string.Equals(fileA.FullName, fileB.FullName, StringComparison.Ordinal)) { }
```

### E128031 &mdash; Disposable singleton factory

Flags `AddSingleton` factory registrations that return types implementing `IDisposable`. The DI container does not dispose singletons created via factory delegates &mdash; disposal must be handled manually or the registration restructured.

### E128032 &mdash; Concrete-only DI registration

Flags `AddScoped<ConcreteType>()` / `AddTransient<ConcreteType>()` / `AddSingleton<ConcreteType>()` when the concrete type implements a non-marker interface. Register as that interface to enable testing and substitution. The code fix offers one action per interface, and it writes the type arguments and the qualification, so a generic type converts cleanly.

### E128033 &mdash; Options class with init-only properties

Flags options classes bound via `Bind(...)` or `BindConfiguration(...)` that have `init`-only properties. The analyzer resolves the `OptionsBuilder<T>` receiver type, so the extension-method form and the conditional-access form both report. The rule enforces a convention: options types bound from configuration keep mutable `set` accessors, so post-configure code, tests, and reload handlers can assign properties after construction. The report states the convention and does not claim a binder failure. When the options type is declared in a referenced project, the report sits on the bind call, because a diagnostic location must belong to the analyzed compilation.

### E128034 &mdash; Constructor newing a DI-registered type

Flags constructors that `new` up a type that is registered in the DI container elsewhere. Inject the dependency instead of creating it directly.

### E128035 &mdash; Concrete-type DI dependency

Flags constructor parameters typed as concrete classes (not interfaces) that have no direct DI registration. The dependency should be registered and injected via its interface.

### E128036 &mdash; Task.Run wrapping async lambda

Flags `Task.Run(async () => ...)`. For I/O-bound work, the thread pool hop is unnecessary overhead &mdash; just call the async method directly. `Task.Run` is for CPU-bound work.

### E128037 &mdash; Unbounded Task.WhenAll

Flags `Task.WhenAll(items.Select(async ...))` where the collection is unbounded. This fans out unlimited concurrent operations. Use `Parallel.ForEachAsync` or batch with a `SemaphoreSlim`.

The rule also flags a `Task.Run` call added to a task list inside a loop, then awaited with `Task.WhenAll`. That is the same unbounded fan-out with a different syntax. A `SemaphoreSlim.WaitAsync` throttle in the `Task.Run` lambda clears the report. A `Task.WaitAsync` timeout does not. A loop with a compile-time constant bound clears the report, because its fan-out is bounded.

### E128038 &mdash; Task.WhenAll missing CancellationToken

Flags `Task.WhenAll` async lambdas that capture a `CancellationToken` in scope but don't pass it to the inner async calls. Cancellation won't propagate.

### E128039 &mdash; Catch filter excluding OCE

Flags `catch (Exception ex) when (...)` filters that don't exclude `OperationCanceledException`. Swallowing OCE prevents proper cancellation propagation.

### E128040 &mdash; Concurrency limit must be positive

Flags a negative `SemaphoreSlim` initial count, and a `MaxDegreeOfParallelism` or a `Channel.CreateBounded` capacity of zero or negative. A zero `SemaphoreSlim` initial count is legal and stays silent.

### E128041 &mdash; JsonDocument.RootElement lifetime

Flags `JsonDocument.RootElement` returned or assigned to a field/variable that escapes the `using` scope. After disposal, the `RootElement` points to freed memory.

### E128042 &mdash; ExecuteScalar null guard

Flags `Convert.ToInt32(cmd.ExecuteScalar())` and similar patterns without a null check. `ExecuteScalar` returns `null` when there are no rows, causing an `InvalidCastException`.

### E128043 &mdash; Null-forgiving operator

Flags every use of the null-forgiving operator (`!`). The operator suppresses nullable analysis without ensuring the value is non-null, hiding potential `NullReferenceException`s.

### E128044 &mdash; IAsyncDisposable without IDisposable

Flags types that implement `IAsyncDisposable` but not `IDisposable`. Consumers using synchronous `using` will silently skip disposal. The code fix adds `IDisposable` to the base list, and adds a `Dispose()` stub only when the type does not already declare one.

### E128045 &mdash; Direct System.Console usage

Flags direct use of `System.Console` members. Use `ILogger` for service code or `ITerminalWriter`/`ITerminalPrompt` for CLI code instead. The rule stays silent in top-level statements, in a type named `Program`, and in a type that implements an `ITerminalWriter` or `ITerminalPrompt` interface, whatever namespace declares it, because the entry point and the terminal adapter are the two places that own the process streams. No code fix &mdash; the replacement depends on context.

### E128046 &mdash; Excessive inheritance depth

Flags classes with 3 or more levels of user-defined inheritance (excluding framework base classes). Set `e128_max_inheritance_depth` to change the threshold. Deep hierarchies are fragile and hard to reason about. No code fix.

### E128047 &mdash; Suppression without justification

Flags `#pragma warning disable` directives that don't have an accompanying justification comment on the same or preceding line. Every suppression should explain why.

### E128048 &mdash; Enum if/else-if chain

Flags if/else-if chains comparing the same variable against enum constants. A `switch` statement is more readable and the compiler can warn about missing cases.

### E128049 &mdash; DynamicallyAccessedMembers guard

Flags usage of `[DynamicallyAccessedMembers]` attribute. This attribute opts out of trimming safety. Suppress with a justification comment if required for `HttpClientFactory` or JSON discriminated unions.

### E128050 &mdash; TimeSpan for durations

Flags `int` or `double` parameters/properties with names like `timeout`, `delay`, `interval`, or `duration`. Use `TimeSpan` to avoid unit ambiguity (seconds vs milliseconds). Default severity: **Error**.

### E128051 &mdash; HttpClient missing OCE catch

Flags broad `catch (Exception)` blocks inside async methods that call `HttpClient` without a preceding `catch (OperationCanceledException)`. Swallowing OCE prevents proper timeout/cancellation handling. The code fix inserts a `catch (OperationCanceledException) { throw; }` clause before the broad catch.

### E128052 &mdash; Mutable collection exposure

Flags public/protected members returning mutable concrete collection types (`List<T>`, `Dictionary<TKey, TValue>`, etc.) instead of immutable interfaces (`IReadOnlyList<T>`, `IReadOnlyDictionary<TKey, TValue>`). Default severity: **Info**.

### E128053 &mdash; Collection of file system path strings

Flags `IEnumerable<string>`, `List<string>`, `string[]` etc. parameters and properties with path-like names. Use `IEnumerable<FileInfo>` or `IEnumerable<DirectoryInfo>` instead.

### E128011 &mdash; GeneratedRegex timeout

Flags `[GeneratedRegex]` attributes without `matchTimeoutMilliseconds`. Without a timeout, catastrophic backtracking on malicious input can hang the process indefinitely.

```csharp
// Before (warns)
[GeneratedRegex(@"\d+")]
private static partial Regex DigitsOnly { get; }

// After
[GeneratedRegex(@"\d+", RegexOptions.None, Timeout.Infinite)]
private static partial Regex DigitsOnly { get; }
```

### E128012 &mdash; GeneratedRegex Compiled

Flags `RegexOptions.Compiled` in `[GeneratedRegex]`. The source generator ignores this flag &mdash; it produces compiled code at build time.

```csharp
// Before (warns)
[GeneratedRegex(@"\d+", RegexOptions.Compiled, 1000)]

// After
[GeneratedRegex(@"\d+", RegexOptions.None, 1000)]
```

### E128013 &mdash; Overlapping quantifiers

Flags `[GeneratedRegex]` patterns where `\s*` or `\s+` is adjacent to a quantifier whose character set overlaps (e.g., `.*`, `.+`). This creates quadratic backtracking risk. The rule counts three or more unbounded `.` quantifiers in one sequence. Wildcards in separate lookarounds, separate atomic groups, or separate alternation branches do not add up, and a pattern with `RegexOptions.NonBacktracking` stays silent.

### E128014 &mdash; Nested quantifiers

Flags `[GeneratedRegex]` patterns with nested quantifiers (e.g., `(.+)+`, `(\w+)+`, `(a*)*`) whose first and last consuming atom can match the same text. These cause exponential backtracking on non-matching input. A repeated group whose leading separator atom is a character the trailing atom cannot match stays silent, such as `(?:/[^/]+)+`. A trailing character class is checked by membership, so `(?:/[^\s:"']+)+` still fires: the class matches the `/`. A bounded `{n,m}` outer repeat and an atomic `(?>...)` group also stay silent. An escaped literal is read as an atom, so `(\w+\))+` and a markdown-link group with `\(` and `\)` stay silent. Two character classes are compared by membership, so `([ab]+[cd])+` stays silent. A pattern with `RegexOptions.NonBacktracking` stays silent.

The code fix applies to a single-atom body, such as `(a+)+` or `(a*)*`. A multi-atom body has no language-preserving rewrite that clears the diagnostic, so no fix is offered for that shape.

### E128002 &mdash; string.Empty

Flags empty string literals (`""`). `string.Empty` is clearer and avoids allocation ambiguity.

### E128006: Explicit UTF-8 Encoding

Flags `Encoding.Default` outside `nameof`. On .NET 10 and later, `Encoding.Default` uses UTF-8 without a byte order mark (BOM).
The fix uses `new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)` to keep that behavior explicit.
`Encoding.UTF8` supplies a BOM that writers such as `StreamWriter` can add to the output.

### E128054 &mdash; Temp directory cleanup

Flags classes that call `Path.GetTempPath()` in a field initializer, property initializer, or constructor without implementing `IDisposable`, `IAsyncDisposable`, or xUnit's `IAsyncLifetime`. Temp directories allocated at class level leak without a cleanup interface. The code fix adds `IAsyncLifetime`, and adds `InitializeAsync` or `DisposeAsync` only when the class does not already declare that member.

```csharp
// Before (warns)
public class TestFixture
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "test");
}

// After
public class TestFixture : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "test");
    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
```

### E128063 &mdash; Mid-name underscore in private static member

Flags private/internal static members whose name contains an underscore at index &ge; 2 (e.g., `Nots_supportedExtensions`, `Creates_enrichmentJsonOptions`, `Spectres_terminal`). These are artifacts of IDE1006 batch-rename operations that mangle identifiers by inserting underscores at word boundaries instead of adjusting capitalization. Excludes: leading underscore (`_foo`), Hungarian prefix (`s_foo`, `m_foo`, `t_foo`), const fields, `op_` operator methods, `__` double-underscore patterns, and compiler-generated property accessors. The rule is silent in a test compilation, where test names and static test helpers use underscores by convention.

```csharp
// Before (warns)
private static readonly string[] Nots_supportedExtensions = [];

// After
private static readonly string[] NotsSupportedExtensions = [];
```

### E128062 &mdash; Stale ReferenceAssemblies in tests

Flags `ReferenceAssemblies.Net.Net80` / `Net90` usages and explicit `new ReferenceAssemblies("net8.0", ...)` calls in test code when the configured minimum framework version is higher. Tests that use older reference assemblies may miss API availability issues specific to the production target framework. Consumer support starts at .NET 10, and .NET 8 and .NET 9 are end of life. Configurable via `e128_minimum_framework_version` in `.globalconfig` or a path-scoped `.editorconfig` section (default: 100 for net10.0). The known versions run from `Net60` to `Net110`. The code fix covers the member-access form.

```csharp
// Before (warns — project targets net10.0)
ReferenceAssemblies = ReferenceAssemblies.Net.Net80,

// After
ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
```

### E128064 &mdash; Disk write-then-read round-trip

Flags file-I/O sequences that write to a path and then immediately read the same path back into memory in the same method body. Returning the in-memory source value avoids a needless disk round-trip and the associated race window where another process can modify the file between the write and the read. Covers `File.WriteAllText`/`ReadAllText`, `File.WriteAllBytes`/`ReadAllBytes`, `File.WriteAllLines`/`ReadAllLines`, their `Async` variants, `AppendAllText` and `AppendAllLines`, `File.CreateText`/`AppendText`/`Create`/`OpenWrite`, `StreamWriter`/`StreamReader`, `FileStream` (write intent vs. read intent), `BinaryWriter`/`BinaryReader`, the equivalent `FileInfo` instance methods, and opaque write-to-disk calls (methods whose name contains `ToDisk`, `ToFile`, `SaveTo`, `WriteTo`, or `DownloadTo`) whose result is subsequently passed to `File.Read*`. Cross-kind matches (text write → bytes read, or bytes write → text read) are wrapped by the code fix in `Encoding.UTF8.GetBytes`/`GetString`. Opaque write-to-disk matches fire the diagnostic but offer no code fix (no in-memory source to substitute).

```csharp
// Before (warns)
File.WriteAllText(path, content);
return File.ReadAllText(path);

// After
File.WriteAllText(path, content);
return content;
```

### E128065 &mdash; Bundled pragma warning disable

Flags `#pragma warning disable` directives that list more than one diagnostic ID. Each suppression requires independent justification; bundling multiple IDs on one line hides weak reasoning and makes suppression audits harder. Split into one pragma per ID so each can carry its own justification comment. Companion to E128055.

```csharp
// Before (warns)
#pragma warning disable CS8600, CS8602

// After
#pragma warning disable CS8600
#pragma warning disable CS8602
```

### E128055 &mdash; Unbalanced pragma warning disable

Flags `#pragma warning disable` directives that are never matched by a corresponding `#pragma warning restore` in the same file. An unbalanced disable suppresses diagnostics for the rest of the file, silently hiding real issues.

```csharp
// Before (warns — no restore)
#pragma warning disable CS8600

// After
#pragma warning disable CS8600
string? value = GetValue();
#pragma warning restore CS8600
```

### E128056 &mdash; File existence check TOCTOU race condition

Flags file-read calls (e.g., `File.ReadAllText`, `File.OpenRead`, `File.OpenText`) that follow a `FileInfo.Exists` property check or a `File.Exists(path)` call without a `try/catch` guard. Another process may delete the file between the check and the read, causing an unhandled `IOException`.

The rule compares the guarded value by symbol. It reports a read only when the checked value names the same storage location. A call argument such as `Path.Combine(dir, name)` names no storage location, so it is not matched.

```csharp
// Before (warns)
if (file.Exists)
    content = File.ReadAllText(file.FullName);  // race window

// After
try
{
    content = File.ReadAllText(file.FullName);
}
catch (IOException) { }
```

Catch `IOException`, not `FileNotFoundException`. An absent parent directory raises
`DirectoryNotFoundException`, which `FileNotFoundException` does not cover.

```csharp
// Wrong: misses the absent-directory case
try { content = File.ReadAllText(path); } catch (FileNotFoundException) { }

// Right: both types derive from IOException
try { content = File.ReadAllText(path); } catch (IOException) { }
```

### E128057 &mdash; Unprotected cleanup in finally block

Flags cleanup calls (`File.Delete`, `Directory.Delete`, `Dispose`, etc.) in `finally` blocks that are not wrapped in their own `try/catch`. An exception thrown during cleanup will replace the original exception, making the root cause invisible.

```csharp
// Before (warns)
finally
{
    File.Delete(tempPath);  // exception here swallows the original
}

// After
finally
{
    try { File.Delete(tempPath); } catch (IOException) { }
}
```

### E128058 &mdash; Return List&lt;T&gt; via .AsReadOnly()

Flags methods that return a `List<T>` field directly when the declared return type is `IReadOnlyList<T>` or `IReadOnlyCollection<T>`. It also covers a `Task<T>` or `ValueTask<T>` return that carries the interface. Callers can cast back to `List<T>` and mutate the internal list. Use `.AsReadOnly()` to return a true read-only wrapper.

```csharp
// Before (warns)
public IReadOnlyList<string> Items => _items;

// After
public IReadOnlyList<string> Items => _items.AsReadOnly();
```

### E128059 &mdash; Unused interface method parameter

Flags interface method implementations where a parameter declared in the interface contract is never referenced in the implementation body. The interface promises callers that the parameter affects behavior; ignoring it silently violates that contract.

```csharp
// Before (error)
public string Format(string input, IFormatProvider? provider) =>
    input.ToUpperInvariant();  // provider is ignored

// After — rename unused parameter to _ to signal intent
public string Format(string input, IFormatProvider? _) =>
    input.ToUpperInvariant();
```

### E128060 &mdash; Return Dictionary&lt;K,V&gt; via .AsReadOnly()

Flags methods and properties that return a `Dictionary<K,V>` field directly when the declared return type is `IReadOnlyDictionary<K,V>`, including a `Task<T>` or `ValueTask<T>` return that carries the interface. Callers can cast back to `Dictionary<K,V>` and mutate the internal collection. Use `.AsReadOnly()` (requires .NET 9+) or wrap in `ReadOnlyDictionary<K,V>`.

```csharp
// Before (warns)
public IReadOnlyDictionary<string, int> Counts => _counts;

// After
public IReadOnlyDictionary<string, int> Counts => _counts.AsReadOnly();
```

### E128061 &mdash; Static readonly array should be immutable

Flags `private static readonly T[]` and `internal static readonly T[]` fields. Arrays are reference types &mdash; `readonly` prevents reassignment but callers can still mutate contents via the indexer.

An initializer of constant `byte` values becomes a `ReadOnlySpan<byte>` property. The compiler stores those bytes as read-only data, so the property allocates nothing and copies nothing. Every other element type becomes `ImmutableArray<T>`.

```csharp
// Before (warns)
private static readonly string[] Names = ["a", "b"];
private static readonly byte[] Magic = [0x50, 0x4B, 0x03, 0x04];

// After
private static readonly ImmutableArray<string> Names = ["a", "b"];
private static ReadOnlySpan<byte> Magic => [0x50, 0x4B, 0x03, 0x04];
```

### E128066 &mdash; Linear lookup in loop (O(n²))

Flags linear-time methods (`.Contains`, `.Any`, `.IndexOf`, `.Remove`, `.Exists`, `.Find`, `.FindAll`, `.FindIndex`) called on list/array/`IEnumerable<T>` types inside loops or LINQ lambdas. Also detects `.Where(...).Count()` chains. Excludes O(1) types (`HashSet<T>`, `Dictionary<K,V>`, `FrozenSet<T>`, etc.), an `IQueryable<T>` receiver that E128180 owns, a `Skip` view receiver, and constant-bound `for` loops. A `Skip` view enumerates the collection only up to the skip count plus the early exit, so a call on it is not a linear scan per iteration.

```csharp
// Before (warns)
foreach (var item in items)
    if (lookup.Contains(item)) { }

// After
var lookupSet = lookup.ToHashSet();
foreach (var item in items)
    if (lookupSet.Contains(item)) { }
```

Code fix converts receiver to `HashSet<T>` via `.ToHashSet()` (offered for `.Contains` and `.Any` only).

### E128067 &mdash; String concatenation in loop

Flags `string +=` inside loops. Each iteration allocates a new string, creating O(n²) total allocations. Use `StringBuilder` instead.

```csharp
// Before (warns)
foreach (var line in lines)
    result += line;

// After
var sb = new StringBuilder();
foreach (var line in lines)
    sb.Append(line);
var result = sb.ToString();
```

### E128068 &mdash; Sort operation inside loop

Flags `.Sort()` (`List<T>`, `Array`), `.OrderBy()`, `.OrderByDescending()`, `.ThenBy()`, `.ThenByDescending()` (`System.Linq.Enumerable`) inside loops. Sorting per iteration is O(n² log n) overall. Sort once before the loop or use a sorted collection.

```csharp
// Before (warns)
foreach (var batch in batches)
    items.Sort();

// After
items.Sort();
foreach (var batch in batches) { }
```

The code fix moves the sort statement before the loop. It applies to a statement-position `Sort()` on a `List<T>` or array. The receiver and every sort argument must stay invariant across iterations. The loop body must never mutate the receiver, call a method on it, pass it as an argument, or alias it. The fix declines a LINQ sort, a sort inside an `if`, an unbraced loop body, and a receiver or argument that reads the loop variable.

### E128069 &mdash; List.Insert(0, ...) in loop

Flags `list.Insert(0, ...)` inside loops. Each insert at index 0 shifts all existing elements, making the loop O(n²). Use `LinkedList<T>.AddFirst` or collect and reverse.

```csharp
// Before (warns)
foreach (var item in source)
    result.Insert(0, item);

// After
var result = source.Reverse().ToList();
```

### E128070 &mdash; Pool Rent() capacity guard

Flags `Rent(arg)` calls on pool types (`ArrayPool<T>`, `StringBuilderPool`, or any type with "Pool" in the name) where the capacity argument is not bounded. Passing `int.MaxValue` or an unbounded variable causes an OOM crash. Guard with `Math.Min(value, cap)`. A capped array can be shorter than the requested length, so check the code that reads `buffer.Length` or relies on the requested size. The fix wraps the argument in `Math.Min` only when the code never uses the rented array. The cap comes from the `e128_pool_rent_max_capacity` option, which defaults to 1,048,576.

```csharp
// Before (warns)
var buf = ArrayPool<char>.Shared.Rent(length);

// After
var buf = ArrayPool<char>.Shared.Rent(Math.Min(length, maxCapacity));
```

### E128071 &mdash; Approved cryptographic algorithm

Flags algorithms that cryptography policy blocks: `MD5`, `SHA1`, `RIPEMD160`, `DES`, `RC2`, `TripleDES`, the MAC types built on them, `ChaCha20Poly1305` and `PasswordDeriveBytes`. It covers constructors, static `Create` and `HashData` members, method groups, legacy factories that select a weak algorithm by default, and any cryptography API that takes a blocked `HashAlgorithmName`.

It also flags a constant blocked XML-DSig or XML-Enc URI, `CmsSigner.DigestAlgorithm` set to a blocked object identifier, `PbeEncryptionAlgorithm.TripleDes3KeyPkcs12`, `RSAEncryptionPadding.Pkcs1` on an RSA encryption call, the PKCS#1 key exchange formatters, and DSA signature generation. DSA verification stays allowed.

```csharp
// Before (warns)
using var md5 = MD5.Create();
using var hmac = new HMACSHA1(key);
var cipher = rsa.Encrypt(data, RSAEncryptionPadding.Pkcs1);

// After
using var sha256 = SHA256.Create();
using var hmac = new HMACSHA256(key);
var cipher = rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256);
```

### E128072 &mdash; SHA256.Create() obsolete pattern (Info)

Flags `SHA256.Create()` followed by `.ComputeHash()`. The static `SHA256.HashData()` method introduced in .NET 5 performs the same operation without allocating a disposable object.

```csharp
// Before (info)
using var sha = SHA256.Create();
var hash = sha.ComputeHash(data);

// After
var hash = SHA256.HashData(data);
```

### E128073 &mdash; Missing [Trait("Category", ...)]

Flags xUnit test methods that are missing a `[Trait("Category", "...")]` attribute. The test runner uses category traits to filter CI, Podman, and Manual test runs; methods without a category are silently excluded from all filtered runs.

```csharp
// Before (warns)
[Fact]
public async Task MyTest() { }

// After
[Fact]
[Trait("Category", "CI")]
public async Task MyTest() { }
```

### E128074 &mdash; Readonly struct property should use init accessor

Flags properties in `readonly struct` types that use a private setter instead of an `init` accessor. Properties with private setters in readonly structs allow mutation at construction time but do not communicate immutability to callers. Use `init` to make the intent explicit and enforce immutability post-construction.

```csharp
// Before (warns)
public readonly struct Point
{
    public int X { get; private set; }
}

// After
public readonly struct Point
{
    public int X { get; init; }
}
```

### E128075 &mdash; Random in crypto context

Flags `System.Random`, and a class derived from it, in two cases. First, a random value flows into a variable, field, property or buffer with a security-sensitive name such as `token`, `salt`, `sessionId` or `key`. Second, a new instance or `Random.Shared` appears in a file that references a type from `System.Security.Cryptography` or `Microsoft.AspNetCore.Cryptography`. A file also counts as a cryptography file when it names a member of a cryptography type. `System.Random` is not cryptographically secure. Use `RandomNumberGenerator` instead.

The check is a heuristic. It judges only the receiving name, and the file check reports every `Random` creation in a cryptography file. A sensitive name matches as a whole word, so `secretKey` reports and `secretary` does not. The name set also comes from the referenced assemblies.

The code fix replaces `Random.Shared.Next` with `RandomNumberGenerator.GetInt32`. `Next()` becomes `GetInt32(int.MaxValue)`. The fix declines a variable bound, an empty range and `NextDouble`.

```csharp
// Before (warns)
var token = Random.Shared.Next(100000, 999999).ToString();

// After
var token = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
```

### E128091 &mdash; ProcessStartInfo.Arguments built string

Flags a `ProcessStartInfo` object initializer where `Arguments` is assigned a non-empty string (literal, interpolated, identifier, or otherwise) and `ArgumentList` isn't populated in the same initializer. A hand-built `Arguments` string needs its own shell-style quoting/escaping; `ArgumentList` passes each argument through untouched, avoiding injection risk from unescaped or mis-escaped values.

A fix is offered only when the assigned expression is a plain string literal or a single interpolated string with a whitespace/quote-splittable shape — arbitrary concatenation, method calls, and identifiers still get the diagnostic but no automatic fix.

```csharp
// Before (warns)
var startInfo = new ProcessStartInfo
{
    FileName = "tool",
    Arguments = $"-x \"{value}\""
};

// After
var startInfo = new ProcessStartInfo
{
    FileName = "tool",
    ArgumentList = { "-x", value }
};
```

### E128083 &mdash; ImmutableArray.Create with ToArray copies the array

Flags `ImmutableArray.Create(x.ToArray())` and `ImmutableArray.CreateRange(x.ToArray())`. Both patterns copy the array unnecessarily. `ImmutableCollectionsMarshal.AsImmutableArray` wraps an existing array in zero copies. The rule fires only when `ToArray` comes from an allowlisted BCL type (`Enumerable`, `List<T>`, `HashSet<T>`, `Queue<T>`, `Stack<T>`).  A user-defined `ToArray` may return a shared array. The code fix registers only when `ImmutableCollectionsMarshal` resolves in the compilation.

```csharp
// Before (warns)
var result = ImmutableArray.Create(items.ToArray());

// After
var result = ImmutableCollectionsMarshal.AsImmutableArray(items.ToArray());
```

### E128084 &mdash; List copies, indexer loops, and value-type foreach

Flags three `List<T>` shapes.

Flags `list.GetRange(start, count)`. `GetRange` allocates an intermediate `List<T>`. Use `CollectionsMarshal.AsSpan(list).Slice(start, count).ToArray()` to copy directly from the internal array without the intermediate allocation. The rule fires only when flow analysis proves the receiver non-null, because `AsSpan(null)` returns an empty span where `GetRange` throws. A bad range throws `ArgumentOutOfRangeException` from `Slice`.

Flags `for (int i = 0; i < list.Count; i++)` when the body only reads `list[i]`. The indexer repeats the bounds check on every element. The rule stays silent when the loop calls any other member on the list, writes through the indexer, or uses the loop variable for another purpose. The loop-variable rewrite enumerates `CollectionsMarshal.AsSpan(list)`, which keeps the old buffer after a resize. The rule therefore stays silent when the body can run other code that may resize the list: a direct mutation, an `await` or `yield`, a delegate call, a call into source code or to an overridable member, or a property accessor with a body. A body that calls only non-overridable framework members and reads auto-properties still reports.

Flags `foreach` over a `List<T>` with a value-type element when the body only reads the list through the element. A `foreach` copies value-type elements through the enumerator. The rule stays silent when the body reads or mutates the list or can run other code that may resize it. The fix rewrites the loop source to `CollectionsMarshal.AsSpan(list)` and adds `System.Runtime.InteropServices` when `CollectionsMarshal` is not in scope.

```csharp
// Before (warns)
var slice = list.GetRange(2, 5);

for (int i = 0; i < list.Count; i++)
{
    total += list[i].Length;
}

// After
var slice = CollectionsMarshal.AsSpan(list).Slice(2, 5).ToArray();

foreach (var item in CollectionsMarshal.AsSpan(list))
{
    total += item.Length;
}
```

### E128085 &mdash; SelectMany.ToList creates LINQ iterator allocations

Flags `.SelectMany(lambda).ToList()`. This pattern creates intermediate LINQ iterator allocations and grows the result list without known capacity. A `foreach` loop with `AddRange` avoids both.

```csharp
// Before (warns)
var result = groups.SelectMany(g => g.Items).ToList();

// After
var result = new List<Item>();
foreach (var g in groups)
    result.AddRange(g.Items);
```

### E128086 &mdash; ArrayPool buffer without SqliteParameter.Size

Flags `ArrayPool<byte>.Shared.Rent()` buffers passed as `SqliteParameter` values without an explicit `.Size` assignment. `Rent()` returns a buffer with `Length >= requested`, so without `.Size` SQLite reads the full oversized buffer, writing garbage bytes into the BLOB column.

```csharp
// Before (warns)
var buf = ArrayPool<byte>.Shared.Rent(dataLength);
// ... fill buf[0..dataLength]
cmd.Parameters.AddWithValue("@data", buf);  // reads full oversized buffer

// After
var buf = ArrayPool<byte>.Shared.Rent(dataLength);
// ... fill buf[0..dataLength]
var param = new SqliteParameter("@data", buf) { Size = dataLength };
cmd.Parameters.Add(param);
```

The code fix sets `Size` to the length passed to `Rent` when that length is a literal or a plain identifier. It offers no fix when the code does not show the length.

### E128087 &mdash; Static numeric field should not be incremented with ++/--

Flags `static` numeric fields mutated with `++`, `--`, `+=`, or `-=`. These operations are not atomic — concurrent invocations produce data races, and the accumulated value leaks across call contexts. Use `Interlocked.Increment`/`Decrement`/`Add` for int/long fields, or remove the `static` keyword.

```csharp
// Before (warns)
private static int _count;
void Track() => _count++;

// After — atomic
private static int _count;
void Track() => Interlocked.Increment(ref _count);
```

### E128089 &mdash; Bare .Parse() without TryParse

Flags `.Parse(...)` calls on types that also expose a static `TryParse` method (e.g., `int`, `double`, `DateTime`, `Guid`, `Enum`). `Parse` throws `FormatException` on invalid input; `TryParse` lets callers handle failure without exceptions. No code fix &mdash; the failure-handling branch is context-specific.

```csharp
// Before (warns)
var value = int.Parse(input);

// After
if (!int.TryParse(input, out var value)) { /* handle invalid input */ }
```

### E128090 &mdash; Reflection in test methods (Info)

Flags `GetMethod`, `GetProperty`, and `GetField` reflection calls inside test methods when a `BindingFlags` argument includes `NonPublic`, plus any use of the `BindingFlags` type. A type that derives from `System.Type`, such as `TypeBuilder`, counts as a reflection call. A public-only reflection call stays silent, because it reaches no private implementation detail. The rule reports a reflection call once, so the `BindingFlags` value inside its arguments adds no second diagnostic. Default severity: **Info**. No code fix.

```csharp
// Before (info)
var m = typeof(Service).GetMethod("Compute", BindingFlags.NonPublic | BindingFlags.Instance);

// After — exercise the public surface
var result = new Service().Run();
```

### E128092 &mdash; Sync File I/O with an async sibling

Flags a synchronous `System.IO.File.*` call (`ReadAllText`, `WriteAllBytes`, etc.) that has an `Async` sibling, when the containing method/local function/lambda is not already `async`. CA1849/VSTHRD103 only fire inside an already-async method; this rule also catches the fully-synchronous case, where those analyzers give no signal at all.

```csharp
// Before (warns)
void Save(string path, string text)
{
    File.WriteAllText(path, text);
}

// After
async Task Save(string path, string text)
{
    await File.WriteAllTextAsync(path, text);
}
```

### E128102 &mdash; Use `SearchValues<char>` for `IndexOfAny` scans

Flags `string.IndexOfAny` and `string.LastIndexOfAny`. These scan char by char without SIMD. Use a cached `SearchValues<char>` with the span `IndexOfAny` overload, which scans 16 to 32 bytes per instruction on AVX2, AVX-512, and ARM Neon.

```csharp
// Before (warns)
var i = path.IndexOfAny(new[] { '/', '\\' });

// After
private static readonly SearchValues<char> PathChars = SearchValues.Create("/\\");

var i = path.AsSpan().IndexOfAny(PathChars);
```

The code fix hoists a `SearchValues<char>` field into the containing type and rewrites the call to the span overload. The span overload keeps the int index semantics. It offers no fix when the argument is not a char array with literal elements.

### E128093 &mdash; Sync DbConnection/DbCommand call with an async sibling

Flags a synchronous `DbConnection`/`DbCommand` call (`Open`, `ExecuteReader`, `ExecuteNonQuery`, `ExecuteScalar`, etc.) that has an `Async` sibling, when the containing method is not already `async`. Resolves the sibling through the base-type chain, so it also fires on provider subclasses that override the sync method but inherit the async one unchanged (e.g. `Microsoft.Data.Sqlite`'s `SqliteConnection`/`SqliteCommand`). The rule stays silent when the containing method overrides a base member, or implements an interface member, whose type declares no `Async` sibling. A synchronous-only contract such as `BaseExporter<T>.Export` or `IDisposable.Dispose` has no async remedy.

```csharp
// Before (warns)
void Insert(SqliteConnection connection, FileInsertData data)
{
    using var command = connection.CreateCommand();
    command.ExecuteNonQuery();
}

// After
async Task Insert(SqliteConnection connection, FileInsertData data)
{
    using var command = connection.CreateCommand();
    await command.ExecuteNonQueryAsync();
}
```

### E128109 &mdash; stackalloc safety

Flags `stackalloc` inside a loop, with a size above 1024 bytes, or with a length that has no guard,
or that is assigned to a pointer instead of `Span<T>`.
Stack space is not reclaimed until the method returns.
A conditional expression or an `if` statement counts as a guard only when its condition caps the whole length
expression at 1024 bytes or less. `Math.Min` counts only when one argument is a constant at or under the cap.
`Math.Clamp` counts when its upper bound is constant at or under the cap. Equality bounds such as `length == 1024` also count.
The size of an enum, a pointer, `nint`, `nuint`, and a struct made of known fields counts at its real width.
The code fix assigns the buffer to `Span<T>` when the pointer is only indexed.
The 1024-byte cap counts one frame only. Lower the cap in a method that recurses, because every frame keeps its own buffer.

```csharp
// Before (warns)
Span<byte> buffer = stackalloc byte[length];

// After
Span<byte> buffer = length <= 256 ? stackalloc byte[length] : new byte[length];
```

### E128110 &mdash; Zero a pooled buffer before Return

Flags `ArrayPool<T>.Return(buffer)` unless `CryptographicOperations.ZeroMemory` first clears the whole
rented array. The clear must be a direct statement earlier in the same `finally` block, or the statement
immediately before `Return` in an `if` block. Use `finally` only when every consumer has finished. When
work can still use the buffer after a failure, return it only on the guarded completion path. A slice
such as `buffer.AsSpan(0, used)` does not satisfy the rule. `Return(buffer, clearArray: true)` does not
satisfy it either. The rule covers `ArrayPool<T>` only. `MemoryPool<T>` is not checked. The fix inserts
a whole-array clear before the flagged `Return` inside its `finally` block. It uses
`MemoryMarshal.AsBytes` for an unmanaged element type other than `byte`. It offers no fix for an element
type that holds references, a buffer expression other than a name, or a `Return` outside `finally`.

```csharp
// Before (warns)
ArrayPool<byte>.Shared.Return(buffer);

// After
try { /* use buffer */ }
finally
{
    CryptographicOperations.ZeroMemory(buffer);
    ArrayPool<byte>.Shared.Return(buffer);
}
```

### E128111 &mdash; Pooled buffer used after Return

Flags a read or write of a rented buffer in a statement that follows `ArrayPool<T>.Return(buffer)`.
After `Return` the pool may give the array to another caller. Return from a `finally` block only when
no other thread or pending async operation still uses the buffer. A reassignment of the buffer stops the
scan. No code fix.

### E128107 and E128108 &mdash; Low-value test conditions

Flags an xUnit `[Fact]` or `[Theory]` method whose shape locks an implementation detail in place.
Such a test fails on every honest refactor. One condition reports E128107 at info. Two or more
report E128108 at warning. Tune the severity with `dotnet_diagnostic.E128107.severity`
or `dotnet_diagnostic.E128108.severity`. This repo keeps both at suggestion, so the code fix
never auto-applies. The code fix deletes the whole test method and the blank line the deletion
leaves behind. A fix-all deletes every reported method in one pass.

The conditions:

- `BareSize`: three statements, one assertion, and no production call
- `NameMirror`: the test name repeats the called method name and almost nothing else
- `NoAssertion`: the body calls production code and asserts nothing
- `SingleRowTheory`: a `[Theory]` with one `[InlineData]` row
- `LiteralEcho`: the assertion compares a literal with a call whose arguments are all literals
- `ExceptionMessageLock`: the assertion pins an exception message string
- `MockVerifyOnly`: the only assertion is a `Verify` call with a lambda
- `LogAssert`: the only assertion is a `Verify` call on a logger
- `ConstructorPassthrough`: the assertion reads a member back off an object built from the same literal
- `SelfFulfillingExpected`: the expected value and the actual value come from the same receiver
- `MagicConstantEcho`: the expected literal also appears as a returned value in the production body
- `OrderLock`: `Assert.Equal` pins the order of an unordered set or dictionary result. A sorted
  set or sorted dictionary keeps its defined order and stays silent.
- `DuplicateCoverage`: another test in the same class calls the same method with the same literal arguments

E128107 and E128108 share the conditions, so the `MagicConstantEcho` narrowing applies to both rules.
A literal that the production method returns from a branch, loop, or filter selected by its own parameter does not count.
A literal returned with no condition, or behind a condition on other state, still counts.
A condition mentions a parameter only when it reads the parameter by its simple name.
A member that has the same name as a parameter, such as `other.count`, does not count.
A lambda parameter that has the same name does not count either.

The code fix deletes the test method, so an unattended `dotnet format` run must not remove a test
without review.

### E128112: Do not reinterpret one type as another with Unsafe.As

Flags `Unsafe.As<TFrom, TTo>(ref value)` in two cases. The first is a source or target that is a reference type,
or a type parameter that is not `unmanaged`. The second is two fixed-size value types of the same size.
`Unsafe.BitCast` checks the size and rejects a reference type.
The rule stays silent for two value types of different sizes when the result is used as a reference
(assigned to, passed by `ref`, or bound to a `ref` local).
The rule also stays silent when the target has no `Unsafe.BitCast` (before .NET 8).
The code fix rewrites the call to `Unsafe.BitCast<TFrom, TTo>(value)` only when both types are unmanaged.

```csharp
// Before (warns)
int bits = Unsafe.As<float, int>(ref value);

// After
int bits = Unsafe.BitCast<float, int>(value);
```

### E128113: Use the unaligned Unsafe read and write methods

Flags `Unsafe.Read<T>` and `Unsafe.Write<T>`.
The plain overloads assume an aligned address. A misaligned address faults or tears the value.
The code fix renames the call to `Unsafe.ReadUnaligned` or `Unsafe.WriteUnaligned`.

### E128114: Index the array instead of bypassing its bounds check

Flags `Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), index)` on a single-dimension array.
The pattern removes the bounds check, and the JIT already elides the check in a simple loop.
The code fix rewrites the call to `array[index]` and adds parentheses where the array expression needs them.

### E128115: Do not reinterpret between bool and int

Flags `Unsafe.As<bool, int>` and `Unsafe.As<int, bool>` when the result is not used as a reference.
A `bool` occupies one byte and an `int` occupies four bytes. The reinterpretation reads adjacent memory.
The code fix rewrites the call to a comparison or a ternary.
The fix normalizes the value, so any nonzero `int` becomes `true`.

### E128116: Do not use MethodImplOptions.AggressiveOptimization

Flags `[MethodImpl(MethodImplOptions.AggressiveOptimization)]`.
The flag disables tiered compilation for the method.
The code fix removes the flag and keeps the other flags.
When `AggressiveOptimization` is the only flag, the fix removes the attribute and keeps the doc comment.

### E128117: Use LibraryImport instead of DllImport

Flags every `[DllImport]` on a method when the target defines `LibraryImportAttribute`.
`LibraryImport` generates the marshalling code at compile time.
The code fix applies only when every parameter and the return type are blittable, `AllowUnsafeBlocks` is on,
and the attribute uses only `EntryPoint` and `SetLastError`.
The fix renames the attribute, drops `extern`, and makes the method and the containing types `partial`.

### E128118: Do not reinterpret bytes as a non-blittable type

Flags `MemoryMarshal.Read<T>` and `MemoryMarshal.Cast<TFrom, TTo>` when the interpreted type is not blittable.
A type is not blittable when it holds a reference, or when it is or contains a `bool` or a `decimal`.
The code fix applies only to `MemoryMarshal.Read<bool>(source)`. It rewrites the call to `(source[0] != 0)`.

### E128119: Use an inline array instead of a fixed-size buffer

Flags a field declared with `fixed`, including a declaration with several buffers or a constant size, when the target defines `InlineArrayAttribute` and the language version is C# 12 or later.
A fixed-size buffer has no bounds checks and no default zeroing.
The code fix applies only to a single-declarator field that nothing references.
It replaces the field with a nested `[InlineArray]` struct named `{Field}Buffer`.
The nested struct takes the accessibility of the field.

### E128120: Do not skip local initialization without a measured reason

Flags `Unsafe.SkipInit(out local)`.
The local keeps whatever the stack holds. The rule accepts the call only after a benchmark shows a win.
The code fix replaces the call with `T name = default;`, or with `name = default;` for an existing local.

### E128121: Use SequenceEqual instead of an element-by-element loop

Flags a `for` loop that compares two arrays element by element and returns `false` on the first mismatch.
The rule applies only when these conditions hold:

- An earlier `if` returns `false` when the two `Length` values differ.
- The loop bound is the `Length` of one of the two arrays.
- The element type is an integral type, `bool`, `char`, or an enum. A floating-point type is excluded because `NaN` compares differently.
- The comparison `if` has no `else` branch. An `else` branch carries side effects that the rewrite would delete.

The code fix rewrites the loop to `return left.AsSpan().SequenceEqual(right);`.

### E128122: Guard an expensive log argument with IsEnabled

Flags `Log*` calls where an argument is a non-constant interpolated string or a non-constant string concatenation.
The rule stays silent when an `IsEnabled` check for the same logger and level wraps the call or returns early.
The check can sit in a local variable, or in a helper method or property that returns it.
The message is built before the level check.
The code fix wraps the statement in `if (logger.IsEnabled(LogLevel.X))`.
The fix applies only to a statement in a block, and only when the logger expression contains no call.

### E128123: Use GeneratedRegex for a constant pattern

Flags a `static readonly Regex` field built from a string literal when the target defines `GeneratedRegexAttribute`
and the language version is C# 13 or later.
`[GeneratedRegex]` builds the matcher at compile time and keeps the pattern in source.
The code fix applies only when the arguments are constants and the options are a plain list of flags.
It replaces the field with a partial property and makes every containing type `partial`.
The fix adds `matchTimeoutMilliseconds: Timeout.Infinite`, which keeps the original behavior and satisfies E128011. It drops `RegexOptions.Compiled`.

### E128124: Cache SearchValues in a static readonly field

Flags `SearchValues.Create` outside a static readonly field or a static property initializer.
The rule applies only when every argument is a constant or a static readonly value.
The call builds an immutable table on every call.
The code fix hoists the call into a private static readonly field named after the method, for example `_containsDelimiterSearchValues`.

### E128125: Pin the object explicitly with fixed

Flags `Unsafe.AsPointer(ref value)` outside a `fixed` statement.
The rule stays silent for a plain local or a by-value parameter only when the pointer does not escape.
A pointer escapes when the method returns it, or when an assignment stores it into a field, a property,
or an element.
The call takes no pin, so the GC can move a heap object while the pointer is live.
No code fix. Use a `fixed` block around the pointer.

### E128126: Do not write to a string through a fixed pointer

Flags a `fixed (char* p = text)` block when the body writes through `p`.
A write is an assignment, an increment, or a `ref` or `out` argument on `p[i]`, `*p`, or `*(p + n)`.
A read-only pin is silent. A copy of the pointer in another variable is not followed.
A string is immutable, and the runtime shares interned strings between callers.
No code fix. Build a new string instead.

### E128127: Do not create a null managed reference

Flags `Unsafe.NullRef<T>()` and `Unsafe.AsRef<T>` on a null pointer.
The rule stays silent when a `ref` return gives `NullRef` back as a "not found" sentinel.
A null byref has no valid referent, and any read or write through it corrupts memory.
No code fix. Use a null object, an empty span, or a nullable value instead.

### E128128: Keep the delegate alive while native code holds its function pointer

Flags `Marshal.GetFunctionPointerForDelegate` when the delegate is a temporary (`new`, a lambda, or a method group),
or when it is a local or a parameter that nothing stores in a field, property or element, and nothing passes
to `GC.KeepAlive`, `GCHandle.Alloc`, or a collection method such as `Add`, `TryAdd`, `Push`, `Enqueue`, or `Insert`.
A plain call that does not root the delegate no longer counts.
The call does not root the delegate, so the GC can collect it while native code holds the pointer.
No code fix. Keep the delegate in a field or a `GCHandle` for the lifetime of the pointer.

### E128129: Do not move a type that holds references through Unsafe

Flags `Unsafe.Copy`, `Unsafe.Write`, and `Unsafe.WriteUnaligned` where the moved type holds a reference.
It also flags `Unsafe.CopyBlock`, `CopyBlockUnaligned`, `InitBlock`, and `InitBlockUnaligned` when an argument
is a pointer to a type that holds a reference.
The move bypasses the write barrier, so a reference can miss a GC update.
A `void*` argument and an unmanaged type are silent.
No code fix. The right replacement depends on whether the caller needs a deep or a shallow copy.

### E128131: Parse UTF-8 bytes without a decoded string

Flags `Encoding.UTF8.GetString(...)` passed to a `Parse` or `TryParse` call. The decode allocates a string that the parse then reads through a span. The span overload reads the bytes directly. The parse type must come from a framework assembly and must not be a static interface member, because the implementation that runs then belongs to the caller's type.

The fix replaces the decoded argument with the byte argument. When the method needs an `IFormatProvider`, the fix appends `CultureInfo.CurrentCulture`.

```csharp
// Before
int value = int.Parse(Encoding.UTF8.GetString(bytes));

// After
int value = int.Parse(bytes, CultureInfo.CurrentCulture);
```

### E128132: Do not use a culture-aware comparer for a collection key

Flags `StringComparer.CurrentCulture`, `CurrentCultureIgnoreCase`, `InvariantCulture`, and `InvariantCultureIgnoreCase` in the constructor of `Dictionary<TKey, TValue>`, `ConcurrentDictionary<TKey, TValue>`, `SortedDictionary<TKey, TValue>`, `HashSet<T>`, or `SortedSet<T>`. A culture-aware comparer holds a `CompareInfo` reference and compares code points with culture rules.

The fix replaces the comparer with `Ordinal` or `OrdinalIgnoreCase`.

### E128133: Use an alternate lookup instead of a temporary string key

Flags a lookup key of the form `new string(span)` on a string-keyed `Dictionary<TKey, TValue>`, `ConcurrentDictionary<TKey, TValue>`, or `HashSet<T>`. The construction allocates a string on every lookup.

The fix uses `GetAlternateLookup<ReadOnlySpan<char>>()`, which compares the span in place. The analyzer reports only when the comparer is default or ordinal. The rule does not report on culture-aware comparers. The analyzer stays silent when the compilation has no `IAlternateEqualityComparer<TAlternate, T>` type, as on a .NET 8 target, because `GetAlternateLookup` starts in .NET 9.

The receiver must be a readonly field without constructor writes, or an unchanged local. A local is unchanged when no assignment, deconstruction, `ref` or `out` argument, writable `ref` alias, or address escape writes to it. A collection expression with a `with(...)` element must pass one ordinal comparer.

The code fix does not offer Fix All. One file can mix comparer kinds.

### E128134: Use `BitOperations.PopCount` instead of a shift loop

Flags a `while (value != 0)` loop whose body is exactly `count += value & 1;` and `value >>= 1;`. The loop counts one bit per iteration. `BitOperations.PopCount` compiles to one hardware instruction.

The fix replaces the loop with `count += BitOperations.PopCount(value);` and casts a signed value to its unsigned width.

The analyzer skips a loop whose counter is unsigned (`uint` or `ulong`) by design. The counter must be `int` or `long`. The test `Silent_WhenTheCountIsUnsigned` pins this behavior.

### E128135: Use `TensorPrimitives` instead of a reduction loop

Flags a `foreach` loop that reduces a `float` or `double` source one element at a time. The source is an array, `Span<T>`, or `ReadOnlySpan<T>`.

A sum loop adds the element. A maximum loop reads `if (value > max) { max = value; }`. A minimum loop reads `if (value < min) { min = value; }`. An average loop reads `avg += value / source.Length;` with the same source as the loop. The min and max shapes report only at a neutral start: `MinValue` for a maximum and `MaxValue` for a minimum. The average shape reports only when the accumulator starts at numeric zero.

The analyzer matches non-generic overloads and generic overloads such as `Sum<T>`, `Max<T>`, and `Average<T>`. The fix replaces the loop with `sum += TensorPrimitives.Sum(source);` or with `TensorPrimitives.Max/Min/Average(source)` in the accumulator declaration. An average fix declares a unique source local before the accumulator and guards an empty source with `source.Length is 0 ? 0 : TensorPrimitives.Average(source)`, because `TensorPrimitives.Average` throws on an empty span. The accumulator must not be read or written between its declaration and the loop, because the fix hoists the reduction to the declaration. The analyzer reports only when `System.Numerics.Tensors` declares the matching reduction member.

A standard deviation reduction stays silent. A manual standard deviation needs a mean pass, a squared-deviation pass, and a square root after the loop. No single-statement `foreach` body fits that shape. A sum loop followed by a division keeps the `Sum` report and fix. Only the per-element division body maps to `Average`.

### E128136: Do not pair a pointer parameter with a separate length parameter

Flags a method with a pointer parameter and another parameter of an integer or pointer-width type. The pair invites a length that does not match the buffer.

No code fix. Replace the pair with a single `Span<T>` or `ReadOnlySpan<T>` parameter.

### E128137: Do not bind to a non-public BCL member through reflection

Flags `Type.GetMethod`, `GetField`, `GetProperty`, `GetEvent`, `GetMember`, `GetConstructor`, or `GetNestedType` when a `BindingFlags` argument names a non-public member and the receiver is `typeof(X)` or `value.GetType()`.
The target is the static type of `value`. A `Type` variable carries no target type, so the rule stays silent.
A private BCL member can change or disappear between runtime versions.

No code fix. Use the public API, or a package that owns the access.

The analyzer treats a type as a BCL type only when its assembly name starts with `System` or `Microsoft` and its public key token belongs to a known framework key. A user assembly named like `System.Foo` has no framework key and stays silent.

### E128138: Do not build dynamic methods with raw IL

Flags every call on `System.Reflection.Emit.ILGenerator`. The emitted opcodes are unchecked by the compiler and are hard to read.

No code fix. Use `Expression.Lambda` or a source-generated method.

### E128139 &mdash; Do not move a non-blittable type through an unaligned access

Flags `Unsafe.ReadUnaligned<T>` and `Unsafe.WriteUnaligned<T>` when `T` is not blittable. A type is not blittable when it holds a reference, or when it is or contains a `bool` or a `decimal`. The bit pattern of such a type is not portable.

```csharp
// Before (warns)
bool value = Unsafe.ReadUnaligned<bool>(ref source);

// After
bool value = source != 0;
```

The code fix applies to `Unsafe.ReadUnaligned<bool>` only.

### E128140 &mdash; Use a span bulk method instead of an element loop

Flags a `for` loop that writes one element per iteration, in these shapes:

- `target[i] = value` becomes `Fill(value)`.
- `target[i] = 0`, `false`, `null`, or `default` becomes `Clear()`.
- `target[i] = source[i]` becomes `source.CopyTo(target)`.

The loop must count from zero with `i++` and stop at `< target.Length`. The receiver must be a name, not a method call. For the copy shape the loop bound belongs to the source, because `CopyTo` reads the whole source span.

```csharp
// Before (warns)
for (var i = 0; i < values.Length; i++)
{
    values[i] = 1;
}

// After
values.AsSpan().Fill(1);
```

The code fix calls `AsSpan()` on an array and calls the method directly on a `Span<T>`.

### E128141 &mdash; Use a u8 literal instead of Encoding.UTF8.GetBytes

Flags `Encoding.UTF8.GetBytes` with a literal string argument. The call runs the UTF-8 encoder on every call. A `u8` literal stores the bytes in the assembly.

```csharp
// Before (warns)
byte[] bytes = Encoding.UTF8.GetBytes("abc");

// After
byte[] bytes = "abc"u8.ToArray();
```

The rule needs C# 11 or later. The fix emits the bare literal when the target is a `ReadOnlySpan<byte>`. Every other target, including `Span<byte>`, keeps the `byte[]` shape through `ToArray()`.

### E128142: Do not instantiate a Managed or CNG cryptography type

Flags a direct `new` of a type whose name ends in `Managed` or `Cng`. A concrete type fixes one implementation. The abstract factory lets the platform select its cryptographic module. A `Cng` constructor that takes a `CngKey` or a `CngProvider` is not reported, because the factory cannot open a persisted key. When no factory overload matches the constructor arguments, the message names the abstract base factory instead of an overload. `Rijndael` and `RijndaelManaged` are reported because AES does not allow their block sizes. Types that E128071 already blocks are skipped.

The code fix replaces the creation with the abstract factory call and keeps an int key-size or `ECCurve` argument. It declines a construction that flows into a concretely typed declaration, a field or property target, an argument pass-through to a concrete-typed parameter, and a creation that carries an object initializer. The rule still reports those declined shapes.

```csharp
// Before (warns)
using var sha = new SHA256Managed();

// After
using var sha = SHA256.Create();
```

### E128143: Use an RSA key of at least 3072 bits or an approved curve

Flags an RSA key below 3072 bits and an elliptic curve key below 384 bits. Approved curves are P-384 and P-521. A key size or a curve name that the rule cannot read at compile time is reported, including a key size created by name, imported from parameters, a handle, a blob, PEM text or a certificate, and a curve held by friendly name, object identifier, parameter reference or struct initializer. A factory or constructor without a curve argument uses the default P-256 curve and is reported.

```csharp
// Before (warns)
using var rsa = RSA.Create(2048);

// After
using var rsa = RSA.Create(3072);
```

### E128144: Use an authenticated cipher mode

Flags `CipherMode.ECB`, `CipherMode.OFB` and `CipherMode.CFB`, the `EncryptEcb`, `DecryptEcb`, `EncryptCfb` and `DecryptCfb` methods, and a constant cast such as `(CipherMode)2`, including a cast from another enum. ECB reveals plaintext structure. Use authenticated encryption such as AES-GCM. A comparison reads the mode and is not reported.

```csharp
// Before (warns)
aes.Mode = CipherMode.ECB;

// After
using var gcm = new AesGcm(key, 16);
```

### E128145: Use a strong PBKDF2 configuration

Flags a PBKDF2 iteration count below 600,000 and an overload that defaults to 1,000 iterations. It also flags SHA-1 as the PRF and an iteration count that the rule cannot read at compile time. An `IterationCount` assignment on the same object replaces the default-count report.

```csharp
// Before (warns)
using var kdf = new Rfc2898DeriveBytes("pw", salt, 1000, HashAlgorithmName.SHA256);

// After
using var kdf = new Rfc2898DeriveBytes("pw", salt, 600_000, HashAlgorithmName.SHA256);
```

### E128146: Use TLS 1.2 or later

Flags `SslProtocols.Ssl2`, `Ssl3`, `Tls`, `Tls11` and `Default`, and the matching `SecurityProtocolType` members. It also flags a numeric cast that sets a weak protocol bit and a complement that enables every weak protocol. A comparison and a mask removal are not reported. `AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", true)` is reported.

The code fix deletes the constant-true weak-TLS switch statement. It applies only to the two switch names the rule isolates. The literal and cast shapes stay manual, because the compliant protocol choice belongs to the caller.

```csharp
// Before (warns)
var protocols = SslProtocols.Tls11;

// After
var protocols = SslProtocols.Tls12;
```

### E128147: RNGCryptoServiceProvider is deprecated

Flags `new RNGCryptoServiceProvider()` where the target framework marks the type `[Obsolete]`, as on .NET 6 and later. On .NET Framework and netstandard2.0 the type is supported and the rule stays silent.

Code fix replaces the parameterless constructor with `RandomNumberGenerator.Create()`. It declines a construction that flows into a concretely typed declaration, because `Create()` returns the base type.

```csharp
// Before (warns)
using var rng = new RNGCryptoServiceProvider();

// After
var bytes = RandomNumberGenerator.GetBytes(32);
```

### E128148: Do not use a cipher excluded by policy

Flags a type whose name contains a whole word from the excluded list: Blowfish, RC4, Arcfour, CAST5, CAST6, IDEA and Skipjack. Third-party libraries such as BouncyCastle expose these ciphers. `IDEA` is also an ordinary word, so it needs a cipher role word at the end of the type name, a cipher base type, a cipher interface or a cryptography namespace. `IdeaEngine` reports, and `IdeaRankingAlgorithm` does not.

The rule inspects a constructor, a static member in `Create`, `HashData`, `TryHashData` or `HashDataAsync`, and a method group. Types that E128071 already blocks are skipped, so one type produces one diagnostic.

```csharp
// Before (warns)
var cipher = new BlowfishEngine();

// After
using var aes = Aes.Create();
```

### E128149: Use the full 16-byte AES-GCM tag

Flags an `AesGcm` constructor whose `tagSizeInBytes` constant is below 16. It also flags an `Encrypt` or `Decrypt` call whose constant tag buffer is below 16 bytes. A tag size or buffer held in an unreassigned local or a readonly field resolves to its initializer.

The code fix replaces the tag size constant with 16, the API maximum. It also resizes a literal-sized tag buffer argument. It declines a computed size, because the buffer length must then be re-derived at the call sites.

```csharp
// Before (warns)
using var aes = new AesGcm(key, 12);

// After
using var aes = new AesGcm(key, 16);
```

### E128150: Do not use SHA-3, SHAKE or KMAC

Flags the `SHA3_*`, `Shake*`, `HMACSHA3_*` and `Kmac*` types, the `OaepSHA3_*` paddings, and a SHA-3 hash name stored in a variable. NIST SP 800-131A Rev. 2 accepts SHA-3. This rule is organizational policy, not a NIST statement. A read of `IsSupported` is not reported.

Code fix maps `SHA3_*`, `HMACSHA3_*`, and `OaepSHA3_*` to the same-size SHA-2 member. `Shake*` and `Kmac*` have no same-length counterpart, so they get no fix.

```csharp
// Before (warns)
var hash = SHA3_256.HashData(data);

// After
var hash = SHA256.HashData(data);
```

### E128151: Use an HMAC key at least as long as the hash output

Flags an HMAC key shorter than the hash output: 32 bytes for SHA-256, 48 for SHA-384 and 64 for SHA-512. The rule reads the constructor, the static `HashData` family, and a `Key` property assignment. A key whose length is not a compile-time constant is not reported.

```csharp
// Before (warns)
using var hmac = new HMACSHA256(new byte[16]);

// After
using var hmac = new HMACSHA256(new byte[32]);
```

### E128156: HttpClient certificate validation accepts every certificate

Flags a certificate validation callback that accepts every certificate. The rule reads five callback targets: `HttpClientHandler.ServerCertificateCustomValidationCallback`, `ClientWebSocketOptions.RemoteCertificateValidationCallback`, `WinHttpHandler.ServerCertificateValidationCallback`, `SslClientAuthenticationOptions.RemoteCertificateValidationCallback` (for example `SocketsHttpHandler.SslOptions`), and the `userCertificateValidationCallback` argument of the `SslStream` constructor. The rule reads three accepting shapes: an expression whose constant value is `true` (including `x || true`), the framework `DangerousAcceptAnyServerCertificateValidator` member, and a function that returns such an expression. The function may be a lambda, an anonymous method, or a method, local, or field that resolves to one. A callback that reads the certificate chain or the policy errors is not reported. This rule is an error, so the build fails.

Code fix removes the accepting callback assignment, or drops the `SslStream` callback argument. A setup that accepted a self-signed certificate fails on the next request, which is the purpose of the rule.

```csharp
// Before (warns)
var handler = new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = (_, _, _, _) => true
};

// After
var handler = new HttpClientHandler();
```

### E128157: Fixed-time comparison of a secret-derived value

Flags `SequenceEqual` over a byte or char sequence (the extension form and the static `Enumerable` and `MemoryExtensions` forms), a string `==`, `!=`, or `Equals`, an instance `Equals` on a framework `StringComparer`, and `string.CompareOrdinal(a, b)` compared with zero, when one side holds a secret. The equality operator on a span or an array compares address and length, not content, in constant time, so the rule does not report that shape. A value counts as a secret in three cases: the name ends with `Mac`, `Hmac`, `Tag`, or `Signature` in any case, the name holds one of those words as a segment, or an HMAC produced the value. An HMAC type call (including `ComputeHash` on an HMAC instance), the `Hash` property of an HMAC, an `IncrementalHash.CreateHMAC` result, and a hex or base64 encoding of such a value all count. A char sequence usually views a string, so the bare word `Tag` does not mark it secret; a compound such as `computedTag` still does. Two string names that each hold `token`, `digest`, `expected`, `computed`, or `hash` also count, unless both name a hash. A name that ends in `Hash` treats the qualifiers `computed`, `expected`, `received`, `provided`, `actual`, `auth`, `calculated`, `supplied`, `stored`, and `given` as hash. Therefore `expectedContentHash` against `ContentHash` stays silent. A string comparison with a constant is not reported. A content hash comparison is not reported, because it is not a forgery check. The code fix handles `SequenceEqual` only and declines when an operand may be null, or when a local operand is assigned after its initializer or passed by reference.

```csharp
// Before (warns)
return computedTag == expectedTag;

// After
return CryptographicOperations.FixedTimeEquals(computedTag, expectedTag);
```

### E128164: Hardcoded absolute URL in source

Flags a string literal, or the text part of an interpolated string, that starts with `http://` or `https://` and carries a host. The project rules require a URL to come from an options class bound to configuration. The rule skips attribute arguments, the namespace and schema hosts `w3.org`, `schemas.microsoft.com`, `schemas.openxmlformats.org`, `schemas.xmlsoap.org`, and `json-schema.org`, and the reserved hosts `example.com`, `example.org`, and `example.net`. It also skips a property initializer on a type whose name ends in `Options`, and a `const` or `static readonly` string field: each declares one fixed value in one place, which is the shape the rule asks for. A local `const` inside a method is still reported, because it hides a value in a code path. An interpolated host such as `$"https://{host}/items"` is not reported. The rule is silent in a compilation that references xUnit, NUnit, or MSTest. No code fix.

```csharp
// Before (warns)
var uri = new Uri("https://api.contoso.com/v1");

// After
var uri = options.Value.BaseAddress;
```

### E128165: Hardcoded secret or connection string in source

Flags two shapes. The first is a string literal of 8 or more characters, with no whitespace, that is assigned to a name holding `password`, `passwd`, `pwd`, `secret`, `apikey`, `accesskey`, `privatekey`, `connectionstring`, `token`, `credential`, or `bearer`. The assignment can be a variable, a property initializer, an expression-bodied property, a property getter return, a plain assignment, an indexer key such as `["Password"]`, or a named argument. The rule looks through parentheses, `??`, and `?:`. It also reads `u8` literals. A name that ends in `Name`, `Header`, `Claim`, `Type`, `Prefix`, `Scheme`, `Path`, `Label`, `Format`, `Field`, `Param`, `Parameter`, `Setting`, `Pattern`, `Regex`, `Arn`, `Id`, `Count`, `Length`, `Expiry`, or `Hint` names a lookup key and is not reported. A literal that looks like a header name (`X-Api-Key`, `Some-Header`) or a config path (`Auth:Password`) is not reported, and neither is a value of uppercase letters joined by underscores such as `BRAVE_API_KEY`, which names a setting rather than holding a credential. The second shape is a connection string literal of `key=value` pairs separated by `;` that holds a `Server`, `Data Source`, or `Host` key and a `Password` or `Pwd` value. Space around `=` is allowed. A URL query string is not a connection string. An empty value or a `{0}` placeholder is not reported. The rule is silent in a compilation that references xUnit, NUnit, or MSTest. It also reports a literal string, base64 literal, literal byte array, or `static readonly` array passed to a post-quantum private-key import method on `MLKem`, `MLDsa`, `SlhDsa`, or `CompositeMLDsa`. No code fix.

```csharp
// Before (warns)
const string AdminPassword = "hunter2hunter2";

// After
var password = options.Value.AdminPassword;
```

### E128166: Sensitive value passed to a logger call

Flags an `ILogger` call, through `LoggerExtensions`, `ILogger.Log`, or a `[LoggerMessage]` method, that passes a value named for a credential or personal-data word. The words are `password`, `passwd`, `pwd`, `secret`, `apikey`, `accesskey`, `privatekey`, `connectionstring`, `token`, `ssn`, `creditcard`, and `cardnumber`. The short words `pwd` and `ssn` match only as a whole word, so `processNumber` is not reported. The rule reads an identifier, the last segment of a member access or conditional access, and each hole of an interpolated message. It looks through a cast, parentheses, and a `ToString()` or `Trim()` call with no arguments. It reads the elements of the `params object[]` array. It skips the `EventId`, `Exception`, and message template arguments. A name that holds `cancellation`, or ends in `Name`, `Type`, `Count`, `Length`, `Expiry`, `Header`, `Id`, or `Hint`, is not reported. The rule is silent in a compilation that references xUnit, NUnit, or MSTest. No code fix.

```csharp
// Before (warns)
logger.LogInformation("Login {Password}", password);

// After
logger.LogInformation("Login for {UserId}", userId);
```

### E128167: Deferred-work comment with no work-item reference

Flags a `//` or `/* */` comment that holds the word `TODO`, `FIXME`, or `HACK` in any case and carries no work-item reference. The word must stand alone, so `hackathon` is not reported. A reference counts when it matches the regex in the `e128_tracked_ref_pattern` option. The default pattern is `#\d+`, which accepts `AB#123` and `#123`. An invalid pattern falls back to the default pattern. A match that exceeds the one-second timeout counts the text as tracked, so the rule stays silent. Sonar S1135 and S1134 report every marker, so keep them off when you turn this rule on. No code fix.

```csharp
// Before (warns)
// TODO handle the empty case

// After
// TODO(AB#1234) handle the empty case
```

```ini
# .editorconfig
e128_tracked_ref_pattern = PROJ-\d+
```

### E128168: Skipped test with no work-item reference in its reason

Flags an xUnit `[Fact]` or `[Theory]` whose `Skip` argument is a constant string that does not match `e128_tracked_ref_pattern`. An invalid pattern falls back to the default `#\d+`. A match that exceeds the one-second timeout counts the reason as tracked, so the rule stays silent. An empty reason is reported. A `Skip` value that is not a constant is not reported. No code fix.

```csharp
// Before (warns)
[Fact(Skip = "flaky on CI")]

// After
[Fact(Skip = "AB#4521 flaky on CI")]
```

### E128169: `[Obsolete]` with no message

Flags `System.ObsoleteAttribute` with no message argument, or with a null, empty, or whitespace message. The rule finds the message by position or by the name `message`, so `[Obsolete(error: true, message: "")]` is reported. Named arguments such as `DiagnosticId` do not count as a message. No code fix.

```csharp
// Before (warns)
[Obsolete]
void Old() { }

// After
[Obsolete("Use New instead.")]
void Old() { }
```

### E128170: `Split(...)[n]` index with no length guard

Flags a constant index of 1 or more taken from the result of `string.Split`. The array comes from an inline call or from a local initialized by one. `Split` returns one element when the separator is absent, so the index throws `IndexOutOfRangeException` on unexpected input. Index 0 and a from-end index such as `[^1]` are safe and not reported. A local is not reported when the same member reads `Length` on it before the index access. A `Length` read after the access does not count. The rule does not model control flow, so any earlier read counts as a guard, even one in a different branch. The rule does not track a `Split` result held in a field or a property, or one taken apart by deconstruction. A `Split` method on another type is not reported. No code fix.

```csharp
// Before (warns)
var value = line.Split(':')[1];

// After
var parts = line.Split(':');
var value = parts.Length > 1 ? parts[1] : null;
```

### E128171: Committed `Assert.Fail` red-phase stub

Flags an xUnit `[Fact]` or `[Theory]` whose only statement is a call to `Xunit.Assert.Fail`. The method can use a block body or an expression body. A `Fail` call after other assertions, and a `Fail` call in a method with no test attribute, are not reported. The stub marks unfinished work, so write the real assertions or remove the test before you commit. No code fix.

```csharp
// Before (warns)
[Fact]
public void ParsesEmptyInput() => Assert.Fail("RED");

// After
[Fact]
public void ParsesEmptyInput() => Assert.Empty(Parser.Parse(string.Empty));
```

### E128172: `catch` swallows an assertion failure

Flags a `catch` clause when its `try` block calls `Xunit.Assert` and the clause catches `Exception`, `XunitException`, or nothing in particular, and holds no `throw`. A failed assertion throws, so the catch turns a failing test into a passing one. A narrow exception type, such as `InvalidOperationException`, is not reported. A catch with a `when` filter is not reported. A catch that calls `Assert.Fail` is not reported. A `throw` inside a lambda or a local function does not count as a rethrow.

The code fix unwraps the try/catch and keeps the try statements, so the assertion failure surfaces. It applies only when the catch body is empty apart from whitespace. A catch with a body keeps the manual decision between rethrow, log, and narrowing. It declines a try whose only catch sits in a braceless body, because removing that handler would leave a try with no catch and no finally. Fix All unwraps every reported clause.

```csharp
// Before (warns)
try { Assert.Equal(1, value); }
catch (Exception) { }

// After
Assert.Equal(1, value);
```

### E128173: `[SuppressMessage]` or `[ExcludeFromCodeCoverage]` with no justification

Flags `System.Diagnostics.CodeAnalysis.SuppressMessageAttribute` and `ExcludeFromCodeCoverageAttribute` when the `Justification` argument is missing, null, empty, or blank. The rule skips `ExcludeFromCodeCoverageAttribute` on a target framework where the attribute has no `Justification` property, which is any framework before .NET 5. A reader needs the reason in the attribute to review or remove the suppression. A suppression still needs approval under the repository rules. No code fix.

```csharp
// Before (warns)
[SuppressMessage("Design", "CA1000")]

// After
[SuppressMessage("Design", "CA1000", Justification = "The factory shape is part of the public API.")]
```

### E128174: Constructor past the `e128_max_ctor_dependencies` ceiling

Flags a constructor, or a class or struct primary constructor, that takes more dependencies than the ceiling. A parameter counts as a dependency when its type is a service-like class or interface. Values, enums, delegates, arrays (including a `params` array), `string`, `object`, `Uri`, exceptions, record types, and collection types such as `IReadOnlyList<T>` and `List<T>` do not count. The default ceiling is 7. Set `e128_max_ctor_dependencies` in `.editorconfig` to change it. A record primary constructor is not checked. No code fix.

```ini
# .editorconfig
e128_max_ctor_dependencies = 5
```

### E128175: `SemaphoreSlim` wait with no `finally` release guarantee

Flags a `SemaphoreSlim.Wait` or `WaitAsync` call that no later `try`/`finally` pairs with a `Release` call on the same semaphore. An exception between the wait and the release leaves the permit held. The rule reads the plain overloads only. A timeout overload supports the try-acquire shape, where no permit is held on the false path, so the rule skips it. The rule stays silent when an enclosing `try` already releases.

Code fix wraps the statements after the wait in a `try` block and adds `Release` in `finally`. It declines a `goto` that crosses the wrapped region, a statement after the wait that already calls `Release` on the same semaphore, and a wait inside a lambda or local function.

```csharp
// Before (warns)
await _sem.WaitAsync();
await WorkAsync();

// After
await _sem.WaitAsync();
try
{
    await WorkAsync();
}
finally
{
    _sem.Release();
}
```

### E128176: Event subscription that keeps the subscriber alive

Flags an event subscription in a disposable type where the handler reads the subscriber instance and no dispose method removes the same event. The publisher holds the delegate, and the delegate holds the subscriber, so the subscriber stays reachable after its owner drops it. A handler that reads only a parameter or a local does not keep the subscriber alive, so the rule skips it. A static handler is skipped for the same reason. A subscription to an event on this instance is skipped, because the publisher dies with the subscriber. So is a subscription to an event on an instance field that `Dispose`, `DisposeAsync`, or `DisposeAsyncCore` disposes. Any `-=` on the same event inside `Dispose`, `DisposeAsync`, or `DisposeAsyncCore` clears the report. The rule does not compare the handler expression.

The code fix appends `publisher.Event -= handler;` to every declared `Dispose`, `DisposeAsync`, and `DisposeAsyncCore` method. The removal is idempotent, so appending to every dispose method is safe. It declines a lambda handler, a static-field publisher, and a type with no declared dispose method.

```csharp
// Before (warns)
_publisher.Changed += (s, e) => _count++;

// After
_publisher.Changed += OnChanged;

public void Dispose() => _publisher.Changed -= OnChanged;
```

### E128177: Record member with a mutable collection type

Flags a record member whose type is a mutable collection, such as `List<T>`, `Dictionary<K,V>`, `HashSet<T>`, `ICollection<T>`, `IList<T>`, or an array. The generated equality compares that member by reference, so two records with equal contents compare unequal. A record that declares its own `GetHashCode` is skipped, because it owns its equality. The rule reads a positional parameter, an auto-property, and a field, because all three join the generated equality. An immutable collection, an abstract property, a computed property, a static member, and a const field are skipped. Both a record class and a record struct are checked. No code fix.

```csharp
// Before (warns)
public record Order(List<int> Lines);

// After
public record Order(ImmutableArray<int> Lines);
```

### E128178: Duplicate `JsonPropertyName` value

Flags two members of one type that carry the same `[JsonPropertyName]` value, including a collision between a member on the derived type and one it inherits. System.Text.Json throws `InvalidOperationException` at the first serialize or deserialize call, so the failure lands far from the declaration. The rule matches the attribute by symbol, so a lookalike attribute never triggers it. An ignored member, an indexer, a static member, a member that is not public and has no `[JsonInclude]`, and a member that overrides or hides the base member are skipped. A `[JsonIgnore]` with a condition other than `Always` keeps the member in the contract. The whole rule stays off when System.Text.Json is absent from the compilation. No code fix.

```csharp
// Before (warns on the second member)
[JsonPropertyName("id")] public int Id { get; init; }
[JsonPropertyName("id")] public int Key { get; init; }

// After
[JsonPropertyName("id")] public int Id { get; init; }
[JsonPropertyName("key")] public int Key { get; init; }
```

### E128179: Options type bound from configuration with no validation

Flags `services.AddOptions<T>().Bind(...)`, `AddOptions<T>().BindConfiguration(...)`, and `services.Configure<T>(configuration)` when the same chain carries no `Validate`, `ValidateDataAnnotations`, `ValidateOnStart`, or `ValidateAllProperties` call. A missing or malformed configuration value then reaches the consumer and fails at the point of use. A bare `AddOptions<T>()` and the `Configure<T>(Action<T>)` overload are skipped, because neither reads configuration. The rule matches the registration, the bind, and the validation through the option and DI extension symbols, so a user type with the same method name never triggers it. A separate `services.AddSingleton<IValidateOptions<T>, ...>` registration for the same options type clears the report.

The code fix appends `.ValidateDataAnnotations().ValidateOnStart()` to the chain. It registers only when the options type carries a DataAnnotations validation attribute and the compilation references the hosting extensions. A type with no attributes keeps the manual decision, because writing attributes invents caller policy.

```csharp
// Before (warns)
services.AddOptions<RetryOptions>().Bind(configuration.GetSection("Retry"));

// After
services.AddOptions<RetryOptions>()
    .Bind(configuration.GetSection("Retry"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
```

### E128180: Entity Framework Core query executed inside a loop

Flags an Entity Framework Core query that executes inside a `for`, `foreach`, `while`, or `do` body. Each iteration runs one database round trip, which is the N+1 query problem. The rule reads the materializing calls, such as `ToList`, `FirstOrDefaultAsync`, `CountAsync`, `Find`, `Contains`, `Last`, `Average`, and `ExecuteDelete`. It also covers `AsEnumerable` or `AsAsyncEnumerable` that feeds a nested `foreach`, and a query syntax expression (`from ... select`) that a materializing call consumes. A `foreach` with a deconstruction pattern counts as a loop. E128066 defers every `IQueryable` receiver to this rule. The receiver must be a `DbSet<T>`, an EF queryable, or an `IQueryable<T>` chain rooted in an EF type. The `foreach` source expression and the `for` initializer run once, so neither counts as a loop body. The whole rule stays off when EF Core is absent from the compilation. No code fix.

```csharp
// Before (warns)
foreach (var id in ids)
{
    var row = await db.Rows.FirstOrDefaultAsync(r => r.Id == id);
}

// After
var rows = await db.Rows.Where(r => ids.Contains(r.Id)).ToListAsync();
```

### E128181: `HttpClient.Timeout` set to an infinite value

Flags an assignment of `Timeout.InfiniteTimeSpan` or `TimeSpan.FromMilliseconds(-1)` to `HttpClient.Timeout`. The request then never times out, so a stalled server blocks the caller and its thread pool slot. The assignment is reported in an object initializer, in a property assignment, and inside a `ConfigureHttpClient` lambda. A computed value is skipped, because the rule cannot prove it is infinite. No code fix.

```csharp
// Before (warns)
client.Timeout = Timeout.InfiniteTimeSpan;

// After
client.Timeout = TimeSpan.FromSeconds(30);
```

### E128182: `IAsyncEnumerable` value enumerated twice

Flags a second enumeration of one `IAsyncEnumerable<T>` value inside one method body. A second loop can re-run the source, and a single-pass source such as a channel reader yields nothing the second time. Enumerations in the two branches of one `if` are skipped, and an assignment to the value between two loops starts a new count. An inline-created sequence is skipped, because a factory call may return a fresh sequence. An iterator body that carries `yield` is skipped, because it hands items onward. No code fix.

```csharp
// Before (warns)
await foreach (var row in rows) { Count(row); }
await foreach (var row in rows) { Store(row); }

// After
var materialized = await rows.ToListAsync();
foreach (var row in materialized) { Count(row); }
foreach (var row in materialized) { Store(row); }
```

### E128183: `Task.WhenAny` result is never awaited

Flags a `Task.WhenAny` call whose result is discarded or stored in a local that the enclosing block never reads. The returned task never completes faulted, so a fault in every task in the set stays unobserved. An awaited, returned, yielded, stored, or passed result is skipped, because the caller may observe it there. A `WhenAny` declared on another type is skipped. No code fix.

```csharp
// Before (warns)
Task.WhenAny(first, second);

// After
var winner = await Task.WhenAny(first, second);
await winner;
```

### E128184: Recursive delete outside a recognized safe root

Flags a recursive `Directory.Delete` or `DirectoryInfo.Delete` when the path is a parameter that no safe call site bounds, a field read, a property read, or a `Path.Combine` whose first argument is one of those. The severity is Warning.

A path under `Path.GetTempPath()`, a relative string literal, a const field, and a `Path.GetFullPath` over a safe value are recognized as safe. A local that holds one of those is also safe, and a local alias counts as the value it holds. A `DirectoryInfo` created over a safe path is safe too. A parameter of a private method is safe when every call site in the same type part passes a safe path, so a cleanup helper keeps the provenance of its caller. A rooted literal reports, for example `"/etc/nginx"` or `"C:\Data"`, because the rule cannot prove the directory is disposable. A readonly field, a get-only property, and a mutable field report, because the value is computed at run time.

A guard counts only when it proves the test passed. The comparison must use `StringComparison.Ordinal` or `OrdinalIgnoreCase`, and the root must end at a separator boundary, so a prefix test cannot pass for a sibling directory. An enclosing `if` that holds the call alone or joined by `&&` counts, and so does a preceding `if` with no `else` that exits when the call is false. The guard must be the statement before the delete. A write to the guarded symbol between the guard and the delete voids the guard. A negated test around the delete and an `||` condition do not count.

A `Path.Combine` under a temp path stays silent even when a later segment comes from a variable. The rule cannot see a `..` or a rooted value in that segment. An unknown shape stays silent. No code fix.

```csharp
// Before (reports)
Directory.Delete(root, recursive: true);

// After
var temp = Path.GetTempPath();
Directory.Delete(Path.Combine(temp, "build"), recursive: true);
```

### E128185: Entity Framework Core `SaveChanges` inside a loop

Flags a `SaveChanges` or `SaveChangesAsync` call on an Entity Framework Core context inside a `for`, `foreach`, `while`, or `do` body. Each iteration costs one database round trip per row. A call in a `foreach` source expression or a `for` initializer is skipped, because it runs once. A `DbContext` type from another namespace is skipped. The rule stays off when EF Core is absent from the compilation. No code fix.

```csharp
// Before (warns)
foreach (var row in rows)
{
    context.Rows.Add(row);
    context.SaveChanges();
}

// After
foreach (var row in rows)
{
    context.Rows.Add(row);
}

context.SaveChanges();
```

### E128186: `await` inside a `finally` block

Flags an `await` expression in the body of a `finally` clause. The awaited call runs while the original exception propagates, so a fault there replaces the original failure. `await using` and `await foreach` count too, and the report sits on the `await` keyword. An `await` in a `try` block or a `catch` clause is skipped. An `await` in a local function or a lambda declared in the `finally` body is skipped. An `await` inside a nested `try` is skipped, and an `await` inside a nested `finally` reports once, at the inner clause. No code fix.

```csharp
// Before (warns)
finally
{
    await flushing.DisposeAsync();
}

// After
try
{
    await flushing.FlushAsync();
}
finally
{
    flushing.Dispose();
}
```

### E128187: `Parallel.ForEachAsync` without a degree cap

Flags a `Parallel.ForEachAsync` call that passes no `ParallelOptions` argument, or an options value that resolves to an initializer without a `MaxDegreeOfParallelism` member. The call then runs at most `Environment.ProcessorCount` operations at once, which is the default cap. An I/O-bound body can need a different cap, so the rule reports at Info severity. A `MaxDegreeOfParallelism` assignment of any expression silences the rule, including `-1` and a computed value. A cap assigned before the call also silences the rule, so a local declared without a cap and capped later is not reported. A parameter or an unresolvable factory call is not reported. A user type named `Parallel` is not reported. No code fix.

```csharp
// Before (warns)
await Parallel.ForEachAsync(urls, async (url, ct) => await FetchAsync(url, ct));

// After
await Parallel.ForEachAsync(
    urls,
    new ParallelOptions { MaxDegreeOfParallelism = 8 },
    async (url, ct) => await FetchAsync(url, ct));
```

### E128188: Exception filter reads the message text

Flags a `when` filter that reads `Message`, `StackTrace`, or `ToString` on the caught exception. The filter runs before any `catch` clause, so a formatted member costs work on the fault path and can throw inside the filter itself. A filter that reads `HResult` or `InnerException` is skipped. A read on another object, a method call such as `ex.GetType()`, and a catch clause with no variable are skipped. The rule binds the receiver to the catch variable by symbol, so a lambda parameter or a local with the same name is skipped. No code fix.

```csharp
// Before (warns)
catch (HttpRequestException ex) when (ex.Message.Contains("timeout", StringComparison.Ordinal))
{
    retry = true;
}

// After
catch (HttpRequestException ex) when (ex.InnerException is TimeoutException)
{
    retry = true;
}
```

### E128189: `GCHandle` with no `Free` call

Flags a local that stores a `GCHandle.Alloc` result in the same body and never calls `Free` on it. The handle pins the target object, so a missing `Free` keeps the object reachable and pinned. The rule also reads a later assignment to the same local. A local passed to a method, returned, or stored in a field, a property, another local, or a collection is not reported, because it may leave the method. An allocation assigned directly to a field or an element, and a discarded allocation, are not reported. A bare `Alloc(x)` call that binds through `using static` is read as well. The rule stops when `GCHandle` is absent from the compilation or resolves to a user type.

Code fix wraps the statements after `Alloc` in a `try` block and adds `Free` in `finally`. It declines a `goto` that crosses the wrapped region.

```csharp
// Before (warns)
var handle = GCHandle.Alloc(payload, GCHandleType.Pinned);
IntPtr address = handle.AddrOfPinnedObject();

// After
var handle = GCHandle.Alloc(payload, GCHandleType.Pinned);
try
{
    IntPtr address = handle.AddrOfPinnedObject();
}
finally
{
    handle.Free();
}
```

### E128190: `FileStream` created without asynchronous I/O

Flags a `FileStream` construction that cannot run asynchronous I/O. The call passes `useAsync: false` or a `FileOptions` value with no `FileOptions.Asynchronous` bit. A constructor that has neither parameter, such as `new FileStream(path, mode, access, share)`, is not reported. An async read then runs as blocking work on a pool thread. A `useAsync` value of `true`, an options value with `FileOptions.Asynchronous`, and a non-constant argument are skipped. The `SafeFileHandle` overload has no asynchronous switch, so the rule skips it. A user type named `FileStream` is skipped.

The code fix flips the `useAsync` argument to `true`, ors `FileOptions.Asynchronous` into the options value, and appends a named `useAsync: true` argument when the parameter is absent. It parenthesizes an options expression below bitwise-OR precedence before adding the flag. It registers only when the member awaits an asynchronous call on the same stream local. It declines a creation that is not assigned to a local.

```csharp
// Before (warns)
using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, false);

// After
using var stream = new FileStream(
    path,
    FileMode.Open,
    FileAccess.Read,
    FileShare.Read,
    bufferSize: 4096,
    useAsync: true);
```

### E128191: PFX import without `EphemeralKeySet`

Flags an `X509Certificate2` constructor that imports a PFX file, and an `X509CertificateLoader.LoadPkcs12`, `LoadPkcs12FromFile`, `LoadPkcs12Collection`, or `LoadPkcs12CollectionFromFile` call, when the flags omit `X509KeyStorageFlags.EphemeralKeySet`. Without the flag, the import persists the private key in the key store, and the key outlives the process. The flag is not supported for PFX loading on macOS. A flags constant that includes `EphemeralKeySet` and a non-constant flags value are skipped. A constructor that takes a byte array, and a constructor with no flags parameter, are skipped. No code fix.

```csharp
// Before (warns)
using var certificate = new X509Certificate2(
    path,
    password,
    X509KeyStorageFlags.MachineKeySet);

// After
using var certificate = new X509Certificate2(
    path,
    password,
    X509KeyStorageFlags.EphemeralKeySet);
```

### E128192: `GetBuffer` on a `MemoryStream` with a hidden buffer

Flags a `MemoryStream.GetBuffer()` call whose receiver was created from a `byte[]` without `publiclyVisible: true`. The call throws `UnauthorizedAccessException` for such a stream. The empty and capacity constructors expose the buffer, so the rule skips them. The rule follows a local to its creation in the same body, and a parameter to an in-body assignment. A stream created with `publiclyVisible: true`, a non-constant flag, and a receiver that is a field, a property, or a method result are skipped. No code fix.

```csharp
// Before (warns)
var buffer = new MemoryStream(new byte[8]);
byte[] raw = buffer.GetBuffer();

// After
var buffer = new MemoryStream(new byte[8]);
byte[] raw = buffer.ToArray();
```

### E128193: Disposable field overwritten in a loop without a dispose

Flags an assignment to a field whose type implements `IDisposable` or `IAsyncDisposable` inside a loop body, when no earlier dispose call on the same field appears inside the same loop. A field whose type is a type parameter with an `IDisposable` constraint counts as disposable. The overwritten instance keeps its unmanaged resources until the finalizer runs. A dispose call on the same field before the assignment, inside the same loop, clears the report, including `field?.Dispose()` and `this.field?.Dispose()`. The suppression requires a dispose inside the same loop. A dispose before the loop, or anywhere outside the loop body, does not clear the report. A local, a parameter, a property, a compound assignment, a value type, and an assignment outside a loop are skipped. No code fix.

```csharp
// Before (warns)
foreach (var item in items)
{
    _current = new Subscription(item);
}

// After
foreach (var item in items)
{
    _current?.Dispose();
    _current = new Subscription(item);
}
```

### E128194: `Lazy<T>` field without thread safety

Flags a `Lazy<T>` field whose initializer passes `LazyThreadSafetyMode.None`. Two threads can then build the value twice, and each caller gets a different instance. The `Lazy<T>(factory, false)` overload means the same thing and is reported too. An omitted mode, `ExecutionAndPublication`, `PublicationOnly`, and a non-constant mode are skipped, because the default is thread safe. The rule reads a field declarator only, so a local, a parameter, and a property initializer are skipped. A user type named `Lazy<T>` is skipped.

The code fix removes the `LazyThreadSafetyMode.None` argument, or the `isThreadSafe: false` argument, so the constructor uses its thread-safe default. It binds the argument by constructor parameter, so a positional and a named form both match.

```csharp
// Before (warns)
private static readonly Lazy<Cache> Shared =
    new(() => new Cache(), LazyThreadSafetyMode.None);

// After
private static readonly Lazy<Cache> Shared = new(() => new Cache());
```

### E128195: Configuration key absent from the appsettings files

Flags a constant configuration key that no `appsettings*.json` additional file defines. The rule reads only those files, and a file that fails to parse is skipped. The rule reads the key from an `IConfiguration` indexer, from `GetSection` or `GetRequiredSection`, and from `GetConnectionString`, which maps to `ConnectionStrings:<name>`. A section read needs the section prefix, not a leaf. A read through an `IConfigurationSection` is relative to that section, and an indexer assignment defines a key, so the rule skips both. The JSON reader accepts comments and trailing commas. A key comparison ignores case, because the configuration provider ignores case. A non-constant key and a receiver that is not an `IConfiguration` are skipped. The rule stays off when the project passes no parsable `appsettings*.json` additional file.

The project must pass the file in. A key from an environment variable, a user secret, or a file outside the project is not visible to the rule.

```xml
<ItemGroup>
  <AdditionalFiles Include="appsettings.json" />
</ItemGroup>
```

A key that a run-time source supplies needs an entry in the `e128_added_configuration_keys` option. The option holds comma-separated keys and adds them on top of the parsed files. The option never activates the rule on its own.

```ini
# .editorconfig
e128_added_configuration_keys = FeatureFlags:Beta, External:Endpoint
```

```csharp
// Before (warns when no appsettings file defines the key)
var level = configuration["Logging:LogLevel:Default"];

// After
var level = configuration.GetRequiredSection("Logging:LogLevel")["Default"];
```

### E128196: JsonSerializerOptions mutated after first use

Flags a write to a `JsonSerializerOptions` member after the same method body passes the instance to `JsonSerializer.Serialize` or `JsonSerializer.Deserialize`. The serializer freezes the instance on first use, so the next write to `WriteIndented`, `PropertyNamingPolicy`, a converter, or any other member throws `InvalidOperationException`. A write before the first call is not reported, and a write to an instance that the body never uses is not reported. The rule reads a local, a parameter, and a field. A serializer call inside a lambda or a local function, and a call in the other branch of the same `if`, do not count as an earlier use. Assigning a new instance to the same variable between the call and the write resets the check. A use in one method and a write in another method stay silent, because the rule reads one body at a time. The rule also reports direct writes to the read-only `JsonSerializerOptions.Default`, `Web`, and `Strict` presets before first use.

```csharp
// Before (warns)
var options = new JsonSerializerOptions();
var json = JsonSerializer.Serialize(value, options);
options.WriteIndented = true;

// After
var options = new JsonSerializerOptions { WriteIndented = true };
var json = JsonSerializer.Serialize(value, options);
```

### E128197: Fixed day count used as a calendar month

Flags a `TimeSpan.FromDays(28)` to `TimeSpan.FromDays(31)` call added to or subtracted from a `DateTime` or a `DateTimeOffset`. The span stands in for a calendar month, and a calendar month holds 28 to 31 days, so the result drifts from the calendar. The rule reads the `Add` and `Subtract` methods, the `+` and `-` operators, and the `+=` and `-=` assignments. The severity is Warning. It reads an inline call with a constant argument only. A span held in a variable, a constant field, or a computed value is not reported, because the rule cannot tell a month from a 30 day window. `DateTime.AddDays(30)` is not reported either, because the caller asked for days.

```csharp
// Before (warns)
var due = today.Add(TimeSpan.FromDays(30));

// After
var due = today.AddMonths(1);
```

### E128198: Substring count built from a length minus a constant

Flags a two-argument `string.Substring` call whose count is a `Length` value minus a positive constant. A string shorter than the constant makes the count negative, and the call throws `ArgumentOutOfRangeException`. The count shapes are `Length - k`, `Length - start - k`, and the same forms in parentheses. A length test on the same string in an enclosing `if` condition or conditional expression clears the report. So does a preceding `if` with no `else` that returns, throws, continues, or breaks after a length test on the same string. A plain comparison decides the branch: `Length > k` guards the then branch, and `Length < k` guards the else branch. The rule reads one call site, so a guard in a caller method does not clear it. A subtraction whose right side is a variable is not reported, because a `start` index that `IndexOf` returns needs its own check.

```csharp
// Before (warns)
var body = text.Substring(0, text.Length - 1);

// After
var body = text.Length > 0 ? text.Substring(0, text.Length - 1) : text;
```

### E128076 &mdash; Materialize a live DOM collection before iterating

Flags a `foreach` over a live AngleSharp collection that does not pass through `ToList()` or `ToArray()`. The live collections are `document.All`, `GetElementsByTagName`, and `GetElementsByTagNameNS`. The loop also reports when it reads a local variable initialized from an unmaterialized call. A call inside a lambda in the initializer is not reported. The collection reflects DOM changes, so a mutation inside the loop moves elements that the loop has not visited yet. `QuerySelectorAll` returns a static `NodeList`, so it stays silent.

```csharp
// Before (warns)
foreach (var row in document.GetElementsByTagName("tr"))
{
    row.Remove();
}

// After
foreach (var row in document.GetElementsByTagName("tr").ToList())
{
    row.Remove();
}
```

### E128077 &mdash; TextContent string match requires a preceding length guard

Flags a `Contains`, `StartsWith`, `EndsWith`, or `Equals` call on an AngleSharp `TextContent` value when the same `&&` chain holds no length guard. A comparison against 100 or fewer characters counts anywhere in the chain. A comparison against more than 100 characters counts only when it comes before the match. `TextContent` covers every descendant node, so an ancestor element can match text that belongs to a child.

```csharp
// Before (warns)
if (block.TextContent.Contains("cookie"))
{
    block.Remove();
}

// After
if (block.TextContent.Length < 200 && block.TextContent.Contains("cookie"))
{
    block.Remove();
}
```

### E128078 &mdash; GetAttribute("href") on element that does not carry href

Flags `GetAttribute("href")` when the receiver is a local variable set from `QuerySelector` or `QuerySelectorAll` with a literal selector. Only `a`, `link`, `area`, and `base` elements carry `href`. The call returns null on any other element. The element type comes from the rightmost compound selector, because that compound is the subject the query matches. A subject with no element name, such as `.link` or `*`, stays silent.

```csharp
// Before (warns)
var div = document.QuerySelector("div");
var href = div.GetAttribute("href");

// After
var link = document.QuerySelector("a");
var href = link.GetAttribute("href");
```

No code fix. Change the selector, or read a different attribute.

### E128079 &mdash; CompositeDetection with single generic ID selector lacks specificity

Flags a `CompositeDetection` built from a collection expression that holds one `ResourceDetection` branch with a bare CSS ID selector such as `#content` or `#main`. Such a selector matches unrelated sites. Add a domain or meta-tag branch, or a second resource branch.

```csharp
// Before (warns)
var detection = new CompositeDetection([new ResourceDetection("#content")]);

// After
var detection = new CompositeDetection(
[
    new DomainDetection("example.com"),
    new ResourceDetection("#content")
]);
```

No code fix.

### E128080 &mdash; Use ByteSize for data-size values

Flags a numeric property, parameter, field, or local variable whose name ends with a data-size suffix. The suffix list covers `Bytes`, `Kb`, `Kilobytes`, `Mb`, `Megabytes`, `Gb`, `Gigabytes`, `Tb`, `Terabytes`, `FileSize`, `MaxSize`, `CacheSize`, and `BufferSize`. `ChunkSize` is not a suffix, because a chunk size in a text-splitting API counts characters or tokens, not bytes. A nullable numeric reports too. Members declared inside a type named `ByteSize` are exempt. The rule matches that type by simple name, whatever its namespace. The rule reports at error. The code fix resolves the `ByteSize` type in the compilation, so a namespace move does not break the rewritten call.

A record positional parameter reports once. The compiler synthesizes a property or field for that parameter at the parameter's own span. The rule skips the synthesized member and reports through the parameter, so one declaration never produces two diagnostics at one location.

```csharp
// Before (error)
public int MaxBufferSizeMb { get; init; }

// After
public ByteSize MaxBufferSize { get; init; }
```

### E128081 &mdash; Use StringBuilderPool instead of `new StringBuilder()`

Flags every `new StringBuilder()` and every target-typed `new()` that produces a `System.Text.StringBuilder`. The rule runs only when the compilation references `Example.Core.Text.StringBuilderPool`. Code inside the `StringBuilderPool` class is exempt. The rule reports at info and offers no code fix. A mechanical rewrite can drop a capacity argument, change evaluation of a side effect, or rent a builder that nothing returns. Pair `Rent()` with a matching `Return` by hand.

```csharp
// Before (info)
var builder = new StringBuilder();

// After, with an explicit return
var builder = StringBuilderPool.Shared.Rent();
try { /* use builder */ }
finally { StringBuilderPool.Shared.Return(builder); }
```

### E128082 &mdash; Do not unwrap ByteSize via cast

Flags a cast to a numeric type of a `Bytes`, `Bits`, `Kilobytes`, `Megabytes`, `Gigabytes`, or `Terabytes` property on a `ByteSize` value. The rule matches that type by simple name, whatever its namespace. The cast removes the unit from the type system. Compare `ByteSize` values directly, or format the value.

```csharp
// Before (warns)
if ((long)limit.Bytes > 1024) { }

// After
if (limit > threshold) { }
```

### E128088 &mdash; Switch over an enum does not case every member

Flags a `switch` statement or switch expression over a non-nullable enum. The rule reports when at least one member has no case and the switch has no `default`, discard, or `var` arm. An `or` pattern counts for each of its operands. A nullable enum is not checked. A new enum member otherwise falls through silently.

```csharp
// Before (warns)
var label = color switch
{
    Color.Red => "red",
    Color.Green => "green"
};

// After
var label = color switch
{
    Color.Red => "red",
    Color.Green => "green",
    _ => "unknown"
};
```

### E128094 &mdash; Pragma warning disable placed before a file-scoped namespace declaration

Flags a `#pragma warning disable` that sits above `namespace X;`. The directive sits outside the namespace it was meant to scope. IDE0079 treats it as unnecessary and removes it during format, so the suppression stops working. The rule reports at error.

```csharp
// Before (error)
#pragma warning disable CS1591
namespace App;

// After
namespace App;
#pragma warning disable CS1591
```

### E128096 &mdash; Call async local function with await instead of blocking

Flags `.Result` or `.Wait()` on a call to a local function declared `async`. VSTHRD002 covers async methods but not local functions. The rule skips a call site that is already inside an async method or an async local function.

```csharp
// Before (warns)
async Task<int> FetchAsync() => await GetValueAsync();
int value = FetchAsync().Result;

// After
int value = await FetchAsync();
```

### E128097 &mdash; Comment inside test code

Flags every `//`, `/* */`, and `///` comment inside a class that declares an xUnit `[Fact]` or `[Theory]` method. A license header or a doc comment on the type itself stays out of scope. The test name and the assertions already state what the test checks.

```csharp
// Before (warns)
[Fact]
public void ParsesValue()
{
    // Validates the happy path
    Assert.Equal(42, Parse("42"));
}

// After
[Fact]
public void ParsesValue()
{
    Assert.Equal(42, Parse("42"));
}
```

### E128098 &mdash; Collapse chained or looped string Replace calls into a single pass

Flags two or more chained `string.Replace` calls at the outermost call. Also flags a `while` loop whose condition calls `Contains` on a string and whose body assigns `s = s.Replace(...)` to that string. Each call allocates a new string and copies the whole value.

```csharp
// Before (warns)
var cleaned = input.Replace("a", "").Replace("b", "");

// After
var builder = new StringBuilder(input.Length);
foreach (var c in input)
{
    if (c is not ('a' or 'b'))
    {
        builder.Append(c);
    }
}
var cleaned = builder.ToString();
```

### E128099 &mdash; Wait for process exit with a provable timeout

Flags `Process.WaitForExit()` and `Process.WaitForExitAsync()` with no argument. Also flags a single-token `WaitForExitAsync(token)` when the token is an enclosing method parameter or `CancellationToken.None`. A token from a `CancellationTokenSource` local counts as timeout-backed.

```csharp
// Before (warns)
process.WaitForExit();

// After
if (!process.WaitForExit(TimeSpan.FromSeconds(30)))
{
    process.Kill();
}
```

### E128100 &mdash; Catch filter reads negated token state on OperationCanceledException

Flags a `when` filter of the form `!token.IsCancellationRequested` on a `catch` clause for `OperationCanceledException` or `TaskCanceledException`. The token state can change between the throw and the filter. The fix requires a final catch with only `throw;`. It also requires a filter that cannot reject the exception or an empty `try` block with a plain local or parameter token.

```csharp
// Before (warns)
catch (OperationCanceledException) when (!CancellationToken.None.IsCancellationRequested)
{
    throw;
}

// After
catch (OperationCanceledException)
{
    throw;
}
```

### E128101 &mdash; Verify process output file exists before use

Flags `File.ReadAllText`, `ReadAllBytes`, `ReadAllLines`, `OpenRead`, `Open`, `OpenText`, and the async forms when the call follows `Process.WaitForExit` or `Process.WaitForExitAsync` in the same method. An earlier `File.Exists` or `FileInfo.Exists` check for the same path suppresses the report. A failed binary or a wrong flag leaves the output missing.

```csharp
// Before (warns)
process.WaitForExit();
var report = File.ReadAllText(outputFile);

// After
process.WaitForExit();
if (!File.Exists(outputFile))
{
    throw new InvalidOperationException("The process did not write the output file.");
}
var report = File.ReadAllText(outputFile);
```

### E128103 &mdash; DI resolve or named HttpClient resolve with no registration

Flags `GetRequiredService<T>()` and constructor parameters of registered types when no `Add*` or `TryAdd*` call in the same compilation registers the type. The rule reports at compilation end. `GetService<T>()` is not flagged, because it returns null on a miss.

Registration in another assembly needs an entry in the `e128_registered_services` option. The option holds comma-separated entries. A simple entry is a type name. An `HttpClient:name` entry is a named `HttpClient` client, such as `HttpClient:billing`. The `HttpClient:` prefix is case-insensitive. Framework services such as `ILogger`, `IHttpClientFactory`, and `IConfiguration` need no entry. An open-generic registration matches by name.

The rule also flags `IHttpClientFactory.CreateClient(name)` when no `AddHttpClient(name, ...)` call in the compilation registers that name. An empty name and the unnamed overload are skipped, because both select the default client. A non-constant name is skipped. A named client registration in another assembly needs an `HttpClient:name` option entry. The rule reports one diagnostic per name, at the first use. No code fix.

```csharp
// Before (warns)
services.AddHttpClient("billing", client => client.BaseAddress = billingUri);
var http = factory.CreateClient("bililng");

// After
services.AddHttpClient("billing", client => client.BaseAddress = billingUri);
var http = factory.CreateClient("billing");
```

### E128104 &mdash; Assertion with literal operands

Flags an xUnit `Assert` call whose every argument is a literal, such as `Assert.Equal("alpha", "alpha")`. Such an assertion passes or fails without the code under test. `Skip`, `SkipWhen`, `SkipUnless`, and `Fail` are not checked. A named constant is not a literal, so a comparison of two constants stays allowed. No code fix.

```csharp
// Before (warns)
Assert.Equal("alpha", "alpha");

// After
Assert.Equal("alpha", subject.Name);
```

### E128105 &mdash; Test method calls an out-of-repo resolver without a skip guard

Flags a `[Fact]` or `[Theory]` method that calls a resolver named in the `e128_out_of_repo_resolvers` option and carries no skip guard. The option holds comma-separated `Type` or `Type.Member` entries. A bare `Type` entry matches every member of that type. A guard is an `Assert.Skip`, `Assert.SkipWhen`, or `Assert.SkipUnless` call before the resolver call, or a `Skip*` property on the test attribute. With no option entry the rule stays silent. No code fix.

```csharp
// Before (warns)
[Fact]
public void ReadsSharedFixture()
{
    var fixture = FixtureLocator.Load("shared");
    Assert.NotNull(fixture);
}

// After
[Fact]
public void ReadsSharedFixture()
{
    Assert.SkipUnless(FixtureLocator.Exists("shared"), "The shared fixture is absent.");
    var fixture = FixtureLocator.Load("shared");
    Assert.NotNull(fixture);
}
```

### E128106 &mdash; Index a collection with a bound taken from a different collection

Flags an element access whose index comes from an `Enumerable.Range(0, other.Count)` lambda parameter, or from a `for` loop whose condition reads `other.Count` or `other.Length`, when the indexed collection is a different symbol. A relational comparison against the indexed collection's own `Count` or `Length` in the same scope suppresses the report. A ragged pair throws `IndexOutOfRangeException` on the first short collection. No code fix.

```csharp
// Before (warns)
var cells = Enumerable.Range(0, columns.Count).Select(i => rows[i]).ToList();

// After
var cells = Enumerable.Range(0, columns.Count)
    .Select(i => i < rows.Count ? rows[i] : default)
    .ToList();
```

### E128152: Complexity ceiling: nested loops and non-memoized recursion

Flags two shapes whose cost grows past the configured ceiling. Loop depth counts only loops whose trip count varies. A loop with a compile-time constant bound, an array created with a constant length, or a constant collection expression does not raise the tier. A bound read from a parameter varies, because the caller can scale it. A coordinate step adds no depth either: when an inner loop's trip count reads an element the enclosing loop produced, such as a cell inside a row, the enclosing loop does not count, because the pair costs one visit per element rather than one per pair. A loop over a fixed `static readonly` array adds no depth, because its length cannot grow. An enclosing loop that claims each element once through a failed set add adds no depth. The guard looks like `if (!seen.Add(node)) break;`, so each element is processed once. Two varying loops infer `quadratic`, three infer `cubic`, and four or more infer `cubic or worse`. A method that calls itself two or more times and passes a parameter made smaller by a constant step infers `exponential`. Recursion that halves its argument, such as binary search, stays silent. Recursion counts as memoized only when the body both reads and writes the same field or `IDictionary`-typed local. Reach is direct same-type recursion only. A single self-call such as tree or tail recursion stays silent, and a single loop stays silent. The diagnostic anchors on the inner loop or on the recursive method declaration.

Two code actions serve this rule. **Suppress with a justification comment** wraps the reported loop, or the reported recursive method, in a `#pragma warning disable` and `#pragma warning restore` pair. The disable line carries `// Justification: state why this site is output-bound`, which E128047 accepts. Replace that sentence with the reason. **Replace the nested scan with a set lookup** rewrites a two-deep equality scan as a `HashSet` lookup. The second action appears only when the outer loop is top level, the inner body is one `==` guard that returns on a match, the inner comparison side is exactly the iteration variable, and the method never mentions the inner collection anywhere else.

Set the allowed ceiling with `e128_max_complexity` in `.globalconfig` or `.editorconfig`. Named tiers: `linear`, `linearithmic`, `quadratic`, `cubic`, `exponential`. Default `linear`, so linearithmic and worse fires. In-loop lookups, sorts, insertions, and string concatenation keep their dedicated rules (E128066, E128067, E128068, E128069, E128153) and stay out of this rule. At ceiling `exponential` neither shape can fire.

```csharp
// Before (warns)
foreach (var a in items)
{
    foreach (var b in items)
    {
        _ = a.Length + b.Length;
    }
}

// After — hoist the outer work, or track the inner iteration on a set
var seen = new HashSet<string>(items);
foreach (var a in items)
{
    Process(a);
}
```

### E128154: Singleton service depends on a scoped service

Flags an `AddSingleton` registration whose implementation type takes a constructor parameter of a type that an `AddScoped` call registers in the same compilation. The rule also reads `TryAddSingleton`, `TryAddScoped`, `AddKeyedSingleton`, `AddKeyedScoped`, `AddHostedService<T>`, and the `typeof(...)` overloads. The container builds the singleton once, so it keeps the first scoped instance for the life of the application. The rule reads a direct constructor dependency only. A parameter typed `IServiceProvider`, `IServiceScopeFactory`, or `IServiceScope` is not reported. A registration with a factory or an instance argument is not reported, because the container then receives a built instance or picks the constructor at run time. A service key argument does not count as such an argument. The rule treats `IOptionsSnapshot<T>` as scoped unless a registration call or `ServiceDescriptor` registers the snapshot service type.

```csharp
// Before (warns)
services.AddScoped<Repository>();
services.AddSingleton<Worker>();

// After
services.AddScoped<Repository>();
services.AddScoped<Worker>();
```

The rule also carries a second descriptor on the same id. Flags a `Microsoft.EntityFrameworkCore.DbContext` registered through `AddSingleton`, `TryAddSingleton`, `AddKeyedSingleton`, or a `typeof(...)` overload. The rule also flags `AddDbContext<T>` or `AddDbContextPool<T>` with a constant `ServiceLifetime.Singleton` lifetime. A `DbContext` tracks every entity it materializes, so a singleton context keeps those entities for the life of the application and shares them across requests. The default `AddDbContext<T>()` registration stays silent, because it registers the context as scoped. A lifetime held in a variable or a parameter is not reported. The rule stays off when EF Core is absent from the compilation.

```csharp
// Before (warns)
services.AddSingleton<AppDbContext>();

// After
services.AddDbContext<AppDbContext>();
```

### E128155: Mutating the loop source inside its own foreach

Flags a call in a `foreach` body that mutates the collection the loop enumerates. The rule reads a local, a field, or a parameter as the loop source. A mutating call includes `Add`, `AddRange`, `Clear`, `Insert`, `Remove`, `RemoveAt`, `RemoveAll`, `RemoveRange`, `Reverse`, and `Sort`. An assignment to an index of a non-array collection is reported too, but an array element write is not. A mutation directly followed by `break` or `return` in the same block is not reported. The enumerator throws `InvalidOperationException` on the next step. An immutable, frozen, or concurrent collection is not reported. A mutation inside a lambda or a local function is not reported, because it runs after the loop. The report sits on the loop source, so one loop reports once. The code fix materializes the source with `ToArray()`.

```csharp
// Before (warns)
foreach (var item in items)
{
    items.Add(item);
}

// After
foreach (var item in items.ToArray())
{
    items.Add(item);
}
```

### E128159: TaskCompletionSource without RunContinuationsAsynchronously

Flags a `TaskCompletionSource` creation that omits `TaskCreationOptions.RunContinuationsAsynchronously`. Without the flag, the awaiting continuation runs inside the thread that calls `SetResult`. That thread then runs foreign code, which can deadlock or stall a pool thread. A computed options value is not reported, because the rule cannot decide it. The code fix adds the flag, or combines it with an existing value by `|`. A `TaskContinuationOptions` argument binds to the `state` parameter, so the fix replaces it with the `TaskCreationOptions` flag.

```csharp
// Before (warns)
var source = new TaskCompletionSource<int>();

// After
var source = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
```

The rule reports a second shape. A `SetResult`, `SetException`, or `SetCanceled` call on a source stored in a field throws `InvalidOperationException` when a second caller completes the same source. A local, a parameter, a property, and a method result are not reported, because the rule cannot prove the source is shared. The safe forms `TrySetResult`, `TrySetException`, and `TrySetCanceled` return false instead of throwing.

```csharp
// Before (warns)
private readonly TaskCompletionSource<int> source = new(TaskCreationOptions.RunContinuationsAsynchronously);

void Complete() => source.SetResult(1);

// After
void Complete() => source.TrySetResult(1);
```

### E128161: Path.Combine with a rooted or parent segment

Flags a `System.IO.Path.Combine` call with a constant segment that starts from a root or climbs to a parent directory. A rooted segment drops every earlier segment, so the result escapes the base directory. The message for a rooted segment advises `Path.Join`. The message for a parent segment advises `Path.GetFullPath` on the result, then a check that it starts with the base directory, because `Path.Join` keeps `..` and does not stop traversal. The rule reads both separators and the drive-letter form. A multi-part segment is reported when its `..` parts climb above its start, so `"a/../../b"` is reported and `"a/../b"` is not. A segment that is exactly `".."` is not reported, because a caller uses it on purpose. The code fix replaces the call with `Path.Join` for a rooted segment only. A parent segment still escapes under `Path.Join`, so a report on that shape offers no fix.

```csharp
// Before (warns)
var path = Path.Combine("base", "/etc/passwd");

// After
var path = Path.Join("base", "/etc/passwd");
```

### E128162: Local used after an explicit Dispose

Flags a member call on a local after the same block calls `Dispose()` on it. The `Dispose()` statement must sit directly in the block. A `Dispose()` in a braceless `if`, `else`, loop, or `switch` section is not reported, and neither is a read in a branch that excludes the `Dispose()`. A `nameof(a)`, `a is null`, and `a == null` are not reads. The object throws `ObjectDisposedException` on the next member call that reads its state. A second `Dispose` call is not reported. An assignment to the local, or a `ref` or `out` argument, ends the disposed state, so the reads that follow are not reported. A dispose at the end of a `using` scope is not reported. A read inside a nested lambda or local function is not reported, because the block order does not give the time that body runs. A method group passed as an argument is not reported either, because the call happens later. A method group that is not an argument, such as `Action flush = stream.Flush;`, is reported. The calls `Assert.ThrowsAsync<ObjectDisposedException>(factory.GetConnectionAsync)` and `Record.Exception(session.Dispose)` stay silent. `MemoryStream.ToArray()` and `MemoryStream.GetBuffer()` also stay silent, because both are documented to work after the stream is closed.

```csharp
// Before (warns)
var stream = new MemoryStream();
stream.Dispose();
stream.WriteByte(1);

// After
var stream = new MemoryStream();
stream.WriteByte(1);
stream.Dispose();
```

### E128163: ImmutableArray field left at its default

Flags an `ImmutableArray<T>` field that no initializer and no assignment reaches. The field keeps its default value, and the default array holds a null inner array. Every operation that reads it throws `NullReferenceException`. The rule collects assignments across the whole compilation, including a deconstruction, a `ref` or `out` argument, and an `ImmutableInterlocked` call, so a partial type that assigns the field in another file is not reported. The code fix initializes the field to `ImmutableArray<T>.Empty`.

```csharp
// Before (warns)
private ImmutableArray<int> values;

// After
private ImmutableArray<int> values = ImmutableArray<int>.Empty;
```

### E128199: Method calls itself directly

Flags a method whose body invokes the same method. The call graph becomes
cyclic, so the stack depth grows with the input. The rule matches the callee
symbol, so an overload or a same-name method on another type is not reported.
A local function that calls the outer method is reported, because that call
also re-enters the method. No code fix.

```csharp
// Before (warns)
int Down(int n) => n <= 0 ? 0 : Down(n - 1);

// After
int Down(int n)
{
    var total = 0;
    for (; n > 0; n--)
    {
        total += n;
    }

    return total;
}
```

### E128200: Do not declare a function pointer type

Flags a `delegate*` type in a field, a parameter, a return type, or a local.
Both the managed and `unmanaged` forms require an unsafe context. Prefer a
managed delegate when the signature and calling convention allow it. A pointer
to a static method creates no delegate. E128128 checks the separate lifetime
hazard for `Marshal.GetFunctionPointerForDelegate`.

The code fix rewrites a local as `Func<>` or `Action<>`. It applies only when
every reference is a direct invocation in the declaring function. The pointer
then never escapes to native code.

A local that reaches a method argument, a field, a return value, or a closure
keeps its warning. A delegate at a native boundary recreates the E128128
unrooted-delegate hazard.

The fix also declines these shapes, because a delegate type cannot express them:

- A field, a parameter, or a return type.
- An `unmanaged` calling convention.
- A `ref`, `out`, or `in` parameter.
- A pointer type or function pointer type in the signature.
- A ref struct in the signature.
- More than 16 parameters.
- A declaration with more than one declarator.

The fix adds `using System;` only when `System` is not already in scope. It
declines when a user type named `Func` or `Action` is in scope.

```csharp
// Before (warns)
delegate*<int, int> twice = &Twice;

// After
Func<int, int> twice = Twice;
```

### E128201: Conditional directives past the ceiling

Flags a file that holds more `#if` directives than the configured ceiling. Each
directive multiplies the set of build variants, so the test matrix grows past
what a team can verify. The rule reports the first directive past the ceiling.
The option `e128_max_conditional_directives` sets the ceiling and defaults to
4. A missing or non-numeric value falls back to the default. No code fix.

```csharp
// Before (warns when the file holds more than four #if directives)
#if FEATURE_A
    int A() => 1;
#endif
```

### E128202: Unvalidated JWT Claims Used as an Identity

Reports decoded JWT claims that reach an authenticated identity in `HttpContext.User` or an `AuthenticationTicket`. Token readers (`ReadJwtToken`, `ReadJsonWebToken`, and `ReadToken`) and string token constructors decode without validation. The rule follows every decoded source through local claims, identity collections, conditional access, `foreach`, and lambda inputs. It tracks `AddClaim`, `AddClaims`, `Add`, `AddRange`, `AddIdentity`, and `AddIdentities`. An identity needs an authentication type that is not constant null or empty. Subclasses count too. Claim reads from a token (`Subject`, `Claims`, `Payload`, `GetClaim`, `TryGetClaim`, and other members) count. A pattern variable counts as a local, whether it comes from an `is` expression, a `switch` statement, or a `switch` expression.

A synchronous `ValidateToken` call clears the report only when it precedes the sink and validates the same unchanged token. `ValidateTokenAsync` needs an `IsValid` check, including its `SecurityToken` overload. The rule accepts a true branch, an else branch after a failed check, or a failed-check branch that returns or throws. A bare async validation call does not clear the report. A write to the token between the validation and its check removes the clearance. A field or auto-property token, such as `request.Token`, clears only when the same receiver reads it again. A write to the member or its receiver voids the clearance. The synchronous `JsonWebTokenHandler.ValidateToken` call returns a result object, so it needs an unchanged `IsValid` check like the async form. A `ConfigureAwait` call on the validation task is accepted. A synchronous validation inside a `try` block clears the report when every catch returns or throws. A `goto` or label in the block stops the scan. Lambdas inherit earlier parent validation. Local functions inherit only parent guards that contain their declaration.

A later local definition hides earlier definitions only when its block contains the use. Claims and identity additions count after the sink because the sink retains references. Compound assignment, deconstruction, and `ref` writes stop tracking the affected local after the write position. An `out` argument of a claim reader such as `TryGetClaim` defines the local instead. A `??=` assignment and a lambda write to a parent local count as definitions. A claim collection that a later `Add` or `AddRange` call fills does not reach an identity that already copied it. A captured local that the parent redefines after a lambda or local function counts. A conditional or coalesce principal reports per branch. A definition later in a shared loop reaches the sink on the next iteration, unless a later definition in the same loop replaces it or the loop declares the local. A token read after the sink needs validation before that read. A token rewritten after the sink voids a validation that sits outside the loop. The rule skips a local function that no call or method group reaches from the method body. It does not follow helper-method flows. No code fix applies because validation needs application policy.

```csharp
// Before (warns)
var parsed = handler.ReadJwtToken(token);
context.User = new ClaimsPrincipal(new ClaimsIdentity(parsed.Claims, "jwt"));

// After
context.User = handler.ValidateToken(token, parameters, out _);
```

## Configuration

Override severity per rule in `.editorconfig`:

```ini
# Promote to error
dotnet_diagnostic.E128008.severity = error

# Disable a rule
dotnet_diagnostic.E128005.severity = none

# Set the complexity ceiling for E128152 (linear, linearithmic, quadratic, cubic, exponential)
e128_max_complexity = linearithmic

# Set the conditional directive ceiling for E128201
e128_max_conditional_directives = 4

# Accept configuration keys that no appsettings file defines (E128195)
e128_added_configuration_keys = FeatureFlags:Beta, External:Endpoint
```

E128195 reads the `appsettings*.json` files that the project passes through `AdditionalFiles`. A file that fails to parse is skipped. The `e128_added_configuration_keys` option adds keys on top of the parsed files, so it never activates the rule alone. Add each file to the project:

```xml
<ItemGroup>
  <AdditionalFiles Include="appsettings.json" />
  <AdditionalFiles Include="appsettings.Development.json" />
</ItemGroup>
```

### E128203: HTTP request inside a loop

Flags an `HttpClient` request call inside a loop body. Each iteration pays a
network round trip, which is the N+1 request shape. The rule does not require an
`await`, because the round trip is paid either way.

The rule reads `SendAsync`, `GetAsync`, `PostAsync`, `PutAsync`, `DeleteAsync`,
and `PatchAsync`. The receiver must derive from `HttpClient`.

Exclusions:
- A `for` loop with a compile-time constant bound.
- A request in a loop header, which runs once.
- A loop body that calls `Task.Delay` or `Thread.Sleep`, which marks a retry or
  poll loop.
- A lambda or local function body.

No code fix. The batch contract is application policy.

### E128204: Database command inside a loop

Flags a `DbCommand` execution inside a loop body. Each iteration pays a database
round trip. The rule does not require an `await`, because the round trip is paid
either way.

The rule reads `ExecuteNonQueryAsync`, `ExecuteScalarAsync`, and
`ExecuteReaderAsync`. The receiver must derive from `DbCommand`. E128093 owns the
synchronous method shape, so this rule does not report it.

Exclusions:
- A `for` loop with a compile-time constant bound.
- A call in a loop header.
- A loop body that calls `Task.Delay` or `Thread.Sleep`.

No code fix. The batch boundary depends on the transaction scope.

### E128205: Collection filled in a loop with a known count

Flags a `List<T>`, `Dictionary<K,V>`, `HashSet<T>`, `Queue<T>`, or `Stack<T>`
created with no capacity, when the next statement fills it in a loop with a
known count.

```csharp
List<int> result = new();
foreach (int item in source)
{
    result.Add(item);
}
```

The fix passes the count to the constructor:

```csharp
List<int> result = new(source.Count);
```

The loop must be the next statement. The count comes from the `foreach` source
or from a `Count` or `Length` bound in a `for` condition. The source expression
must be a chain of names, not a call, so the fix never runs it twice. The
resolved type must expose a public `(int)` constructor, so `SortedSet<T>` and
`SortedDictionary<K,V>` stay silent.

Exclusions:
- A loop with a `break` that exits this loop. A break inside a nested loop or a
  `switch` section does not count.
- A collection that is not filled by the type's own fill method, which is `Add`,
  `Enqueue`, or `Push`.
- A capacity already set in an object initializer.

### E128206: Empty loop body

Flags a `while` or `do` loop with an empty body. The loop spins a core until
another thread changes the condition.

The rule stays silent when the condition calls a method. A `while (reader.Read())`
loop does its work in the condition, so it is not a spin.

No code fix. The signal type is a caller decision.

### E128207: Reflection lookup inside a loop

Flags a `System.Type` member lookup inside a loop body. The lookup walks metadata
and allocates on every iteration.

The rule reads `GetProperty`, `GetMethod`, `GetField`, `GetMember`,
`GetConstructor`, `GetEvent`, `GetNestedType`, `GetInterface`,
`GetGenericArguments`, `GetInterfaces`, `GetProperties`, `GetMethods`,
`GetMembers`, and `GetCustomAttributes`.

Exclusions:
- A lookup that references a loop variable, as in `item.GetType()`. The receiver
  changes per iteration, so a hoist is wrong.
- A `for` loop with a compile-time constant bound.
- A lookup outside a loop. E128090 owns test methods.

The code fix hoists the lookup into a local declared before the loop and rewrites the call to read the local. The derived local name is unique in the member. It declines when the loop body assigns any local that the lookup reads. It offers no fix-all.

### E128208: `ContainsKey` then indexer on a `ConcurrentDictionary`

Flags `map.ContainsKey(key)` as the condition of an `if` that then reads
`map[key]`. The pair does two lookups and races with a concurrent writer that
removes the key between them.

Use `TryGetValue`:

```csharp
return map.TryGetValue(key, out int value) ? value : 0;
```

The rule reads `ConcurrentDictionary<TKey,TValue>` only. CA1854 covers
`Dictionary<K,V>`.

The code fix rewrites the condition to `TryGetValue` and replaces each indexer read in the `if` body with the out local. The key must carry no call, so it is not evaluated twice with different behavior. The fix declines a body that writes the map, a read inside a lambda or local function, and a body that already declares the derived local name. It offers no fix-all.

### E128209: `GetBytes` length inside a loop

Flags `Encoding.GetBytes(value).Length` inside a loop body. The call allocates a
byte array only to read its length. `GetByteCount` returns the same number with
no allocation.

The fix rewrites `Encoding.UTF8.GetBytes(value).Length` to
`Encoding.UTF8.GetByteCount(value)`. The receiver must derive from `Encoding`.

No exclusion beyond the loop and the `.Length` use.

### E128210: `new Regex` inside a loop

Flags a `Regex` construction inside a loop body. Each iteration compiles the
pattern.

The rule reads every `Regex` construction inside a loop body, including a
constant pattern. The creation must not reference a value that changes per
iteration, because a hoist is then wrong. A local declared in the loop body and
a call inside the pattern both count as per-iteration values.

The code fix hoists the construction into a local declared before the loop and rewrites the creation to read the local. It declines when the loop body assigns any local that the creation reads. It offers no fix-all.

### E128211: `Task.Delay` in a loop without a token

Flags `Task.Delay` inside a loop body when the resolved overload has no
`CancellationToken` parameter. The wait does not observe cancellation.

A `Task.Delay(delay, cancellationToken)` call stays silent. So does a loop that
consults a token through `IsCancellationRequested` or
`ThrowIfCancellationRequested`, or passes the token to a call, in the condition
or the body. A token that the loop only names does not silence the rule.
`Thread.Sleep` is not this rule.

No code fix. The token source is a caller decision.

### E128212: `ToCharArray` used only to index or iterate

Flags `string.ToCharArray()` when the result is the direct `foreach` source or
the receiver of an element access. The copy serves no purpose because indexing
and iteration work on the string directly.

```csharp
foreach (char c in value.ToCharArray())
```

An array assigned to a local or passed to a method stays silent. A lambda that converts to `Expression<T>` and an `IQueryable` query clause also stay silent, because dropping the copy would change the expression tree or the provider translation.

Code fix drops the call when it is a `foreach` source or an element access receiver.

### E128213: `Activator.CreateInstance` inside a loop

Flags `Activator.CreateInstance` inside a loop body. Reflection runs on every
iteration.

A `for` loop with a compile-time constant bound stays silent, because the total work is
bounded.

No code fix. The cached factory shape is a caller decision.

### E128214: HTTP handler without automatic decompression

Flags `new HttpClientHandler()` and `new SocketsHttpHandler()` when neither the
object initializer nor a later assignment on the same local sets
`AutomaticDecompression`. The default is `DecompressionMethods.None`, so a
compressed response stays compressed.

```csharp
new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }
```

A derived handler type stays silent because its constructor may set the property.
A field or property initializer stays silent, because a constructor can set the
property later.

Automatic decompression decodes any response the handler reads. Enable it for
trusted origins, and cap the response size or stream with a byte limit when the
origin is untrusted.

No code fix. The decompression method set is a caller decision.

### E128215: `StringBuilder` without capacity for a known append count

Flags `new StringBuilder()` with no arguments when the next statement is a loop
that calls `Append` or `AppendLine` on the builder and the loop count is known.
The builder grows and copies its buffer as it fills.

The count comes from the `foreach` source or a `Count` or `Length` bound in a
`for` condition. The source expression must be a chain of names, not a call.

A loop with a `break` that exits this loop stays silent, because it can stop
early. A break inside a nested loop or a `switch` section does not count. An
append inside a lambda or local function does not run during the loop, so it
does not count. A constructor with a capacity or an initial string stays silent,
and so does a capacity set in an object initializer.

The code fix inserts the known count as the capacity argument. The count expression is the pure member chain the rule already computed. The estimate stays a lower bound, and an underestimate only costs a later growth.

### E128216: Unbounded channel

Flags `Channel.CreateUnbounded<T>()`,
`Channel.CreateUnboundedPrioritized<T>()`, and a `BlockingCollection<T>`
constructor with no capacity. These queues grow without limit when producers
outrun consumers.

Use `Channel.CreateBounded<T>(capacity)` or the `BlockingCollection<T>`
constructor with a bound when the producer rate is not bounded.

No code fix. The capacity and full-mode policy are caller decisions.

### E128217: Large struct passed or returned by value

Flags a parameter of a struct of at least 16 bytes passed by value, and a method that returns such a struct by value. Each call copies the whole struct or spills its fields on return.

The size sums instance fields. A reference or pointer field counts as 8 bytes.
Known 16-byte framework structs such as `decimal`, `Guid`, `Int128`, and
`UInt128` report. Other framework structs, SIMD types, and `System.Numerics`
types stay silent. The rule handles fixed buffers, inline arrays, nullable
returns, and enums. A returned struct reports for a known 16-byte framework
struct or for a source struct returned from an expression-bodied or
single-statement helper. The return must yield existing storage, such as a
field, an array element, a ref-returning member, or a ref parameter. A fresh
value, such as a constructor call, a `with` expression, a literal, a `default`,
or a value-returning call, stays silent because a reference return cannot
produce it. A helper that only throws also stays silent.

The message reports a lower bound, because the estimate ignores padding. A
self-referential or deeply nested struct stops at a fixed depth instead of
recursing without end.

Exclusions:
- An `in`, `ref`, `out`, `params`, or `this` parameter.
- A nullable parameter such as `decimal?`. `Nullable<T>` is a mutable struct, so
  E128020 reports `in T?`, and the suggested remedy does not compile.
- An override, an interface declaration, or an interface implementation, where
  the signature is fixed.
- An `async` method or an iterator. The `in` modifier is illegal there
  (CS1988, CS1623), so the only remedy does not compile.
- An explicit-layout struct, whose fields overlap.

The code fix adds `in` to the parameter and to every call-site argument that
can be passed by reference. A local, a parameter, a field, an array element, and
`this` inside a struct take `in`. An expression, a constant, and a property
argument keep the by-value call, which stays legal. The fix leaves a
documentation comment reference alone. A return diagnostic has no code fix,
because the remedy depends on the caller contract.

The fix declines a method in these cases:

- The parameter type is not a `readonly` struct, including `T?` over a readonly
  struct. Adding `in` would copy on every member access, and E128020 reports it.
- Code outside the assembly can call the method. `in` changes the metadata
  signature, so a compiled caller would fail at run time. A public or protected
  method qualifies. An `internal` method qualifies when the assembly carries
  `InternalsVisibleTo`.
- The containing type has a method of the same name that would match after the
  fix, such as `M(in Big)` or `M(ref Big)`. The change would cause CS0111 or
  CS0663.
- The method is `partial`, `virtual`, `abstract`, `override`, `extern`, or
  `new`. The change would break another declaration that must match.
- The declaration is a constructor, an operator, or has no body.
- The body captures the parameter in a lambda, a local function, or a query
  expression. The body also assigns, increments, or passes the parameter as
  `ref` or `out`.
- Any code uses the method outside an invocation argument, such as a method
  group or a delegate conversion.

The fix accepts one hazard. After the change, the parameter aliases the
caller's variable. A callee that writes that variable and then reads the
parameter sees the new value. Copy the parameter into a local before the write
to avoid it.

### E128218: State encoded across several members

Flags a class or a struct that encodes one state with several members. The rule
reports four shapes.

1. A cluster of mutable `bool` members. One method writes two or more members
   with different values, or one condition reads two or more members and at
   least one read is negated.
2. A lifecycle pair. Two mutable `bool` members are set only to `true`, are
   read in a condition, carry lifecycle names, and are written in different
   bodies.
3. A nullable union. A nullable member is tested for `null`, and the non-null
   branch tests one `bool` member of its type.
4. A nullable member beside a lifecycle `bool`. One condition reads both, and
   the nullable member takes a null and a non-null value.

A bool cluster member counts only when its transitions are not one-way. A write
in a constructor or a destructor is not a transition. A write through
`Interlocked.Exchange`, `Interlocked.CompareExchange`, `Volatile.Write`,
`Unsafe.AsRef`, `Unsafe.As`, or a `ref` local alias is a transition.

The rule analyzes fields, auto-properties, and a property pair that forwards to
one field. The field is the canonical member, so the pair counts once. A write
from another type through a public setter counts only when the owning type also
has an internal transition. A `readonly` struct and a `record struct` stay out
of the bool cluster. A record still reports a nullable union.

The default minimum member count is two. Set `e128_min_state_flags` in
`.editorconfig` to change it. The minimum accepted value is two. Set
`e128_state_min_transition_bodies` to require more than one transition body.
The default is one. A two-member bool cluster always needs two transition bodies
and one body that writes both `true` and `false`. The rule reads both options
per source file, so a project-level `.editorconfig` applies. The rule stays at
`Info` because a pair of independent flags can look like one state at a single
call site.

```csharp
// Before (info)
private bool _isRunning;
private bool _isPaused;
private bool _isStopped;

public void Start()
{
    _isStopped = false;
    _isRunning = true;
}

public void Pause()
{
    _isRunning = false;
    _isPaused = true;
}

public void Stop()
{
    _isPaused = false;
    _isStopped = true;
}

// After
private State _state;

public void Start() => _state = State.Running;
public void Pause() => _state = State.Paused;
public void Stop() => _state = State.Stopped;
```

No code fix. The state names and the legal transitions are domain decisions.

### E128219: Memberless abstract base is a closed hierarchy

Flags an internal `abstract` class or record base that declares no members
while every type that derives from it lives in the same assembly. The `closed`
modifier names that shape, and a switch over the closed hierarchy then fails
the build on a missing case through `CS8509`.

A base that carries members, a positional record whose parameter list carries
state, or a base without a derived type stays silent. A public base stays
silent too, because an assembly outside the compilation may derive from it and
a `closed` modifier would break that derivation. An assembly that grants a
friend `InternalsVisibleTo` access stays silent for the same reason.

The code fix replaces the `abstract` modifier with `closed`.

```csharp
// Before (warns)
internal abstract class GreetingState { }
internal sealed class Greeted : GreetingState { }

// After
internal closed class GreetingState { }
internal sealed class Greeted : GreetingState { }
```

### E128220: Union switch ends in a discard arm

Ships in the Roslyn 5.12 build, so it needs the .NET SDK 11.0 or later.

Flags a switch over a union whose last arm is a discard or `var` arm and which
carries no `null` arm. The `null` arm names the empty case, so the compiler
keeps warning when a case type is added later. A discard or `var` arm accepts
any case type the union grows, and the missing-case warning disappears.

A switch that already ends in a `null` arm stays silent. A switch over an enum
or a plain type stays silent.

A `when` guard never closes a discard or `var` arm, so a guarded arm such as
`_ when condition` reports too.

The code fix replaces a discard arm with a `null` constant pattern. It first
adds an arm for each case type the switch does not already handle, copied from
the discard arm's expression. It covers a union through the compiler case list
and a closed hierarchy through the direct descendants declared in the
compilation. A descendant that is not closed counts as a case type. Only a
closed descendant gives way to its own descendants.

An unguarded type, declaration, or constant type arm covers its case type and
every derived type. A guarded arm covers nothing, so the fix adds the case type
after it. A constant value such as `Greeting.Hello` covers nothing either. The
fix reads `or` and parenthesized patterns.

The fix stays absent when the case list is unavailable, when a closed base or
descendant is generic, or when the list is empty. It stays absent when any arm
uses an `and`, `not`, property, recursive, relational, list, or `var` pattern.
The fix title names the SS019 conflict, because a switch with no default label
trips that rule.

A `var` arm binds the case value, so the fix stays absent for it and the arm
needs a manual edit. A guarded discard arm keeps the guard on the arm, so the
fix stays absent for it too.

```csharp
// Before (warns)
var text = result switch
{
    Greeting greeting => greeting.Message,
    GreetingError error => error.Message,
    _ => "Unknown result."
};

// After
var text = result switch
{
    Greeting greeting => greeting.Message,
    GreetingError error => error.Message,
    null => "Unknown result."
};
```

### E128221: Union case read outside a pattern match

Ships in the Roslyn 5.12 build, so it needs the .NET SDK 11.0 or later.

Flags a `Value` read on a union expression and a cast of a union expression to
a case type. A `Value` read boxes the case and skips the case set, and a cast
trusts the runtime state instead of the type system. A case pattern reads the
value without boxing and stays checked against the case list. A
compiler-declared union exposes no `TryGetValue` member, so the pattern is the
only checked read.

A member access whose receiver is not a union stays silent, so a
`Dictionary<K,V>.Values` read or a `Task` result never reports.

No code fix. The rewrite changes control flow, so the developer writes the
pattern.

```csharp
// Before (warns)
if (result.Value is Greeting greeting) { }
var cast = (GreetingError)result;

// After
if (result is Greeting greeting) { }
if (result is GreetingError error) { }
```

### E128222: Path.Combine of a root and a run-time leaf

Flags `Path.Combine(root.FullName, leaf)` when the leaf arrives at run time and no containment check consumes the join. A leaf from a caller can hold a separator, a parent reference, or a rooted prefix. The join then returns a path outside the root directory.

A constant leaf stays silent. An interpolated string whose holes are all numeric stays silent. A leaf from the namer family stays silent: `GetFileName`, `GetFileNameWithoutExtension`, `GetRandomFileName`, `GetTempFileName`, `ChangeExtension`, `SanitizeFileName`, and `ToKebabCase`.

A guard call silences the report only when it receives the join itself, or a local or field that the join reaches through an assignment. The guard family is `IsInside`, `ValidateDomainPath`, and `ResolveInside`. An unrelated guard call in the same method does not silence the report. E128161 covers a constant segment that is rooted or climbs. This rule covers the run-time leaf.

The code fix rewrites the one shape `new FileInfo(Path.Combine(root.FullName, leaf))` to `FilePathContainment.ResolveInside(root, leaf)` and adds `using Example.Core;`. It never calls `Path.GetFileName` on the leaf, because flattening a multi-segment leaf retargets the read or the delete. The fix stays absent when the target cannot resolve `Example.Core.FilePathContainment` or when the join does not feed a `FileInfo` construction.

```csharp
// Before (warns)
var file = new FileInfo(Path.Combine(root.FullName, callerName));

// After
var file = FilePathContainment.ResolveInside(root, callerName);
```

### E128223: Hand-rolled child-process capture

Flags a process launch that redirects a standard stream, reads the stream with `ReadToEnd` or `ReadToEndAsync`, and then waits for exit. `Process.RunAndCaptureText` and `Process.RunAndCaptureTextAsync` return the standard output, the standard error, and the exit status in one call.

The rule binds the redirect flag to the process through the start info member, a start info local passed to `Process.Start`, a start info assigned to the process, or a process object initializer. A redirect on another process, a read on another process, or a read after the wait stays silent.

A launch that redirects standard input stays silent, because the caller interacts with the child. A line read stays silent, because the caller stops early. The rule carries no code fix, because the replacement changes the error handling around the launch.

```csharp
// Before (warns)
using var process = Process.Start(new ProcessStartInfo(file)
{
    RedirectStandardOutput = true,
    RedirectStandardError = true,
    UseShellExecute = false
});
string output = process.StandardOutput.ReadToEnd();
string error = process.StandardError.ReadToEnd();
process.WaitForExit();

// After
var result = Process.RunAndCaptureText(new ProcessStartInfo(file)
{
    RedirectStandardOutput = true,
    RedirectStandardError = true,
    UseShellExecute = false
});
string output = result.StandardOutput;
string error = result.StandardError;
int exitCode = result.ExitStatus.ExitCode;
```

### E128224: MemoryStream wraps a read-only source

Flags a `MemoryStream` that wraps a string or a byte array and is read only. `StringStream` wraps the string without a copy, and `ReadOnlyMemoryStream` wraps the bytes without a copy.

The rule reads one method body. A write call, an assignment or increment to a settable member such as `Position`, a buffer read through `ToArray`, an unknown consumer, a return, or a store into another member keeps the report silent, because the target types reject a write. A compression wrapper (`GZipStream`, `DeflateStream`, or `BrotliStream`) counts as a consumer only when it is constructed with `CompressionMode.Decompress`, because a compress mode or a missing mode writes to the inner stream. The rule carries no code fix for the same reason.

```csharp
// Before (warns)
using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
using var reader = new StreamReader(stream);

// After
using var stream = new StringStream(text, Encoding.UTF8);
using var reader = new StreamReader(stream);
```

### E128225: Abstract base with members is a closed hierarchy

Flags an internal `abstract` class that declares members while every type that derives from it lives in the same assembly. The `closed` modifier implies abstract, so a base that declares abstract members keeps them, and the compiler reports `CS8509` on a switch that misses a leaf.

The memberless base belongs to E128219. A public base stays silent, because an assembly outside the compilation may derive from it. An assembly that grants a friend `InternalsVisibleTo` access stays silent for the same reason. A record declaration stays silent, because the compiler synthesizes members from the parameter list and the equality contract.

The code fix replaces the `abstract` modifier with `closed`.

```csharp
// Before (warns)
internal abstract class Shape
{
    internal abstract int Area();
}

// After
internal closed class Shape
{
    internal abstract int Area();
}
```

### E128226: Comparer set built by a loop

Flags a `HashSet<T>` that a comparer constructor creates and a later loop fills. The collection expression `[with(StringComparer.X), .. items]` passes the comparer as an argument and fills the set in one statement.

A collection initializer, a field declaration, a set that escapes to another method, and an `Add` call outside the loop keep the report silent. An `Add` call directly in the loop body whose result flows anywhere also stays silent. An `Add` result that gates control flow makes the set a dedup gate, and the collection expression cannot express it.

The code fix rewrites the declaration and the fill loop into the collection expression. It applies when the loop body is exactly the `Add` call with the iteration variable, and the loop is a later sibling of the declaration. It declines an `Add` inside a lambda, a `while` or `for` fill, and a compiler below C# 15. The rule also registers only on C# 15 or later, because the suggested syntax is unavailable below C# 15.

```csharp
// Before (warns)
var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (var item in items)
{
    set.Add(item);
}

// After
HashSet<string> set = [with(StringComparer.OrdinalIgnoreCase), .. items];
```

### E128227: HTTP body read without a size bound

Flags four body reads that buffer the whole body with no cap: `HttpContent.ReadAsStringAsync`, `HttpContent.ReadAsByteArrayAsync`, `HttpClient.GetStringAsync`, and `HttpClient.GetByteArrayAsync`. An untrusted server can answer with a body large enough to exhaust the heap.

The rule resolves the read and the bound by symbol, not by name. A bound must precede the read. For an `HttpContent` read, a bound is a resolved `HttpContent.LoadIntoBufferAsync` call with the `long` cap overload, with or without a trailing `CancellationToken`, or a null-safe `ContentLength` comparison on the same content chain. A plain greater-than guard does not bound the read, because `ContentLength` is `null` for a chunked response and the guard passes through. A `MaxResponseContentBufferSize` setting does not bound a direct content read, because it caps the client buffer only. An in-memory content type (`StringContent`, `ByteArrayContent`, `ReadOnlyMemoryContent`, `JsonContent`) needs no bound, because its size is already known.

For an `HttpClient` read, a bound is a `MaxResponseContentBufferSize` write on the same client chain in the read scope. The write is an assignment or an object initializer on a local client, explicit or target-typed. The write must precede and dominate the read. A bound that the client reassigns before the read does not count, and a bound inside a `try` block does not dominate the read. A client configured in a composition root needs a bound in the read scope. A suppression at the read site also silences the rule. The code fix covers `HttpContent` reads only, so the `HttpClient` shape carries no fix.

The code fix inserts `await content.LoadIntoBufferAsync(cap);` before the statement that reads the body. The cap comes from the `e128_http_body_max_bytes` option, which defaults to 134,217,728. An oversized body then throws instead of exhausting the heap. The fix declines several shapes. It skips a read outside an awaited context, an underivable receiver chain, a field initializer, and an already bounded read. An `HttpClient` read gets no fix. It offers no fix-all.

```csharp
// Before (warns)
var json = await response.Content.ReadAsStringAsync(cancellationToken);

// After option 1: cap the buffer load.
await response.Content.LoadIntoBufferAsync(MaxBodyBytes, cancellationToken);
var json = await response.Content.ReadAsStringAsync(cancellationToken);

// After option 2: fail closed when ContentLength is unknown.
if (response.Content.Headers.ContentLength is not > MaxBodyBytes)
{
    throw new InvalidOperationException("Response body is too large.");
}

var json = await response.Content.ReadAsStringAsync(cancellationToken);
```

```csharp
// Before (warns)
var status = await client.GetStringAsync(statusUri, cancellationToken);

// After
using var response = await client.GetAsync(statusUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
var length = response.Content.Headers.ContentLength;
if (!response.IsSuccessStatusCode || length is null or > MaxStatusBytes)
{
    throw new InvalidOperationException("Response body is too large.");
}

var status = await response.Content.ReadAsStringAsync(cancellationToken);
```

### E128228: Token validation flag set to constant false

Flags a `TokenValidationParameters` flag assigned a literal `false`. Five flags default to `true`, so a literal `false` disables the check with no build warning and no runtime warning. The token handler then accepts a token that the caller believes it rejects.

`ValidateIssuerSigningKey` defaults to `false`. The rule reports that flag with a distinct message, because the assignment matches the default value.

The rule resolves the property symbol against `TokenValidationParameters` and reports only a literal `false`. A value read from configuration or a variable stays silent. The rule carries no code fix, because the safe value depends on the deployment.

```csharp
// Before (warns)
var parameters = new TokenValidationParameters
{
    ValidateIssuer = false,
    ValidateAudience = false,
};

// After
var parameters = new TokenValidationParameters
{
    ValidateIssuer = true,
    ValidateAudience = true,
};
```

### E128229: Middleware binds the Func<Task> next delegate

Flags an inline `Use` middleware whose second parameter is a `Func<Task>`. The `app.Use((context, next) => ...)` overload allocates a `Func<Task>` closure on every request. The `RequestDelegate` overload passes the same delegate with no allocation.

The rule reports only when every use of `next` is a call with no argument, at least one such call exists, and the lambda never reassigns the context parameter. The fix changes the parameter type to `RequestDelegate` and passes the context to every call. The rule also accepts the manual `IApplicationBuilder.Use` overload, not only the extension method.

```csharp
// Before (warns)
app.Use(async (HttpContext context, Func<Task> next) =>
{
    await next();
});

// After
app.Use(async (HttpContext context, RequestDelegate next) =>
{
    await next(context);
});
```

### E128230: Static files served through the runtime pipeline

Flags `app.UseStaticFiles()` with no argument. The call runs a request-time middleware. `MapStaticAssets` serves a build-time manifest with precompressed variants and ETags.

The rule registers only when the compilation declares `MapStaticAssets`, so a target framework without the endpoint mapping API gets no report. A call that passes `StaticFileOptions` stays silent, because the rewrite moves the call into the endpoint mapping section. The rule carries no code fix, because a Razor app also changes how it references the assets.

```csharp
// Before (warns)
app.UseStaticFiles();

// After
app.MapStaticAssets();
```

### E128231: Split result enumerated without a stored array

Flags a `foreach` that enumerates a `string.Split` result with a `char` or constant-string separator. The call allocates one array and one string per part. `MemoryExtensions.Split` yields `Range` values over the same string with no allocation.

The rule reports the loop. The fix changes the source to `source.AsSpan().Split(separator)` and reads each part as a slice of the span. The fix applies only when every read of the part is a length, an element access, or a constant-string comparison, and the receiver is a name chain. A loop that passes the part to a method or parses it stays reported with no fix, because `Parse` takes a `ReadOnlySpan<char>` only with an explicit format provider.

```csharp
// Before (warns)
foreach (string part in line.Split(','))
{
    total += part.Length;
}

// After
foreach (var part in line.AsSpan().Split(','))
{
    total += line.AsSpan()[part].Length;
}
```

### E128232: The dynamic keyword defeats compile-time type checking

Flags the `dynamic` keyword in a type position. Dynamic dispatch defers every member check to the runtime binder, and the shape blocks trimming and AOT. A concrete type restores compile-time checking.

The rule reads the syntax position through the language grammar, so it covers locals, parameters, return types, lambda return types, generic arguments, casts, and `is` expressions. A semantic gate compares the bound type against the builtin dynamic type, so a user-defined type named `dynamic` stays silent. The rule carries no code fix, because the replacement type carries application intent.

```csharp
// Before (warns)
dynamic payload = Parse(body);
return payload.Value;

// After
JsonNode payload = Parse(body);
return payload["Value"];
```

### E128233: Parallel.For runs one delegate per item

Flags a three-argument `Parallel.For(from, to, body)` over an `int` or `long` range whose synchronous body holds no loop and no await. The runtime invokes one delegate per index. A range partition invokes one delegate per chunk. The body may take the item alone or the item and a `ParallelLoopState`.

The fix rewrites the call to `Parallel.ForEach(Partitioner.Create(from, to), range => ...)` with the original body inside a `for` loop over the range, and adds `using System.Collections.Concurrent;` when absent. It handles positional and named arguments, a lambda body, and a method group. An async body binds as async void, so the rule reports it with the `Parallel.ForEachAsync` remedy and offers no fix. The rule stays silent on a body that mutates its item parameter, a body that already loops or uses the name `range`, the `For<TLocal>` overload, and a user-defined `For`.

```csharp
// Before (warns)
Parallel.For(0, items.Count, i => Work(items[i]));

// After
Parallel.ForEach(Partitioner.Create(0, items.Count), range =>
{
    for (int i = range.Item1; i < range.Item2; i++)
    {
        Work(items[i]);
    }
});
```

### E128234: A FileStream position is shared across parallel readers

Flags a `FileStream` that a `Parallel.For`, `Parallel.ForEach`, or `Parallel.Invoke` body captures. The stream keeps one file position, so parallel workers move that position at the same time and read the wrong bytes.

The rule resolves `Parallel` and `FileStream` by symbol, so user types with the same names stay silent. A stream opened inside the body is a per-worker stream and stays silent. The rule carries no code fix, because the remedy moves the read helper to `File.OpenHandle` and `RandomAccess.Read` at an explicit offset, and that change crosses a helper boundary.

```csharp
// Before (warns)
using FileStream stream = File.OpenRead(path);
Parallel.ForEach(offsets, offset => ReadAt(stream, offset));

// After
using SafeFileHandle handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read);
Parallel.ForEach(offsets, offset => RandomAccess.Read(handle, buffer, offset));
```

### E128235: Readonly field re-read inside a loop

Flags a loop that reads a `readonly` array field of the enclosing type once per iteration. A local copy declared before the loop lets the JIT drop the repeated field load and the bounds check.

The fix inserts one local before the loop and rewrites the field references inside that loop only. The local name derives from the field name and falls back to a suffix on a collision. The rule stays silent on a mutable field, because a concurrent writer could change it and the copy would hide the change. A nested loop stays silent, because the outermost fix rewrites the whole cluster.

```csharp
// Before (warns)
for (int i = 0; i < _items.Length; i++)
{
    total += _items[i];
}

// After
int[] items = _items;
for (int i = 0; i < items.Length; i++)
{
    total += items[i];
}
```

### E128236: A test waits a fixed delay instead of a signal

Flags a test method that waits a fixed time: `Thread.Sleep`, `SpinWait.SpinUntil`, or a `Task.Delay` over a literal duration with no cancellation token. A fixed delay wastes CI time and still flakes, because the code under test does not signal completion on a fixed schedule.

A delay inside a loop stays silent, because E128211 owns the loop case. A delay with a token or a computed duration stays silent. The rule reads xUnit test methods only in the first release. The rule carries no code fix, because the signal the test should await carries application intent.

```csharp
// Before (warns)
await Task.Delay(500);
Assert.Equal(3, counter.Value);

// After
await signal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
Assert.Equal(3, counter.Value);
```

### E128237: A test is disabled outside the xUnit Skip form

Flags a test that a mechanism other than the xUnit `Skip` argument disables. E128168 owns the `Skip` reason. This rule owns the two foreign forms: an NUnit or MSTest `[Ignore]` attribute, and a test method inside a literal `#if false` region.

An `[Ignore("reason")]` whose reason matches `e128_tracked_ref_pattern` stays silent, so a tracked skip keeps its owner and its close date. An `[Ignore]` with no argument reports. A test inside `#if false` reports at every site, because that form carries no reason. A condition the analyzer cannot decide, and an `#else` or `#elif` branch, stay silent. The rule carries no code fix, because re-enabling a test needs intent the tree does not carry.

```csharp
// Before (warns)
[Test]
[Ignore("flaky on CI")]
public void WritesTheRegistryValue() { }

// After
[Fact]
public void WritesTheRegistryValue() { }
```

### E128238: Array compared by reference

Flags `==`, `!=`, and `Equals` on two single-rank arrays whose element type is not `byte`. The operators compare the array identity, so two arrays with equal contents never compare equal.

The fix rewrites the comparison to `Enumerable.SequenceEqual` and adds `using System.Linq;` when absent. An inequality becomes a negated call. The rule stays silent on a null test, on a multi-dimensional array, and on a `byte[]` sentinel check. A multi-dimensional array implements no generic sequence, so the fix cannot repair it.

```csharp
// Before (warns)
if (left == right) { }

// After
if (Enumerable.SequenceEqual(left, right)) { }
```

### E128239: Stream.Read count is discarded

Flags a `Stream.Read` call used as a statement when a later statement in the same block reads the buffer. A stream can return fewer bytes than the buffer length, so the later read consumes stale bytes.

The rule stays silent when the count is stored, when the buffer is not read later, and when the buffer is reassigned first. A lambda and a local function body stay out, because statement order does not describe when they run. The rule carries no code fix, because the correct count handling depends on the caller's intent.

```csharp
// Before (warns)
stream.Read(buffer, 0, buffer.Length);
Use(Encoding.UTF8.GetString(buffer));

// After
var read = stream.Read(buffer, 0, buffer.Length);
Use(Encoding.UTF8.GetString(buffer, 0, read));
```

### E128240: Blocking call inside a lock

Flags `Thread.Sleep`, a `File` call, a blocking `Stream` member, and the synchronous `DbCommand` execute family inside a `lock` body. The lock stays held for the whole call.

A `MemoryStream` member stays silent because it completes without I/O. A nested lock reports its own calls, and a lambda or local function body stays out. The rule carries no code fix, because the remedy moves the work outside the lock, or switches to an asynchronous primitive.

```csharp
// Before (warns)
lock (_gate)
{
    _cache = File.ReadAllText(path);
}

// After
var text = File.ReadAllText(path);
lock (_gate)
{
    _cache = text;
}
```

### E128241: CORS wildcard with credentials

Flags one `CorsPolicyBuilder` chain that calls both `AllowAnyOrigin` and `AllowCredentials`, in either order. A browser rejects a credentialed request to a wildcard origin, so the policy cannot work as written. It also states an intent to trust every origin with credentials.

The rule resolves `Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicyBuilder`, so it stays silent without an ASP.NET Core reference. It reports the chain once, at the `AllowAnyOrigin` call. A `SetIsOriginAllowed` lambda that returns `false` on any path is a real origin filter, so that chain stays silent. The rule carries no code fix, because the remedy needs the allowed origin list.

```csharp
// Before (warns)
builder.AllowAnyOrigin().AllowCredentials();

// After
builder.WithOrigins("https://example.test").AllowCredentials();
```

### E128242: Antiforgery missing on a state-changing action

Flags an MVC action with `[HttpPost]`, `[HttpPut]`, `[HttpPatch]`, or `[HttpDelete]` and no antiforgery validation on the method or its containing type.

`[ValidateAntiForgeryToken]` and `[AutoValidateAntiforgeryToken]` clear the report. `[IgnoreAntiforgeryToken]` is an explicit opt-out. A type marked `[ApiController]` stays silent, because a token-authenticated API is not a cookie CSRF surface. The fix adds `[ValidateAntiForgeryToken]` and the MVC using.

```csharp
// Before (warns)
[HttpPost]
public void Save() { }

// After
[ValidateAntiForgeryToken]
[HttpPost]
public void Save() { }
```

### E128243: Span over a list invalidated by a later mutation

Flags a `CollectionsMarshal.AsSpan(list)` local that is read after a call which can reallocate the list. The old span points at memory the list no longer owns.

The rule reports the mutating call. It covers `Add`, `AddRange`, `Clear`, `EnsureCapacity`, `Insert`, `InsertRange`, `Remove`, `RemoveAll`, `RemoveAt`, `RemoveRange`, `Reverse`, `Sort`, `TrimExcess`, and `CollectionsMarshal.SetCount`. A read before the mutation, a mutation of another list, and an index assignment stay silent. The rule carries no code fix, because the span must be reacquired at the right point.

```csharp
// Before (warns)
var span = CollectionsMarshal.AsSpan(list);
list.Add(value);
Use(span);

// After
list.Add(value);
var span = CollectionsMarshal.AsSpan(list);
Use(span);
```

### E128244: Zero guard after the division

Flags a zero comparison on a divisor that an earlier statement already divided by. An integer or decimal divide by zero throws before the guard runs.

The rule covers `==`, `!=`, integer division, modulo, and compound assignment. A guard before the division, a floating-point division, and a property divisor stay silent. The rule carries no code fix, because reordering the guard changes control flow.

```csharp
// Before (warns)
var result = value / divisor;
if (divisor == 0) { return 0; }

// After
if (divisor == 0) { return 0; }
var result = value / divisor;
```

### E128245: Enum cast outside the member set

Flags a constant integral-to-enum cast whose value matches no declared member. A runtime operand stays silent.

A `[Flags]` enum stays silent, because any bit combination is valid. An alias value stays silent. A test compilation stays silent, because a validator test builds an undefined value on purpose. The rule carries no code fix, because the intended member depends on intent.

```csharp
enum Status { None = 0, Ready = 1, Busy = 2 }

// Before (warns)
var status = (Status)7;

// After
var status = Status.Ready;
```

### E128246: Flags member value is not a power of two

Flags a `[Flags]` enum member with a multi-bit value that does not name its combination. A member should own one bit. `ReadWrite` and `All` name their combinations.

The rule stays silent on a zero or negative value, on a single-bit member, and on a non-flags enum. It carries no code fix, because the intended bit depends on intent.

```csharp
[Flags]
enum Permission
{
    None = 0,
    Read = 1,
    Write = 2,
    Execute = 3   // warns
}
```

### E128247: Readonly field of a mutable struct

Flags a `readonly` field whose type is a mutable struct. The compiler copies the whole struct out of the field before every member call.

A `readonly struct` type, a primitive, an enum, a tuple, a ref struct, and a struct with no mutable instance member stay silent. The rule carries no code fix, because the answer is to make the struct readonly or to change where the value lives.

```csharp
struct Counter { public int Value; public void Increment() => Value++; }

// Before (warns)
private readonly Counter _counter = default;

// After
private Counter _counter = default;
```

### E128248: Floating-point loop counter

Flags a `for` loop whose counter is a `float` or `double`. A floating-point step accumulates representation error, so the terminal comparison can miss or overshoot.

The rule reads a declared counter, a counter assigned in the initializer, and a counter that appears only in the incrementor. A `decimal` counter stays silent. The rule carries no code fix, because an integer counter or a different termination condition depends on the loop.

```csharp
// Before (warns)
for (double d = 0; d < 1; d += 0.1) { }

// After
for (var i = 0; i < 10; i++) { }
```

### E128249: Array regrown inside a loop

Flags `Array.Resize` in a loop body and `Enumerable.Concat` whose sequence is assigned back to the same variable. Every iteration reallocates and copies, so the loop costs quadratic time.

A call outside a loop, a lambda body, and a `Concat` assigned to a different variable stay silent. The rule carries no code fix, because a presized array or a builder depends on the loop.

```csharp
// Before (warns)
for (var i = 0; i < items.Length; i++)
{
    Array.Resize(ref buffer, buffer.Length + 1);
}

// After
var buffer = new List<byte>(items.Length);
for (var i = 0; i < items.Length; i++)
{
    buffer.Add(items[i]);
}
```

### E128250: Dead store to a private field

Flags a simple assignment to a private field that a later statement in the same block overwrites before any read. The first value is never observable.

The rule clears its tracked writes at any call, object creation, or control-flow statement, because those can read the field or skip the next write. A read clears the field's tracked write. The final write of a block stays silent, because the field lives after the method returns. A compound assignment and a field another type declares stay out. The rule tracks only an unqualified or `this.` target, so a store through another instance neither pairs with a `this` store nor reports.

The code fix deletes the dead store when its right side is a literal, an identifier, or a field access. A right side that reads a property or indexer can carry a side effect and keeps the manual decision.

```csharp
// Before (warns)
_value = 1;
_value = 2;

// After
_value = 2;
```

### E128251: Loop with no exit path

Flags `while (true)`, `for (;;)`, and `do ... while (true)` when the body has no local exit. A `break` that targets the loop, a `return`, a `throw`, a `goto`, and a `yield break` count. A `break` in a nested loop or switch targets the inner construct and does not count.

`Environment.Exit`, `Environment.FailFast`, and `ThrowIfCancellationRequested` also count. A lambda and a local function body stay out. The rule carries no code fix, because the intended exit condition or cancellation source belongs to the caller.

```csharp
// Before (warns)
while (true)
{
    Work();
}

// After
while (!cancellationToken.IsCancellationRequested)
{
    Work();
}
```

### E128253: Struct dictionary or set key without `IEquatable<T>`

Flags a `Dictionary<TKey, TValue>`, `HashSet<T>`, or `ConcurrentDictionary<TKey, TValue>` created with the default equality comparer where the key is a source struct that does not implement `IEquatable<T>`.

`EqualityComparer<T>.Default` falls back to an object comparer for such a key. Each hash and equality test then boxes the key. Add `IEquatable<T>` to the struct, or pass a comparer that avoids boxing.

The report stays silent when the key comes from metadata, implements `IEquatable<T>`, or the creation passes an `IEqualityComparer<T>` argument. It also stays silent for an enum key, because the runtime compares an enum through its underlying value without boxing. A value tuple key also stays silent, because a tuple type implements `IEquatable` of its underlying tuple type. A collection expression that fills a set reaches no object creation, so that form is outside the rule. The rule carries no code fix, because the remedy adds a member to the key type.

```csharp
struct Point
{
    public int X;
    public int Y;
}

// Before (warns)
var points = new Dictionary<Point, string>();

// After
readonly record struct Point(int X, int Y);
var points = new Dictionary<Point, string>();
```

### E128254: Do not write a static readonly field through reflection

Flags a `FieldInfo.SetValue` or `SetValueDirect` call whose field is a static readonly field of a type outside the framework.

The field resolves through several forms. The receiver is a `GetField` call on `typeof(T)`, on `value.GetType()`, or on a `Type` local that resolves to either. The receiver is also a `FieldInfo` local initialized or assigned once from that call, and the assignment must run before the write. A null-conditional call is read the same way. A `FieldInfo` that arrives from a parameter stays silent.

The rule reads the `BindingFlags` argument. A flag set must fold to a constant. A literal flag set and a `const BindingFlags` field must name `Static`, and they must name `Public` for a public field or `NonPublic` for a nonpublic field. A flag set held in a runtime local stays silent. A `GetField` call with no flag argument searches public fields only.

The runtime inlines a static readonly field into every reader. A reflective write can reach a non-inlined reader and miss each inlined one.

No code fix. Make the field a mutable static, or pass the value to each reader.

### E128255: Use `TensorPrimitives` instead of an element-wise loop

Flags an indexed `for` loop whose single assignment writes `destination[i] = <expr>`. Each operand is a `float` or `double` array, `Span<T>`, or `ReadOnlySpan<T>` with a plain `name[i]` access. The loop must count from zero with `i++` and stop at `< source.Length`, where the bound is a source and never the destination.

The binary span shape covers `a[i] + b[i]`, `a[i] * b[i]`, `a[i] / b[i]`, and `a[i] % b[i]`. All three element types must be equal and must be `float` or `double`. The loop bound must be the length of one of the two sources. `TensorPrimitives` reads the first source for its length and requires equal source lengths, so the fix passes the bound owner first. It slices the second source to the length of the first source, so a longer second source does not throw. A bound on the destination stays silent, because the rule cannot prove that the destination is at least as long as both sources.

The unary shapes map one source to one destination. `destination[i] = source[i] + 1` and `destination[i] = source[i] - 1` map to `Increment` and `Decrement` when the numeric one sits on the right. A one-argument `Math` or `MathF` call such as `MathF.Asin(source[i])`, `Math.Sin(source[i])`, or `Math.Abs(source[i])` maps to the matching `TensorPrimitives` member when the compilation declares it. `Math.Round(source[i])` maps to the two-argument `Round`; `Math.Round(source[i], digits)` maps to `Round(source, digits, MidpointRounding.ToEven, destination)`; and the three-argument form keeps its mode argument. The element must be `float` or `double` and the source and destination element types must be equal. `destination[i] = Math.Clamp(source[i], min, max)` and its `MathF` form map to `Clamp` when `min` and `max` are scalar expressions. Each scalar bound reads only literals, locals, parameters, and fields, with no loop index reference and no increment or decrement expression. `destination[i] = float.IsNaN(source[i])` and its `double` form map to `IsNaN`, with a `bool` destination.

`destination[i] = (TTo)source[i]` maps to `ConvertTruncating` for a `float` or `double` source and an integral destination. The integral set is `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, and `ulong`. `destination[i] = BitOperations.LeadingZeroCount(...)` maps to `LeadingZeroCount` for an `int`, `uint`, `long`, or `ulong` source and an equal destination element type. A signed source casts the element to `uint` or `ulong` inside the call, and the assignment may cast the result back to the destination type. `destination[i] = BitOperations.IsPow2(source[i])` maps to `IsPow2` for those integer sources and a `bool` destination.

The rule stays silent when the body holds more than one statement, when an index carries an offset, and when an operand is not an element access. It also stays silent when the loop bound belongs to the destination. The compilation must have `System.Numerics.Tensors` with a matching `TensorPrimitives` member. A non-generic overload matches directly, and a generic overload matches after construction with the operation type arguments.

The fix emits `TensorPrimitives.Add(a, b.AsSpan(0, a.Length), destination);` for two sources. For one source it emits `TensorPrimitives.Increment(source, destination);` or the matching member. For `Clamp` it emits `TensorPrimitives.Clamp(source, min, max, destination);`. The `Clamp` fix assumes `min <= max`: `Math.Clamp` throws for an inverted range, while `TensorPrimitives.Clamp` on `float` or `double` computes `Min(Max(x, min), max)`. It adds the `System` and `System.Numerics.Tensors` using directives.

The fix applies only when every span operand, every source and the destination, is an array. Two arrays cannot overlap partially, while spans can, and `TensorPrimitives` then gives undefined results. A span operand keeps the diagnostic and offers no fix.

`SoftMax` stays silent. A softmax loop needs a maximum pass, an exponential pass with a running sum, and a normalization pass. A single-assignment `destination[i] = MathF.Exp(source[i]) / sum` loop is equivalent only when `sum` already holds the shifted exponential sum, and the matcher cannot prove that. `DivRem` also stays silent. The manual shape writes two destinations per iteration, for example `q[i] = a[i] / b[i]` and `r[i] = a[i] % b[i]`. This rule requires one assignment per body and its fix emits one call.

### E128256 &mdash; Local filesystem path passed to a logger call

Flags `FileInfo.FullName`, `DirectoryInfo.FullName`, or `Path.GetFullPath(...)` passed to an `ILogger` call or a `[LoggerMessage]` argument. A log entry outlives the request, so a full path leaks the local directory layout.

The rule also flags a `FileSystemInfo` passed directly or in an interpolation hole, a `FileSystemInfo.ToString()` argument, and a local staged from a path, when the local is the argument itself. A path reduced by `Path.GetFileName`, `Path.GetFileNameWithoutExtension`, `Path.GetRelativePath`, or `Path.GetExtension` stays silent. It stays silent on an exception message, on a file name, on `nameof`, and on a transformed local such as `Path.GetFileName(local)`. It does not follow a `LoggerMessage.Define` delegate.

The fix replaces `.FullName` with `.Name` only when the access is a direct argument of the logger call. A staged local offers no fix, because the local can feed other code. The `Path.GetFullPath` form offers no fix, because the replacement depends on the value.

### E128257 &mdash; Bound options property is not public

Flags a property that is not public on a type bound by `AddOptions<T>().Bind(...)`, `AddOptions<T>().BindConfiguration(...)`, or `services.Configure<T>(...)`. The binder and `ValidateDataAnnotations()` read public instance properties only, so a non-public property keeps its default value and ignores the configuration key. The rule also flags a public property with a non-public getter. It stays silent when the registration passes an `Action<BinderOptions>` that sets `BindNonPublicProperties`. No code fix, because making a private property public changes the API.

### E128258 &mdash; Service lookup throws a generic exception with no key

Flags `Enumerable.First` and `Enumerable.Single` whose receiver is `GetServices<T>()` or `GetKeyedServices<T>(key)`, directly or through `Where`. The static call form `Enumerable.First(provider.GetServices<T>())` also reports. The failure reads `Sequence contains no matching element` and names no key. The rule suggests `FirstOrDefault` or `SingleOrDefault` plus an exception that names the missing service. No code fix, because the message needs the key.

### E128259 &mdash; Type name is the plural of a sibling type

Flags a type whose name is the plural of a sibling type in the same namespace, when the type is not a collection. An operation type named `FetchCommands` beside `FetchCommand` reads as a collection of the sibling. Default severity is **Info**. No code fix, because a rename spans the solution.

### E128260 &mdash; Retained memory is read after its owner is disposed

Flags a `Memory<T>` local assigned from `owner.Memory` or `owner.Memory.Slice(...)` inside a `using` statement, then read after the statement ends. The owner returns its buffer on dispose, so the retained slice can read memory that another caller has reused. No code fix.

The rule reads the `using` form and a local declared before the statement. It stays silent when the read sits inside the using scope, when the owner is not an `IMemoryOwner<T>` or `MemoryManager<T>`, and when the local is overwritten with a fresh value (`.ToArray()`, `default`, a literal, or a creation expression) before the read. An `out` argument and a deconstruction count as writes.

### E128261 &mdash; Byte-wise access of a padded struct

Flags `MemoryMarshal.AsBytes`, `MemoryMarshal.Cast`, `Unsafe.As`, `Unsafe.Copy`, `Buffer.BlockCopy`, and `Marshal.StructureToPtr` when the source struct carries explicit-layout padding. The rule computes the padding from the `[FieldOffset]` values and the declared `Size`. No code fix, because the layout change belongs to the author.

The rule reads `LayoutKind.Explicit` only. It does not read the `Pack` value. A sequential layout, a nested struct field, and a pointer or `bool` field stay silent.

### E128262 &mdash; IHttpContextAccessor injected into a plain service

Flags an `IHttpContextAccessor` constructor parameter on a type that is not a middleware, an MVC or Razor Pages filter, an authorization handler, a Blazor component, or an `IHostedService`. The accessor hides a dependency on the ambient request and returns null outside a request. Default severity is **Info**. No code fix.

### E128263 &mdash; Containment test compares a root with no directory separator

Flags `string.StartsWith` where the receiver is a resolved path and the root argument carries no trailing directory separator. A resolved receiver is a `Path.GetFullPath(...)` call, a `FileSystemInfo.FullName`, or a local initialized from either. Without the separator, a sibling whose name extends the root passes the test: `/var/app/uploads_evil` matches `/var/app/uploads`.

The rule reads only declarations in the same syntax tree as the test. A root that is declared in another file, or that another part of a partial type mentions by name, counts as unverified and reports. A caller trace covers private methods only.

The rule stays silent when the argument or an earlier assignment appends `Path.DirectorySeparatorChar` or `Path.AltDirectorySeparatorChar`, when the argument is a constant or static readonly field with a constant initializer that ends with a separator, and when the receiver is not a resolved path. It also stays silent when a `+=` assignment guarded by a separator test appends one, including an else branch that does not write the root, when a guarded conditional selects the bare root or the appended root, and when every caller of a local helper passes a safe root.

The fix wraps the root with `Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar` and adds `using System.IO;`. The fix is absent when the target framework has no `Path.TrimEndingDirectorySeparator`.

### E128264 &mdash; Overlapping alternatives in a repeated group

Flags a `[GeneratedRegex]` pattern whose quantified group has a top-level alternation where two branches can match the same first text, such as `^(a|ab)+$`. Branches that are plain literals overlap only when one is a prefix of the other, so `&amp;|&lt;` stays silent. A leading anchor such as `\b` is skipped, and an optional leading atom also counts the atom after it. The engine then tries every split of the shared prefix. An atomic group `(?>a|ab)+` stays silent, because it already prevents the split. No code fix: the safe branch order depends on the language the pattern accepts.

### E128265 &mdash; Non-constant regex pattern with no timeout

Flags a `Regex` constructor or a static `Regex.Match`, `Matches`, `IsMatch`, `Count`, `EnumerateMatches`, `Replace`, `Split`, or `EnumerateSplits` call when the pattern is not a constant, is not a `Regex.Escape` result, and is not a `static readonly` literal field, the call passes no `TimeSpan`, and the options carry no `NonBacktracking`. A constant pattern is owned by E128123 and MA0110, which force `[GeneratedRegex]`. No code fix, because the caller chooses between escaping, validation, and a timeout.

### E128266 &mdash; Certificate chain result ignored or policy weakened

Flags a bare `X509Chain.Build(...)` statement, a `VerificationFlags` value that sets `AllowUnknownCertificateAuthority`, `IgnoreNotTimeValid`, `IgnoreWrongUsage`, or `IgnoreCtlNotTimeValid`, and a `RevocationMode.NoCheck` assignment. The rule also flags an `|=` assignment, an object initializer, and any other nonzero `VerificationFlags` value. A `Build` result that feeds a branch or a return stays silent. So does a later read of `ChainStatus` on the same chain when that read gates a return or a throw. A read that only logs the status no longer suppresses the report.

The code fix replaces a constant weakening with `X509VerificationFlags.NoFlag` and deletes an `|=` statement. It offers no fix for the `RevocationMode.NoCheck` and discarded-`Build` shapes, because offline revocation checking and a handled failure branch can be intentional.

### E128267 &mdash; Decompression loop has no output bound

Flags a read loop over `GZipStream`, `DeflateStream`, `BrotliStream`, or `ZLibStream` that writes into a `MemoryStream` with no comparison against a length, a positive literal, or a named cap. A direct `decompressionStream.CopyTo(memoryStream)` call also reports, because it has no bound. A `ThrowIfGreaterThan` call counts as a bound when its first argument is a running total that the loop increments. A loop that checks `memory.Length` or a `max`/`limit`/`cap`/`bound` value stays silent. The rule reads a `MemoryStream` destination only; a `ZipArchiveEntry` stream and a file destination stay silent.

The code fix introduces a running total before the loop, adds the chunk count after each write, and throws with `ArgumentOutOfRangeException.ThrowIfGreaterThan` past the cap. The cap comes from the `e128_decompression_max_output_bytes` option, which defaults to 1,073,741,824. It offers no fix for the `CopyTo` shape, a write count that is not an identifier or a literal, and a write statement that is not in a statement list, such as the body of a braceless `if`. It offers no fix-all.

### E128268 &mdash; Symmetric key set from a text encoding

Flags a `SymmetricAlgorithm.Key` assignment, an object initializer, or a `CreateEncryptor` or `CreateDecryptor` key argument whose value comes from `GetBytes(...)` on any `Encoding`, directly or through a local. A text encoding carries the low entropy and the structure of the source text, with no salt and no work factor. A key from `RandomNumberGenerator`, `Rfc2898DeriveBytes`, or `HKDF` stays silent. No code fix.

### E128269 &mdash; Declaration syntax read without a syntax tree check

Flags a `SyntaxReference.GetSyntax` call on an element of `ISymbol.DeclaringSyntaxReferences` in two cases. The first case feeds a `SemanticModel` and the containing type never compares a tree (`==`, `!=`, `is`, `Equals`, `ReferenceEquals`, or `GetSemanticModel`). The second case supplies the location argument of `Diagnostic.Create`, because that call rejects a location from a tree outside the compilation; in that case a `Compilation.ContainsSyntaxTree` check also counts as a guard. A `GetSyntax` result that only feeds an `is` type test stays silent. The element comes from a `foreach` variable, an index, `First`, or `FirstOrDefault`. A symbol that is not a local can declare itself in another file, and a `SemanticModel` method throws `ArgumentException` for a node from another tree. The throw shows as AD0001 in the consumer build. A local, parameter, or range variable symbol stays silent, and so does a method with no `SemanticModel` and no context that exposes one. The rule runs only in a compilation that references `Microsoft.CodeAnalysis`. The code fix inserts `if (reference.SyntaxTree != model.SyntaxTree) { continue; }` as the first statement of a `foreach` loop. It registers no fix when two model expressions are in scope or for the index, `First`, and `FirstOrDefault` shapes.

### E128270 &mdash; Rented pooled buffer is never returned

Flags a local variable assigned from `ArrayPool<T>.Rent(...)` when the containing member, local function, or lambda holds no pool `Return` call and no `return` of that variable. The rule reads a declared local only. An inline rent expression, a field assignment, and a custom pool type stay silent. A helper that returns the buffer stays silent only when the same scope also calls `Return`.

The fix wraps the statements after `Rent` in a `try` block and returns the buffer in `finally`. It clears the whole array when the consumer compilation provides `CryptographicOperations`. For unmanaged elements other than `byte`, it uses `MemoryMarshal.AsBytes`.

The fix requires a single local declaration or a standalone assignment to a non-`ref` local. The pool must be `ArrayPool<T>.Shared` or a local or parameter that the block does not write or capture. Later uses of the buffer must stay in the block and consist of element assignments or `Length` reads. The fix declines when a `goto` crosses the wrapped region.

```csharp
// Warns: the buffer stays checked out
var buffer = ArrayPool<byte>.Shared.Rent(32);
buffer[0] = 1;

// Correct
var buffer = ArrayPool<byte>.Shared.Rent(32);
try
{
    buffer[0] = 1;
}
finally
{
    CryptographicOperations.ZeroMemory(buffer);
    ArrayPool<byte>.Shared.Return(buffer);
}
```

### E128271 &mdash; MemoryStream round trip copies a byte array

Flags `new MemoryStream(bytes).ToArray()` when `bytes` is a `byte[]` and the creation carries one argument. `MemoryStream` wraps the array without a copy, and `ToArray` allocates a second array with the same bytes. Use the original array for a read-only view, or `Clone` it when the caller needs an independent copy. A stream held in a local, a creation with more than one argument, and any other `ToArray` source stay silent. The rule reports at warning and carries no code fix, because the copy is sometimes the ownership boundary.

```csharp
// Warns: the copy repeats the array
byte[] copy = new MemoryStream(bytes).ToArray();

// Correct for a read-only view
ReadOnlyMemory<byte> view = bytes;
```

### E128272: Post-Quantum Migration Review

This opt-in rule reports RSA encryption, RSA and ECDSA signing, and ECDH key agreement calls. It suggests `System.Security.Cryptography.MLKem` for key encapsulation and `System.Security.Cryptography.MLDsa` for signatures. The rule reports at warning and is disabled by default. To enable it, add this setting to your `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.E128272.severity = suggestion
```

The rule reads `Encrypt`, `TryEncrypt`, `SignData`, `TrySignData`, `SignHash`, and `TrySignHash`. For ECDH, it reads `DeriveKeyMaterial`, `DeriveKeyFromHash`, `DeriveKeyFromHmac`, `DeriveKeyTls`, and `DeriveRawSecretAgreement`. The rule matches the framework method symbol, so an override reports and an unrelated method with the same name stays silent. A framework provider overload also reports, such as `RSACryptoServiceProvider.Encrypt(byte[], bool)`. Verification, decryption, key import, key export, key creation, symmetric cryptography, and generated code stay silent.

The rule reports a family only when the compilation exposes a public `GenerateKey` factory on the suggested type. API presence does not prove runtime support. Check `IsSupported` before you use the built-in provider. The [post-quantum platform matrix](https://learn.microsoft.com/dotnet/standard/security/cross-platform-cryptography#post-quantum-cryptography) lists the provider requirements.

No code fix applies. ML-KEM encapsulates a shared secret. It does not encrypt application data as RSA does. A migration needs a protocol design, compatible peers, new keys, and a review of data formats and security policy. Check the experimental diagnostics for your .NET version. E128150 still allows provider-backed post-quantum calls, and this rule changes no FIPS policy rule.

```csharp
// Reports when enabled
byte[] signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);

// Review target after protocol and platform checks
using MLDsa key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);
byte[] pqSignature = key.SignData(data);
```

### E128273 &mdash; Multiline regex whitespace escape

Flags a `\s` escape in a constant pattern that carries `RegexOptions.Multiline`. The escape matches `\r` and `\n`, so a leading `^\s*` can start a match on the previous line and a trailing `\s*$` can consume the next line. Use `[ \t]` for horizontal whitespace. The rule reads a `[GeneratedRegex]` attribute, with a positional or named `options` argument, and a `new Regex(pattern, options)` creation, including the target-typed form. A non-constant pattern, a `\S` escape, and an escaped backslash stay silent. No code fix applies, because the correct character class depends on the intent.

```csharp
// Before (warns)
[GeneratedRegex(@"^\s*https?://\S+\s*$", RegexOptions.Multiline, 1000)]
private static partial Regex UrlLine { get; }

// After
[GeneratedRegex(@"^[ \t]*https?://\S+[ \t]*$", RegexOptions.Multiline, 1000)]
private static partial Regex UrlLine { get; }
```

### E128274 &mdash; Synchronous directory enumeration in an async method

Flags `GetFiles`, `EnumerateFiles`, `GetDirectories`, `EnumerateDirectories`, `GetFileSystemInfos`, `EnumerateFileSystemInfos`, `GetFileSystemEntries`, and `EnumerateFileSystemEntries` on `DirectoryInfo` or `Directory` when the containing method, local function, or lambda is `async`. The two types have no async enumeration sibling, so CA1849 gives no signal. A synchronous call blocks the async path, and the cost grows with the directory size. A call inside a non-async lambda stays silent, so `Task.Run(() => directory.GetFiles())` does not report. No code fix applies, because the safe fix is a caller choice between a thread-pool hop and a streaming walk.

```csharp
// Before (warns)
internal async Task<WatchImageDto[]> GetImagesAsync(CancellationToken cancellationToken)
{
    var files = imagesDir.GetFiles();
    var index = await ImageNameIndex.LoadAsync(imagesDir);
}

// After: move the enumeration off the async path
internal async Task<WatchImageDto[]> GetImagesAsync(CancellationToken cancellationToken)
{
    var files = await Task.Run(() => imagesDir.GetFiles(), cancellationToken);
    var index = await ImageNameIndex.LoadAsync(imagesDir);
}
```

### E128275 &mdash; Authorization result is discarded

Flags a call to `IAuthorizationService.AuthorizeAsync` or to an extension method whose first parameter is `IAuthorizationService` when the returned result is discarded. A denied authorization check returns a result with `Succeeded` set to false, so ignoring the result lets the protected operation run. A bare await statement, a `_ =` discard, and a `.ConfigureAwait(false)` statement all report. A stored result, a declared variable named `_`, and a returned task stay silent. No code fix applies, because the safe response is a caller policy choice.

```csharp
// Before (warns)
await authorization.AuthorizeAsync(user, resource, "CanDelete");

// After
var result = await authorization.AuthorizeAsync(user, resource, "CanDelete");
if (!result.Succeeded)
{
    throw new UnauthorizedAccessException();
}
```

### E128276 &mdash; Use `EventArgs.Empty` instead of a new `EventArgs`

Flags a parameterless `System.EventArgs` construction with no object initializer. The base type carries no event data, so the shared `EventArgs.Empty` instance avoids one allocation per raise. The rule covers `new EventArgs()`, a qualified `new System.EventArgs()`, and a target-typed `new()`. A derived event-argument type, a construction with an initializer, and a differently named type alias stay silent. The fix replaces the construction with `EventArgs.Empty` and keeps any written type qualification.

```csharp
// Before (warns)
Changed?.Invoke(this, new EventArgs());

// After
Changed?.Invoke(this, EventArgs.Empty);
```

### E128277 &mdash; HttpClient BaseAddress path is missing a trailing slash

Flags a `BaseAddress` assignment on `System.Net.Http.HttpClient` when the value is a constant absolute URI with a non-root path that does not end in `/`. A relative request URI replaces the last base path segment, so `https://api.example.com/v1` plus `users` resolves to `https://api.example.com/users`. The root path, a path with a trailing slash, a non-constant value, and a custom `BaseAddress` stay silent. Test code is skipped. No code fix applies, because the base URL is a caller policy value.

```csharp
// Before (warns)
client.BaseAddress = new Uri("https://api.example.com/v1");
await client.GetAsync("users");

// After
client.BaseAddress = new Uri("https://api.example.com/v1/");
await client.GetAsync("users");
```

### E128278 &mdash; Async call is not awaited inside a using block

Flags an unawaited async call inside a `using` statement block when the call uses the resource that the using declares. The block can release the resource before the call finishes, so the call can fail or read disposed state. An `await` on the call, a call that does not touch the resource, a `_ =` discard, and a call in a nested lambda or local function stay silent. No code fix applies, because the correct placement depends on the caller's intent.

```csharp
// Before (warns)
using (var stream = new MemoryStream())
{
    stream.CopyToAsync(destination);
}

// After
using (var stream = new MemoryStream())
{
    await stream.CopyToAsync(destination);
}
```

### E128279 &mdash; Nested task from TaskFactory.StartNew is not unwrapped

Flags a `TaskFactory.StartNew` call whose delegate returns a task, when the outer task is awaited once or converts to non-generic `Task`. StartNew returns `Task<Task>`, so one await completes before the inner task runs to completion. Calling `Unwrap()`, storing the value as `Task<Task>`, awaiting twice, and a synchronous delegate stay silent.

```csharp
// Before (warns)
await Task.Factory.StartNew(() => Task.Delay(1000));

// After
await Task.Factory.StartNew(() => Task.Delay(1000)).Unwrap();
```

### E128280 &mdash; Task result is discarded by the delegate conversion

Flags a non-async lambda or anonymous method whose body returns `Task<TResult>` when the converted delegate returns `Task`. The conversion drops the result, and the compiler reports no error. A delegate that returns `Task<TResult>`, an async lambda, a method group, and a body that returns non-generic `Task` stay silent. A lambda passed to `Assert.ThrowsAsync` or `Assert.ThrowsAnyAsync`, or to `Command.SetAction`, stays silent because that API invokes the delegate for its exception or owns the exit code. No code fix applies, because the right delegate type is a caller choice.

```csharp
// Before (warns)
Func<Task> fn = () => GetValueAsync();

// After
Func<Task> fn = async () => { _ = await GetValueAsync(); };
```

### E128281: Endpoint has no authorization

Flags a controller action or a minimal API endpoint with no authorization. An endpoint is public by default.

Controller side: a public class whose name ends in `Controller` is checked when ASP.NET Core MVC resolves. A public instance method is an action unless it is `static`, `abstract`, `[NonAction]`, or an object override such as `ToString` or `Dispose`. `[Authorize]`, `[AllowAnonymous]`, `IAuthorizeData`, `IAllowAnonymous`, an authorization filter, and a filter attribute whose name holds `Authoriz`, `Permission`, or `Access` all count. The rule walks base controller types.

Minimal API side: `Map`, `MapGet`, `MapPost`, `MapPut`, `MapDelete`, `MapPatch`, and `MapMethods` are checked. A chain with `RequireAuthorization()` or `AllowAnonymous()`, a handler with `[Authorize]` or `[AllowAnonymous]`, and a protected route group all clear the report. A fallback policy clears both sides. An MVC-only protection clears controllers only. An endpoint builder stored in a variable, passed as an argument, returned, or mapped on an arbitrary `IEndpointRouteBuilder` stays silent.

```csharp
// Before (warns)
app.MapPost("/transfer", (decimal amount) => Transfer(amount));

// After
app.MapPost("/transfer", (decimal amount) => Transfer(amount)).RequireAuthorization();
```

The fix adds `[Authorize]` to the action or the controller, adds `[AllowAnonymous]`, or appends `RequireAuthorization()` or `AllowAnonymous()` to the endpoint chain.

### E128282: JWT signing key is hardcoded

Flags a `SymmetricSecurityKey` created from a value written in source. The rule reads a string literal, a `const`, `Convert.FromBase64String` on a literal, a byte array of constants, a UTF-8 literal with `ToArray()`, and an `Encoding` call on a literal. It follows a local or a `readonly` field through its initializer when no later assignment targets it. A parameter, a mutable field, and a reassigned local stay silent.

```csharp
// Before (warns)
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("FAKE-TEST-KEY"));

// After
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretFromStore));
```

No code fix applies, because a secret store is a deployment choice.

### E128283: Security cookie is weakened

Flags an assignment to a `Microsoft.AspNetCore.Http.CookieBuilder` property that sets `HttpOnly` to `false` or `SecurePolicy` to `CookieSecurePolicy.None`. The rule resolves the property type, so a `CookieOptions` value and an unrelated type with the same property names stay silent. A value that is not a constant is not reported.

```csharp
// Before (warns)
options.Cookie.HttpOnly = false;

// After
options.Cookie.HttpOnly = true;
```

The fix writes the safe `true` or `CookieSecurePolicy.Always` value.

### E128284: Secret stored in appsettings

Flags a string value in an `appsettings*.json` file that is a connection string with a password, or a key that ends in `Password`, `Secret`, `SecretKey`, `ApiKey`, `SigningKey`, `AccountKey`, `PrivateKey`, or `AccessKey`. A `Key` inside a `Jwt` section is reported. The rule reads `appsettings*.json` files passed as `AdditionalFiles`, accepts comments and trailing commas, and skips `appsettings.Development.json`. An empty value, a placeholder, a URL, a path, a boolean, and a value shorter than four characters stay silent.

```json
{
  "Jwt": { "Key": "FAKE-KEY-000000" }
}
```

No code fix applies, because a secret store is a deployment choice.

### E128285: Password is hardcoded

Flags a password literal passed to a `System.Net.NetworkCredential` constructor or to a `Microsoft.AspNetCore.Identity.UserManager<T>` method whose parameter name holds `password` but not `hash`. The rule follows a local or a `readonly` field through its initializer when no later assignment targets it. A parameter, a method call, a named argument, an empty value, and a placeholder stay silent. A call inside an `IsDevelopment()`, `IsEnvironment("Development")`, or `isDevelopment` check stays silent. Connection-string password literals stay with E128165.

```csharp
// Before (warns)
await users.CreateAsync(user, "FAKE-pass");

// After
await users.CreateAsync(user, configuration["SeedPassword"]);
```

No code fix applies, because the source of the password is a deployment choice.

### E128286: Created disposable is never disposed

Flags a local that creates a disposable and that no dispose call, return, argument, field assignment, or capture reaches. The creation is an object creation or a factory invocation, including an awaited factory.

The rule stays silent when the local is disposed, used in a `using` statement, returned or yielded, passed as a direct argument, assigned to a field or another local, stored in an initializer, or captured by a lambda or local function. An initializer that is not a creation, such as a parameter alias, stays silent.

```csharp
// Before (warns)
var reader = new StreamReader(path);
return reader.ReadLine();

// After
using var reader = new StreamReader(path);
return reader.ReadLine();
```

No code fix applies, because the ownership transfer and the disposal point are caller choices.

### E128287: Created disposable is discarded

Flags an expression statement whose top-level expression creates a disposable and drops it. The creation is an object creation or an invocation that returns a disposable.

A creation nested in another call, a discard assignment, a `using` statement, a stored local, and a non-disposable type stay silent.

```csharp
// Before (warns)
File.OpenRead(path);

// After
using var stream = File.OpenRead(path);
```

No code fix applies, because the disposal point or the owner is a caller choice.

### E128288: Injected disposable is disposed

Flags a `Dispose` or `DisposeAsync` call, or a `using` or `await using` statement, on a by-value method or constructor parameter whose type implements `IDisposable` or `IAsyncDisposable`. The caller owns an injected value, so the receiver must not release it.

A field assigned from a parameter, a captured primary constructor parameter, a local alias, an `out` parameter, a `ref` parameter, and a `using var` alias stay silent. The rule reports the direct parameter disposal only. The compiler lowers a captured primary constructor parameter into an instance field, so the instance owns the value and its own members may release it.

```csharp
// Before (warns)
void Configure(Stream stream)
{
    stream.Dispose();
}

// After
void Configure(Stream stream)
{
    _ = stream;
}
```

No code fix applies, because the ownership decision belongs to the caller and the receiver.

### E128289: Disposed instance is returned

Flags a direct return of a local or parameter that the method disposes before the caller receives it. The disposal sources are a `using` statement, a `using` declaration, an `await using` declaration, and an explicit `Dispose` or `DisposeAsync` call in the same block before the return.

A new value, a field, an undisposed local, a conditional dispose, and a return inside a nested lambda or local function stay silent.

```csharp
// Before (warns)
using var stream = File.OpenRead(path);
return stream;

// After
return File.OpenRead(path);
```

No code fix applies, because the ownership transfer must move to the caller.

### E128290: Task is returned from a using scope

Flags a direct return of a `Task`, `Task<T>`, `ValueTask`, or `ValueTask<T>` call from inside a `using`, `using var`, or `await using` scope when the call receiver is the using-scoped local. The scope disposes the resource before the returned task completes, so the caller can observe a disposed resource.

An awaited return, a task call on another receiver, a returned value that is not a task, and a return inside a nested lambda or local function stay silent.

```csharp
// Before (warns)
using var client = new Client();
return client.GetAsync();

// After
using var client = new Client();
return await client.GetAsync();
```

No code fix applies, because the `await` converts the method to async and changes its contract.

### E128291: Reference type used in finalizer context

Flags a reference-type field, property, or method access in a finalizer, or outside the `if (disposing)` branch of `Dispose(bool)`. The finalizer runs in an order the runtime does not guarantee, so a reference-type access can observe a torn object or a collected dependency.

A value-type access, a `[DllImport]` or `[LibraryImport]` call, a `Dispose(bool)` call, and a `Marshal` or `NativeMemory` call stay silent.

```csharp
// Before (warns)
~Session()
{
    logger.Log("finalized");
}

// After
~Session()
{
    Dispose(false);
}
```

No code fix applies, because the access must move into the disposing branch or become a value-type or P/Invoke operation.

### E128292: Guard predicate returns true from a catch block

Flags a `bool` method, local function, or property whose name starts with a guard prefix (`Is`, `Has`, `Can`, `Should`, `Allow`, `Permit`, `Authorize`, `Validate`, `Check`, `Verify`, `Supports`, `Contains`, `Exists`, `Ensure`) and whose `catch` block ends with `return true;`. The caller reads `true` as a pass, so an exception in the check grants access.

A `return false`, a rethrow, and a non-guard name stay silent. No code fix applies, because the safe fallback depends on the caller.

### E128293: Type is activated from a run-time name or bytes

Flags `Activator.CreateInstance(Type.GetType(name))` or `Assembly.GetType(name)` with a name that is not written in source, and `Assembly.Load(byte[])`, `Assembly.Load(Stream)`, or `AssemblyLoadContext.LoadFromStream`. A literal type name, `typeof(T)`, and a literal byte array stay silent.

No code fix applies, because the safe replacement depends on the intended type set.

### E128294: gRPC detailed errors are enabled

Flags `GrpcServiceOptions.EnableDetailedErrors = true` in an object initializer or an assignment. The option sends exception text to every client. A constant `false` and a non-constant value stay silent.

No code fix applies, because development needs the option and production does not.

### E128295: gRPC call credentials are sent over a plaintext channel

Flags `GrpcChannel.ForAddress` with a constant `http://` address and a `GrpcChannelOptions` that sets `Credentials`. Loopback addresses, `https://`, and a channel without credentials stay silent.

No code fix applies, because the safe address depends on the deployment.

### E128296: Cipher uses a literal or reused IV or nonce

Flags a literal or `static readonly` value assigned to `SymmetricAlgorithm.IV`, and a literal or static nonce passed to `AesGcm.Encrypt`/`Decrypt` or `AesCcm`. A random source, a parameter, and an instance field stay silent. Cross-call nonce reuse is not modeled.

No code fix applies, because the correct nonce source depends on the protocol.

### E128297: Command action discards the exit code

Flags an async `System.CommandLine` `Command.SetAction` lambda bound to the `Func<..., Task>` overload that discards a `Task<int>` result, for example `_ = await HandleAsync(...)` or a bare `await HandleAsync(...)`. The process exit code stays 0, so a failed command reports success. A lambda bound to the `Task<int>` overload stays silent.

The code fix changes the discard to `return await ...` and makes the lambda return the exit code. It declines a discard that is not the last statement and a lambda with a void `return`.

### E128298: Redundant QuerySelectorAll materialization before an enumerate-and-remove loop

Flags `.ToList()` over a static `QuerySelectorAll` result when the local is used only by a `foreach` that mutates the DOM. The snapshot is unnecessary because `QuerySelectorAll` already returns a static `NodeList`. A materialized result used for another purpose stays silent.

No code fix applies, because the safe rewrite depends on the loop.

### E128299: `using` Resource Is a `Task` of a Disposable Result

Flags a `using` statement or `using` declaration whose resource is a `Task<T>` and whose result type is disposable. `Task` implements `IDisposable`, so the statement compiles and disposes the task. The result stays open.

An awaited resource, a `await using`, and a result type that is not disposable stay silent.

```csharp
// Before (warns)
using var stream = OpenAsync();

// After
using var stream = await OpenAsync();
```

The code fix adds `await` to the expression or the initializer. It offers no action unless the enclosing method, local function, or lambda is already `async`. It also declines a declaration that names a task type.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD107.

### E128300: Async Suffix Does Not Match the Return Type

Flags a method that returns `Task`, `ValueTask`, `IAsyncEnumerable<T>`, or `IAsyncEnumerator<T>` without the `Async` suffix. It also flags a method that ends in `Async` and returns a type that nothing can await.

An override, an interface implementation, an operator, `Main`, a parameterless `DisposeAsyncCore`, and a test compilation stay silent. The rule does not read the configurable async-type list.

```csharp
// Before (warns)
private Task<int> LoadCount() => Task.FromResult(1);

// After
private Task<int> LoadCountAsync() => Task.FromResult(1);
```

The code fix renames a private, non-partial method whose new name collides with no member of the type. It updates every caller. A public, protected, or internal method keeps its name, because a rename changes the public contract.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD200. The rule exempts a parameterless `DisposeAsyncCore` as an E128 choice that can differ from VSTHRD200.

### E128301: Legacy Thread-Switching Call

Flags a call to `ThreadHelper.Invoke`, `BeginInvoke`, or `InvokeAsync`, to `Dispatcher.Invoke`, `BeginInvoke`, or `InvokeAsync`, and to `SynchronizationContext.Send` or `Post`. A call through a derived type, or an override of a listed member, also reports. The rule registers only when `Microsoft.VisualStudio.Threading.JoinableTaskFactory` resolves, so a project without the library gets no report.

```csharp
// Before (warns)
Dispatcher.CurrentDispatcher.Invoke(Refresh);

// After
await joinableTaskFactory.SwitchToMainThreadAsync();
Refresh();
```

No code fix applies, because the replacement needs a `JoinableTaskFactory` and an async context.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD001. The member list is fixed. The rule reads no `vs-threading.*.txt` configuration file and does not report method-group conversions.

### E128302: Blocking Wait on a `Task`

Flags `Task.Wait`, `Task.WaitAll`, `Task.WaitAny`, and `GetResult` on a configured task awaiter. E128008 reports `.Result` and `GetAwaiter().GetResult()`, so this rule skips both.

The rule stays silent inside a task-returning method, a static `Main`, and `Dispose`. It also stays silent when the task is provably complete.

```csharp
// Before (warns)
task.Wait();

// After
await task;
```

No code fix applies, because the right replacement depends on the caller.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD002. E128008 and E128302 together split VSTHRD002. The rule reads no `SyncBlockingMethods.txt` configuration, proves completion in few cases, and has no code fix.

### E128303: Await or Return of a `Task` That the Function Did Not Start

Flags an await or a return of a task that another context started. The rule reports a field, a property, and a member of a field, property, parameter, or type name when the function does not assign it first. A parameter reports in the return of a task-returning function.

A completed task stays silent. That covers the framework factories, a read-only member initialized from one, and a member marked `[CompletedTask]`.

The rule registers only when `Microsoft.VisualStudio.Threading.JoinableTaskFactory` resolves, so a project without the library gets no report.

```csharp
// Before (warns)
await this.pendingTask;

// After
await this.StartAsync();
```

No code fix applies, because the owner of the work must change.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD003. It is a deliberate subset. A read-only field that another file initializes with a completed task is not exempt, because rule RS1030 forbids the cross-tree lookup. A task that a delegate passed to `JoinableTaskFactory.Run` receives as an argument is not reported.

### E128304: Discarded `SwitchToMainThreadAsync` Awaitable

Flags a `JoinableTaskFactory.SwitchToMainThreadAsync` call whose awaitable is discarded. The call switches threads only when the caller awaits it. The rule covers an expression statement, a void expression-bodied function, and a lambda that converts to a void delegate.

A stored or chained awaitable stays silent.

```csharp
// Before (warns)
joinableTaskFactory.SwitchToMainThreadAsync();

// After
await joinableTaskFactory.SwitchToMainThreadAsync();
```

The code fix adds `await`. It applies only inside a method, local function, or anonymous function that is already `async`.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD004. It does not report a discarded chain such as `SwitchToMainThreadAsync().NoThrowAwaitable()`, and it reads no configuration file.

### E128305: Main-Thread Type Used Before a Thread Check

Flags a call, member access, event hookup, or cast that uses a main-thread type before the same member or lambda checks or switches to the main thread. The default main-thread types are the `IVs*` interfaces in `Microsoft.VisualStudio.Shell.Interop`.

A use after `ThreadHelper.ThrowIfNotOnUIThread()` or after `await SwitchToMainThreadAsync()` stays silent. A constructor, a field, and a method group are not reported.

```csharp
// Before (warns)
void Refresh(IVsSolution solution)
{
    solution.CloseSolutionElement(0, null, 0);
}

// After
void Refresh(IVsSolution solution)
{
    ThreadHelper.ThrowIfNotOnUIThread();
    solution.CloseSolutionElement(0, null, 0);
}
```

No code fix applies, because the check depends on the call context.

Set `e128_main_thread_affine_types`, `e128_main_thread_asserting_methods`, and `e128_main_thread_switching_methods` in `.globalconfig` to extend the lists. Separate entries with commas, because a semicolon starts a comment in an analyzer config file.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD010. It has no transitive caller analysis and no negated-method configuration. The default type set is small. The rule stays silent when the project has no `Microsoft.VisualStudio.Shell.Interop` namespace, unless you configure types. Do not set VSTHRD010 to `none`, because it keeps the wider coverage.

### E128306: `Lazy<Task>` or Blocking `Run` Inside a `Lazy` Factory

Flags a `Lazy<Task>` or `Lazy<Task<T>>` creation. It also flags a `JoinableTaskFactory.Run` call inside the value factory of a `Lazy<T>`. The factory runs once in the context of the first caller.

```csharp
// Before (warns)
var value = new Lazy<Task<int>>(() => LoadAsync());

// After
var value = new AsyncLazy<int>(() => LoadAsync(), joinableTaskFactory);
```

No code fix applies, because `AsyncLazy<T>` needs a `JoinableTaskFactory`.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD011. It stays silent when the project does not reference `Microsoft.VisualStudio.Threading`, although the source rule still reports. The rule does not report several shapes.

### E128307: Call Omits the `JoinableTaskFactory` Overload

Flags a call or object creation that omits a `JoinableTaskFactory` or `JoinableTaskContext` when a sibling overload adds exactly one such parameter. Pass `null` to opt out.

```csharp
// Before (warns)
var queue = new WorkQueue();

// After
var queue = new WorkQueue(joinableTaskFactory);
```

No code fix applies, because the factory instance comes from the caller.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD012. It stays silent when the project does not reference `Microsoft.VisualStudio.Threading`, although the source rule still reports. The rule does not report several shapes.

### E128309: `async void` Event Handlers and Local Functions

Flags an `async void` method with an event-handler signature (two parameters, the second derived from `EventArgs`) and an `async void` local function. E128007 reports every other `async void` method, so one declaration never carries both diagnostics.

```csharp
// Before (warns)
private async void OnClick(object sender, EventArgs e)
{
    await SaveAsync();
}

// After
private void OnClick(object sender, EventArgs e)
{
    _ = SaveSafelyAsync();
}
```

No code fix applies, because the error handling depends on the handler.

This rule is a residual E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD100. E128007 owns the remaining shapes of that source rule.

### E128310: Async Lambda Converts to a Void Delegate

Flags an `async` lambda or anonymous method whose target delegate returns `void`. The compiler builds an `async void` method, so an exception escapes to the synchronization context.

```csharp
// Before (warns)
Action action = async () => await SaveAsync();

// After
Func<Task> action = async () => await SaveAsync();
```

No code fix applies, because the target delegate type decides the repair.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD101. MA0147 overlaps this rule.

### E128311: `JoinableTaskFactory.Run` or `Join` in a Non-Public Member

Flags `JoinableTaskFactory.Run` and `JoinableTask.Join` in a private or internal method or constructor. The member can run asynchronously, so a public async caller blocks for no reason.

A task-returning method, a static `Main`, and a member that implements or overrides a visible member stay silent.

```csharp
// Before (warns)
private void Load()
{
    joinableTaskFactory.Run(() => LoadAsync());
}

// After
private async Task LoadAsync()
{
    await LoadCoreAsync();
}
```

No code fix applies, because the change moves up to every caller.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD102.

### E128312: Blocking Call Inside an Async Context

Flags a blocking call inside an `async` or task-returning function. The calls are a synchronous method with an accessible `Async` sibling, `Task.Wait`, `Task.WaitAll`, `Task.WaitAny`, `JoinableTaskFactory.Run`, and `JoinableTask.Join`.

E128008 owns `Task.Result` and `GetAwaiter().GetResult()`. E128092 and E128093 own the file and database calls in a task-returning method that is not `async`, so this rule skips those receivers.

```csharp
// Before (warns)
public async Task RunAsync()
{
    service.Save();
}

// After
public async Task RunAsync()
{
    await service.SaveAsync();
}
```

The code fix awaits the `Async` sibling.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD103. The rule has no `IVsTask` handling and no completion-guard exemptions.

### E128313: Public Sync Method Blocks in `Run` and Has No Async Option

Flags a publicly visible synchronous method that calls `JoinableTaskFactory.Run` and has no visible `Async` counterpart. An async caller cannot avoid the block.

A task-returning method, a static `Main`, and a member that implements or overrides a visible member stay silent.

```csharp
// Before (warns)
public void Load()
{
    joinableTaskFactory.Run(() => LoadCoreAsync());
}

// After
public void Load()
{
    joinableTaskFactory.Run(() => LoadAsync());
}

public Task LoadAsync() => LoadCoreAsync();
```

No code fix applies, because the new public method extends the API.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD104. E128008 keeps the `Task.Result` check that VSTHRD104 also reports.

### E128314: `ContinueWith` or `StartNew` Without a `TaskScheduler`

Flags `Task.ContinueWith` and `Task.Factory.StartNew` overloads that take no `TaskScheduler`. Both then use `TaskScheduler.Current`, which the caller decides at run time.

```csharp
// Before (warns)
task.ContinueWith(Notify);

// After
task.ContinueWith(Notify, TaskScheduler.Default);
```

No code fix applies, because the right scheduler depends on the design.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD105. CA2008 reports a superset, because it also reports `StartNew` on a private `TaskFactory`.

### E128315: `AsyncEventHandler` Invoked Directly

Flags a direct call of an `AsyncEventHandler` delegate, through the delegate syntax or through `Invoke`. C# does not await each handler in the invocation list, so only the last task comes back.

The `InvokeAsync` helper in `TplExtensions` stays silent.

```csharp
// Before (warns)
Changed(this, EventArgs.Empty);

// After
await Changed.InvokeAsync(this, EventArgs.Empty);
```

No code fix applies, because the call site must be async to await the result.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD106.

### E128316: Thread Assertion Inside a Conditional or Loop Body

Flags a main-thread assertion that runs on some paths only. The shapes are an assertion inside an `if`, `else`, `while`, or `for` body, and a thread check inside the argument of a conditional method such as `Debug.Assert`.

```csharp
// Before (warns)
if (verbose)
{
    ThreadHelper.ThrowIfNotOnUIThread();
}

// After
ThreadHelper.ThrowIfNotOnUIThread();
```

No code fix applies, because the right position depends on the member.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD108. The default assertion methods come from the upstream tests, and a `vs-threading.MainThreadAssertingMethods.txt` additional file adds more. Only `if`, `else`, `while`, and `for` count as conditional.

### E128317: Thread Assertion in an Async Method

Flags a main-thread assertion in an `async` or task-returning function. The function can switch to the main thread itself, so an assertion pushes the threading burden onto every caller.

```csharp
// Before (warns)
public async Task RunAsync()
{
    ThreadHelper.ThrowIfNotOnUIThread();
    await SaveAsync();
}

// After
public async Task RunAsync()
{
    await joinableTaskFactory.SwitchToMainThreadAsync();
    await SaveAsync();
}
```

The code fix replaces the assertion with `await SwitchToMainThreadAsync()`. It declines a task-returning method that is not `async`.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD109. A `vs-threading.MainThreadAssertingMethods.txt` additional file adds assertion methods.

### E128318: Dropped Awaitable in a Function That Is Not Async

Flags an expression statement that drops an awaitable result in a function that is not `async`. The compiler reports the same call in an `async` function as CS4014.

A dropped awaitable in an expression-bodied lambda and a chained null-conditional call stay silent. MA0134 owns the lambda shape.

```csharp
// Before (warns)
void Save()
{
    SaveAsync();
}

// After
void Save()
{
    joinableTaskFactory.Run(() => SaveAsync());
}
```

No code fix applies, because the right handling depends on the caller.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD110. MA0134 overlaps it.

### E128319: Type Implements Only the VS `IAsyncDisposable`

Flags a type whose base list names the obsolete `Microsoft.VisualStudio.Threading.IAsyncDisposable` when `System.IAsyncDisposable` does not reach the type. The default severity is Warning. The rule reports the base-list entry. It stays silent when the compilation lacks either interface.

```csharp
// Before (reports)
public sealed class Session : Microsoft.VisualStudio.Threading.IAsyncDisposable
{
    public Task DisposeAsync() => Task.CompletedTask;
}

// After
public sealed class Session : Microsoft.VisualStudio.Threading.IAsyncDisposable, IAsyncDisposable
{
    public Task DisposeAsync() => Task.CompletedTask;

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeAsync());
}
```

The code fix adds `System.IAsyncDisposable` and an explicit `DisposeAsync` that forwards to the existing `Task DisposeAsync()`. It declines an interface, a type with no members, and a type whose obsolete implementation is explicit or inherited.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD112. It does not support Visual Basic.

### E128320: Type Test on Only the VS `IAsyncDisposable`

Flags a type test, cast, or `as` conversion to the obsolete `Microsoft.VisualStudio.Threading.IAsyncDisposable` in a member that never tests for `System.IAsyncDisposable`. The default severity is Warning. A switch or property pattern that names either interface counts as a test.

```csharp
// Before (reports)
if (resource is Microsoft.VisualStudio.Threading.IAsyncDisposable legacy)
{
    await legacy.DisposeAsync();
}

// After
if (resource is IAsyncDisposable disposable)
{
    await disposable.DisposeAsync();
}
else if (resource is Microsoft.VisualStudio.Threading.IAsyncDisposable legacy)
{
    await legacy.DisposeAsync();
}
```

No code fix applies, because the second branch depends on the control flow.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD113. It does not support Visual Basic.

### E128321: `null` Returned From a `Task`-Returning Member

Flags a `return` of a constant `null` from a non-async method, local function, or lambda that returns `Task` or `Task<T>`. The rule reads each branch of a conditional and each arm of a switch expression.

A return type with the nullable annotation and a variable that holds `null` stay silent. CS8603 covers this shape only in nullable-enabled code, so this rule also covers oblivious code.

```csharp
// Before (warns)
Task SaveAsync() => null;

// After
Task SaveAsync() => Task.CompletedTask;
```

The code fix returns `Task.CompletedTask` or `Task.FromResult<T>`. It declines a result type that a nullable-enabled context forbids from holding `null`.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD114. It does not support Visual Basic.

### E128322: `JoinableTaskContext` Created With a Null `SynchronizationContext`

Flags a `JoinableTaskContext` creation whose `SynchronizationContext` argument is an explicit `null`, or is omitted while the call passes another argument. The constructor replaces `null` with `SynchronizationContext.Current`, so `null` does not mean "no main thread".

A creation with no argument stays silent. A derived type stays silent.

```csharp
// Before (warns)
var context = new JoinableTaskContext(Thread.CurrentThread, null);

// After
var context = new JoinableTaskContext(Thread.CurrentThread, SynchronizationContext.Current);
```

The code fix offers two actions. The first passes `SynchronizationContext.Current` and keeps the run-time behavior. The second calls `JoinableTaskContext.CreateNoOpContext()` when the factory method exists.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD115. The rule stays silent for a parameterless constructor. It does not support Visual Basic.

### E128323: `ThreadStatic` on an Instance Member

Flags `[ThreadStatic]` on an instance field, an instance auto-property backing field, or an instance field-like event. The attribute has no effect on an instance member.

```csharp
// Before (warns)
[ThreadStatic]
private int counter;

// After
[ThreadStatic]
private static int counter;
```

No code fix applies, because removing the attribute and making the member static have different meanings.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD116. CA2259 reports the same shape. The rule does not support Visual Basic.

### E128324: `ThreadStatic` Member Written in a Type Initializer

Flags a write to a static `[ThreadStatic]` member from a type initializer. Every other thread reads the default value. The shapes are an inline field or auto-property initializer. They also include an assignment, compound assignment, increment, decrement, deconstruction, event subscription, or `ref` or `out` argument in a static constructor or static initializer of the same type.

An initializer that assigns the default value reports at Info severity. A write inside a lambda or local function stays silent.

```csharp
// Before (warns)
[ThreadStatic]
private static int counter = 5;

// After
[ThreadStatic]
private static int counter;
```

No code fix applies, because the right per-thread initialization depends on the use.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD117. CA2019 reports the same shape. The rule uses a second Info descriptor with the same ID for default-value initializers, and it does not support Visual Basic.

### E128325: Async Method Whose Only Await Ends the Body

Flags an `async` method or local function whose only `await` ends the body and returns a task of the declared type. The default severity is Info. The rule reports the `async` modifier. It recognizes `ConfigureAwait(bool)` and `ConfigureAwaitRunInline()` on the awaited task.

A lambda, a second `await`, an early `return`, a `try` or `using` scope, and a return type other than `Task` or `Task<T>` stay silent.

```csharp
// Before (reports)
public async Task SaveAsync()
{
    await repository.SaveAsync();
}

// After
public Task SaveAsync()
{
    return repository.SaveAsync();
}
```

The code fix removes `async` and returns the task. It applies when the `await` is the only statement or the expression body. A member with earlier statements gets no action, because a synchronous exception would escape instead of faulting the task.

This rule is an E128 implementation inspired by the Microsoft.VisualStudio.Threading.Analyzers rule VSTHRD202. RCS1174 overlaps it. The rule lacks the exception-preserving fix and does not support Visual Basic.

### E128366: Redirected process stream is never read

Flags a `Process.Start()` call when the enclosing member sets `StartInfo.RedirectStandardOutput` or `StartInfo.RedirectStandardError` to `true` and never reads `StandardOutput`, `StandardError`, `BeginOutputReadLine`, or `BeginErrorReadLine`. The child blocks when the pipe buffer fills, and the parent waits forever. A member with no visible redirect assignment, a read stream, and `UseShellExecute = true` stay silent. No code fix.

### E128367: Cancelled process wait leaves the child running

Flags `Process.WaitForExitAsync(token)` when the enclosing member never calls `Kill` on the same process instance. A cancelled wait stops the parent wait and leaves the child running. The rule reads a local, field, or parameter receiver and a matching `Kill` call on that symbol. No code fix.

### E128368: Unfiltered cancellation catch swallows caller cancellation

Flags a `catch` clause for `OperationCanceledException` or a derived type that has no `when` filter. Inside a loop, the catch body must leave the loop with `break`, `continue`, or `return`. Outside a loop, the enclosing member must take a `CancellationToken`, and the catch body neither rethrows nor calls `ThrowIfCancellationRequested` on a caller token. A preceding filtered cancellation catch in the same `try` clears the report. A filter and a rethrow stay silent. No code fix.

### E128369: Async lambda passed to a synchronous overload

Flags an async lambda passed to a delegate parameter of a method whose type also declares a matching `NameAsync` method with a Task-returning delegate. The synchronous call returns at the first await, so the caller cannot observe completion, retries, or failures. The rule matches the sibling by parameter count, parameter types, and accessibility. A synchronous lambda and a type without an async sibling stay silent.

The code fix rewrites an expression statement inside an async method to `await NameAsync(...)`. It declines a call that is part of a larger expression, a non-async member, and a sibling that returns no task.

### E128370: Pointer from a fixed statement escapes its scope

Flags a pointer local from `fixed (T* p = ...)` that leaves the block through `return p;`, a `Span<T>` or `ReadOnlySpan<T>` constructor in a return, or an assignment to a field or to a local declared outside the block. The pointer is no longer pinned after the block. Use inside the block, a dereference copied to a value, and a span built from the array stay silent. No code fix.

### E128371: ToArray copy before a span overload

Flags a `ToArray()` call on a byte array, `ReadOnlySpan<byte>`, or `ReadOnlyMemory<byte>` passed to `SHA256.HashData`, `SHA512.HashData`, `CryptographicOperations.FixedTimeEquals`, `Convert.ToBase64String`, `Convert.ToHexString`, or `Encoding.GetString` when a span overload exists for that argument position. The rule reports the copy, not the target call. A target with no span sibling and a non-byte element type stay silent. No code fix. The default severity is Warning.

### E128372: Certificate RawData allocates a copy

Flags a read of `X509Certificate2.RawData` when the target framework provides `RawDataMemory`. The property copies the certificate bytes, and `RawDataMemory.Span` reads the same bytes without the copy. The rule runs only when `RawDataMemory` exists. A `nameof` argument stays silent. The default severity is Warning.

The code fix replaces `cert.RawData` with `cert.RawDataMemory.Span`. It declines when the rewritten statement would not compile, for example an assignment to a `byte[]`.

### E128373: gRPC metadata key is not lowercase

Flags a `Metadata.Entry(string, string)` constructor whose key is a string literal with an ASCII uppercase letter. The call lowercases the key on every call, so the literal allocates a copy. A lowercase literal, a non-literal key, and the `byte[]` value overload stay silent. The default severity is Warning. The code fix lowercases the literal.

### E128374: Variable is named underscore

Flags a local declaration, `foreach`, `using`, `for`, `catch`, or pattern variable whose identifier is exactly `_` and which binds to a real symbol. A reader takes the name for a discard, but the variable holds a value and stays in scope. A discard assignment, `out _`, `is T _`, and a lambda parameter named `_` bind to no symbol and stay silent. No code fix.

### E128375: Test data source is named by a string

Flags `[TestCaseSource("...")]` and `[ValueSource("...")]` when the attribute resolves to the NUnit attribute and the first argument is a string literal. A literal does not follow a rename, so the test fails at run time, and `nameof` fails at compile time instead. The `(Type, string)` overload, a non-literal argument, and a compilation without the NUnit attributes stay silent. No code fix.

### E128376: Symbol identity compared by display string

Flags `ToDisplayString()` on a receiver that implements `ITypeSymbol` when the text feeds a comparison: `==` or `!=` against a constant string, `string.Equals` with a constant string, `StartsWith`, `HashSet<string>.Contains`, or a `switch`. The text depends on the display format, nullable annotations, and generic spelling, so a change silently breaks the check. The rule follows one local hop. A namespace receiver and message formatting stay silent. No code fix.

### E128377: Type resolution runs for every node

Flags `Compilation.GetTypeByMetadataName`, `GetTypesByMetadataName`, or a same-tree helper that calls one, inside a method, local function, or lambda that receives a per-node analysis context. The lookup then walks the references for every node, symbol, operation, or syntax tree. A call in a compilation-start or compilation-end action and a lookup captured into a local before registration stay silent. The rule reports the resolution call, not the registration. No code fix.

### E128378: KeepNoTrivia removal drops directive lines

Flags `RemoveNode` or `RemoveNodes` with `SyntaxRemoveOptions.KeepNoTrivia` when the removed node is a statement or a member declaration. The option drops the `#if` and `#pragma` lines that sit in the removed trivia, so an `#if` line goes and its `#endif` stays. The result is a compiler error. `KeepUnbalancedDirectives`, an attribute, and an expression node stay silent.

The code fix replaces the option with `SyntaxRemoveOptions.KeepUnbalancedDirectives`. It declines a bare name from a static import and an alias for the type.

### E128379: RSA use where a post-quantum algorithm is available

Flags framework `RSA` use for encryption or signing when the compilation provides in-box `MLKem` or `MLDsa`. The rule reports encrypting with `MLKem` available and signing with `MLDsa` available. Decrypting, verifying, key import and export, and key management stay silent. A type that only derives from framework `RSA` stays silent. The default severity is Error.

### E128380: Secret member printed by record ToString

Flags a record whose generated formatting would print a secret-named public instance field or readable property. It also flags a base record with a custom `ToString` and a secret member. A record that overrides `ToString` or declares `PrintMembers` stays silent, and so does a base record that seals `ToString`.

### E128381: Unzeroed key and password buffers

Flags a local `byte[]` created from a key or password source and passed to an HMAC, authenticated cipher, or PBKDF2 sink without zeroing. The source shapes are `RandomNumberGenerator.GetBytes`, `Rfc2898DeriveBytes.Pbkdf2`, private key export, and text encoding of a secret-named value. A local zeroed with `CryptographicOperations.ZeroMemory`, a reassigned local, and a value that escapes stay silent. The default severity is Info.

### E128382: Remote query string built by interpolation

Flags a query string assembled from runtime values and passed to an `HttpClient` request, a `Uri`, or an `HttpRequestMessage`. It also flags a Refit query placeholder whose value is interpolated, including a value joined from a select. Escaped values, constants, value types without a query marker, and project-declared lookalike clients stay silent.

### E128383: Credentials formatted into an ODBC connection string

Flags a credential value formatted into an ODBC connection string with `string.Format`, interpolation, or concatenation. The rule reports each value after a credential keyword such as `Uid`, `Pwd`, or `Password` when the text names ODBC or flows to `OdbcConnection`. Values from `OdbcConnectionStringBuilder`, escaped values, constants, and generated code stay silent.

### E128384: Regex replacement string built from a runtime value

Flags the `replacement` argument of `Regex.Replace` when it holds a runtime string. The rule follows composites and one local or readonly field. A constant, `string.Empty`, a `MatchEvaluator` overload, a name ending in `Replacement`, `Template`, `Substitution`, or `Format`, and a value escaped with `Replace("$", "$$")` stay silent.

### E128385: Placeholder await of a completed task

Flags an `await` of `Task.CompletedTask`, `Task.FromResult`, or a zero-delay `Task.Delay` that is the only wait in the function and completes at once. A function whose single await belongs to E128362 stays silent, because the pass-through rule owns that shape. Another real await, an async loop, an async iterator, a non-zero delay, and a delay with a real cancellation token stay silent.

### E128386: Blocking wait in a synchronous function

Flags `Task.Wait` inside a synchronous function or lambda that can become async, including a lambda passed to a method with an async sibling overload. `GetAwaiter().GetResult()` stays silent because E128008 owns it. Public and protected members on externally visible types, overrides, interface implementations, constructors, accessors, entry points, finalizers, and expression trees stay silent.

### E128387: Task.Run wraps a single log call

Flags an awaited `Task.Run` whose delegate only makes one logging call. A log call with a `LoggerMessage` attribute reports. A delegate with CPU-bound work, extra statements, an async lambda, or a method group stays silent, and so does a task that is stored, returned, or passed on.

### E128388: Add IDisposable interface

Flags a class that declares a public parameterless `Dispose` method but does not implement `IDisposable`. A type that already implements `IDisposable`, including through an alias or another partial declaration, stays silent. A `Dispose` with a parameter or an override stays silent.

### E128389: Call Dispose(true)

Flags a call to `Dispose(bool)` from `Dispose()` with `false`. A sealed type, an explicit implementation, and an unsealed type with a virtual `Dispose(bool)` overload are considered. Passing `true`, an abstract `Dispose`, and a call on another instance stay silent.

### E128390: Call Dispose(false)

Flags a call to `Dispose(bool)` with `true` from a finalizer of a sealed type. A finalizer that passes `false` stays silent. A call with a named constant `true` reports when the target is the same instance.

### E128391: SuppressFinalize on a sealed type

Flags `GC.SuppressFinalize(this)` in a sealed type whose type chain declares no finalizer. A type that declares a finalizer, a base type that declares a finalizer, and an unsealed type stay silent. A call with an argument other than `this` or on an unrelated type stays silent.

### E128392: Seal a class with no virtual DisposeAsyncCore

Flags an unsealed externally visible class that implements `IAsyncDisposable` without a protected virtual `DisposeAsyncCore` method. A class that is already sealed, has a virtual hook, is internal, derives from `DispatchProxy`, or requires unsealing for a benchmark stays silent. A class that also implements `IDisposable` stays silent.

### E128393: Equals parameter without NotNullWhen

Flags an `Equals` override or `IEquatable` implementation whose nullable reference parameter lacks `[NotNullWhen(true)]`. A parameter that is non-nullable or a nullable value type stays silent, and so does a value type container and a compiler-synthesized record `Equals`.

### E128394: Rethrow of a stored exception without ExceptionDispatchInfo

Flags a `throw` of an exception value that a catch clause stored earlier outside that catch clause. `ExceptionDispatchInfo.Capture(stored).Throw()`, a new exception that wraps the stored one, a bare `rethrow`, and a throw inside the storing catch clause stay silent.

### E128395: Unsigned or int arithmetic that wraps before widening to long

Flags addition, subtraction, or multiplication in `int` or `uint` arithmetic whose result then widens to `long`. Casting an operand to `long` first, constant operands, a checked context, narrow operands, and a result that stays narrow stay silent.

### E128396: Exception message passed to a log method without the exception

Flags a logger call in a catch clause that logs `exception.Message` without passing the exception. The rule recognizes logging extension calls and `LoggerMessage` methods, including a message held in a local or built by interpolation or concatenation. Passing the exception, logging outside a catch clause, and a project logger wrapper without the attribute stay silent.

### E128397: Assembly.GetTypes without a ReflectionTypeLoadException handler

Flags `Assembly.GetTypes` without a surrounding handler that catches `ReflectionTypeLoadException` or a base exception type. A filter, a try block that catches only an unrelated exception, and a call in a catch or finally block of a guarded try stay silent. A guarded call in a lambda outside the try scope reports.

### E128398: Elapsed time measured by wall-clock subtraction

Flags a local initialized from `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now`, or `DateTimeOffset.UtcNow` and then subtracted from a second read in the same method. A stored, returned, passed, logged, interpolated, or reassigned local stays silent, and so does a local used as the minuend. The default severity is Warning.

The code fix replaces the local with a `long` from `Stopwatch.GetTimestamp()` and each subtraction with `Stopwatch.GetElapsedTime(local)`. It declines when the compilation lacks the `Stopwatch.GetElapsedTime` overload.

### E128399: Struct equality uses default ValueType.Equals

Flags a source struct that does not implement `IEquatable<T>` when it is compared by an instance `Equals` call, `object.Equals`, equality operators, `List<T>` search methods, or `Enumerable.Contains`. ValueType.Equals boxes both operands, and padding adds a FieldInfo allocation per call. Record structs, tuples, types that implement `IEquatable<T>`, and types with their own typed `Equals` method stay silent. The rule has no fix, because the remedy adds a type member.

### E128400: Generic switch boxes nullable and enum values

Flags a switch expression or switch statement over a type parameter that is not known to be a reference type when an arm tests a concrete type. A nullable or enum value is boxed to test the pattern. Reference-constrained parameters, object switches, catch-all arms, and arms that test the type parameter itself stay silent. The rule has no fix.

### E128401: Interpolated exception message built inline in a hot method

Flags a `throw` statement with an interpolated exception message in a method marked `MethodImplOptions.AggressiveInlining`, or in a short value-returning method with an earlier return. Throws inside a catch or finally clause, methods without a hot-path signal, and compilations without DoesNotReturnAttribute stay silent. The code fix moves the throw into a private `[DoesNotReturn]` helper and replaces the statement with a return or call. It declines when the message references a local, parameter, or type parameter, or when the throw is not in a statement list.

### E128402: Throw helper method lacks `[DoesNotReturn]`

Flags a non-async method without return or yield statements whose final statement always throws, when the method lacks `[DoesNotReturn]`. The rule is gated on DoesNotReturnAttribute, so a target framework before .NET 5 stays silent. The code fix adds the attribute using the minimal name in scope. It declines overrides, partial methods, and interface implementations.

### E128403: `decimal.GetBits` allocates an `int` array

Flags a call to the one-argument `decimal.GetBits` overload when the `Span<int>` overload exists. The code fix replaces a `var` local with a `System.Span<int>` over `stackalloc int[4]` and calls the span overload. It declines when the local escapes, sits in a loop or async context, has an explicit array type, or carries directives.

### E128404: `Convert.ChangeType` inside a loop

Flags a `Convert.ChangeType` call inside a loop body unless the loop has a compile-time constant bound. The call dispatches through `IConvertible` and boxes the result on every iteration. The rule has no fix, because the typed conversion depends on the target type.

### E128405: `Expression` delegate compiled once in generic code never tiers

Flags `Expression.Lambda(...).Compile()` in a generic type, method, or local function. A delegate compiled once from an expression tree keeps no profile data and never gets a tiered recompile. The rule has no fix, because the remedy moves the code to a generic method.

### E128406: `stackalloc` byte buffer round-trip through `BitConverter`

Flags a `stackalloc` byte buffer stored in a `Span<byte>` or `ReadOnlySpan<byte>` local when the same method writes it with `BitConverter.TryWriteBytes` or `BinaryPrimitives.Write*` and reads it back with `BitConverter.To*` or `BinaryPrimitives.Read*`. The rule has no fix, because the replacement depends on the value layout.

### E128407: `BigInteger` arithmetic in a 128-bit conversion

Flags `BigInteger.Pow`, `DivRem`, static arithmetic, object construction, or binary arithmetic on `BigInteger` inside a loop or a conversion helper. The call allocates on every conversion; `Int128` and `UInt128` avoid the heap. A static field initializer stays silent, and the rule requires `Int128` or `UInt128` in the compilation. No code fix.

### E128408: `ConcurrentDictionary.GetOrAdd` factory lambda captures a per-call argument

Flags the two-argument `ConcurrentDictionary.GetOrAdd` overload when its factory lambda captures a local or parameter from the enclosing scope. Each call allocates a closure and a delegate. The code fix rewrites to `GetOrAdd<TArg>(key, static (key, arg) => ..., captured)` when the factory captures one symbol. It declines multiple captured symbols, named arguments, instance-state reads, and writes to the captured symbol.

### E128409: Non-generic `IEnumerator` or `IEnumerable` enumeration boxes value-type elements

Flags a `foreach` over `IEnumerable` and a `MoveNext` call on `IEnumerator`. The non-generic enumerator returns `object`, so a value-type element is boxed on every iteration. Generic `IEnumerable<T>` and `IEnumerator<T>` stay silent. No code fix, because the rewrite changes the type.

### E128410: Generic virtual method call on a hot path

Flags a generic virtual method call in an unbounded loop, a short value-returning helper, or an `AggressiveInlining` method. The runtime performs a helper lookup on every call. The rule reports interface calls and virtual calls when the receiver has an override or comes from metadata. A sealed receiver, a sealed override, a non-generic method, and a non-virtual method stay silent. No code fix.

### E128411: Async method over a synchronously completed ValueTask

Flags an `async` method that returns `Task<T>`, has one `await`, and awaits a non-generic `ValueTask` in a top-level statement after at least one preceding statement. The method builds a state machine even when the `ValueTask` completed synchronously. The fix is a non-async entry method that checks `IsCompletedSuccessfully`, returns `Task.FromResult(...)` on the completed path, and calls an async helper for the pending path. A `ValueTask<T>`, a non-generic `Task` return, an await on another type, multiple awaits, an await inside `try`, and an await with no preceding statement stay silent. No code fix, because the rewrite changes where exceptions surface and needs a helper.

### E128412: Required JSON constructor parameter has no default

Flags a nullable constructor parameter without a default value on a type that System.Text.Json deserializes with `RespectRequiredConstructorParameters` enabled. System.Text.Json treats a parameter without a default as required, so a payload that omits the property fails deserialization. The rule reads a source-generation context whose `JsonSourceGenerationOptions` enables the option and a `JsonSerializer.Deserialize` or `DeserializeAsync` call whose options expression enables the option. The options expression can be a constructed options object or a local or same-tree field initializer. A parameter that also has a default value stays silent, and so does a type that has a parameterless constructor beside the parameterized one with no `[JsonConstructor]`. The code fix adds a null default when every following parameter already has a default value or the reported one is last. It declines when a later parameter has no default value.

```csharp
// Before (warns)
public sealed record FieldChange(string? OldValue);

// After
public sealed record FieldChange(string? OldValue = null);
```

### E128413: `HttpClient.Timeout` at or below the pipeline timeout

Flags an `HttpClient.Timeout` assignment inside an `AddHttpClient` configure lambda when the same chain applies `AddStandardResilienceHandler` and the client timeout is at or below the pipeline total timeout. The client timeout caps the whole request, so the pipeline never gets its full retry and attempt budget. The rule reads an inline `TimeSpan.From*` constant for the client timeout. It reads an inline `TotalRequestTimeout.Timeout` constant from the standard handler configure lambda, and falls back to the 30 second Polly default when the chain passes no lambda. An unrecognized write to `TotalRequestTimeout`, such as replacing the object or a compound assignment, keeps the chain silent instead of comparing against the default. A computed timeout, a method-group configuration, a custom `AddTimeout` chain, and a chain without `AddStandardResilienceHandler` stay silent. No code fix, because the safe values depend on the endpoint and the retry policy.

```csharp
// Before (warns)
services.AddHttpClient("api", client => client.Timeout = TimeSpan.FromSeconds(30))
    .AddStandardResilienceHandler();

// After
services.AddHttpClient("api", client => client.Timeout = TimeSpan.FromSeconds(45))
    .AddStandardResilienceHandler();
```

### E128414: `JsonElement` parsed through a document or serializer

Flags `JsonSerializer.Deserialize<JsonElement>` and a `JsonDocument.Parse` local that returns `RootElement.Clone()` when default options apply. `JsonElement.Parse` builds the same detached element without the wrapper. The rule accepts the input types that `JsonElement.Parse` takes: `string`, `ReadOnlySpan<char>`, and `ReadOnlySpan<byte>` for `Deserialize`, and `string`, `ReadOnlyMemory<char>`, and `ReadOnlyMemory<byte>` for `JsonDocument.Parse`. A null, default, or empty options construction counts as default. A behavior-changing options argument, a `JsonTypeInfo` overload, and a document whose root element escapes stay silent. The document shape requires the return to be the statement right after the local declaration.

The code fix rewrites both shapes to `JsonElement.Parse` and adds the `System.Text.Json` using when it is missing. A `ReadOnlyMemory` document input rewrites with `.Span` so the `ReadOnlySpan` overload compiles. A shape that fails the match, such as one with behavior-changing options, gets no fix.

```csharp
// Before (warns)
var element = JsonSerializer.Deserialize<JsonElement>(json);
using var doc = JsonDocument.Parse(json);
return doc.RootElement.Clone();

// After
var element = JsonElement.Parse(json);
return JsonElement.Parse(json);
```

### E128415: `StringBuilder` snapshot through `ToString` plus `Clear`

Flags a local snapshot built as `new StringBuilder(source.ToString())` when a later `source.Clear()` call empties the source and no statement between them reads the source. The created object must be a `StringBuilder`. The fix rewrites the pair to `TypeName.MoveChunks(source)`, using the resolved declared type, which transfers the chunks to the snapshot and clears the source without a throwaway string. The fix applies only when the compilation declares `MoveChunks`.

```csharp
// Before (warns)
var snapshot = new StringBuilder(source.ToString());
source.Clear();

// After
var snapshot = StringBuilder.MoveChunks(source);
```

### E128416: `IPAddress.TryParse` with a discarded result

Flags an `IPAddress.TryParse` or `TryParseUtf8` call whose out argument is a discard and whose result is consumed as a boolean, returned, or discarded. `IPAddress.IsValid` and `IPAddress.IsValidUtf8` validate the input without constructing an address instance. A call whose out value is used stays silent. The fix applies only when the compilation declares the matching `IsValid` member.

```csharp
// Before (warns)
if (IPAddress.TryParse(text, out _)) { ... }

// After
if (IPAddress.IsValid(text)) { ... }
```

### E128417: Prefix-count loop reimplements `CommonPrefixLength`

Flags a `while` loop whose condition bounds an index by both input lengths and compares both elements, with a body that only increments the index. The receivers must share an element type, and the index local must start at constant zero. `MemoryExtensions.CommonPrefixLength` computes the same count on the vector path. The fix replaces the loop with an assignment of the `CommonPrefixLength` result to the index variable and adds `.AsSpan()` to string operands. The fix applies only when the compilation declares `CommonPrefixLength`.

### E128418: First-match loop reimplements a `MemoryExtensions` search

Flags a `for` loop that returns the first non-whitespace index or the first index inside a character range. The loop must be followed by `return -1`. A whitespace check must pass exactly `receiver[i]` to static `char.IsWhiteSpace`. A range check can use `text[i] >= low && text[i] <= high` or `text[i] is >= low and <= high`, with `char`-typed movable bounds or in-range integer constants. The fix replaces the loop and the `-1` return with the matching search call. The fix applies only when the compilation declares the matching search method.

### E128419: Closed type serialized without `InferClosedTypePolymorphism`

Flags a generic `JsonSerializer.Serialize` or `Deserialize` call whose type argument is a `closed` type and whose options do not set `InferClosedTypePolymorphism` to `true`. Derived members then leave the payload with no error. The fix inserts a `JsonSerializerOptions` with the property set, adds the assignment to an options initializer, or flips a `false` literal to `true`. A variable options argument keeps the report and offers no fix. The fix applies only when the compilation declares the property.

### E128420: `HybridCache` entry created without explicit options

Flags a `HybridCache.GetOrCreateAsync` call with no `HybridCacheEntryOptions` argument. The entry then follows the cache default expiration instead of a per entry policy. No code fix applies, because the expiration value is a caller decision.

### E128421: Bound options property type is not configuration-bindable

Flags a public settable property on a type bound through `AddOptions<T>().Bind(...)`, `BindConfiguration(...)`, or `Configure<T>(IConfiguration)` when the configuration binder cannot convert the property from a value or bind it as a complex type. The rule allows primitives, `string`, enums, nullable forms of allowed types, `DateTime`, `DateTimeOffset`, `TimeSpan`, `Guid`, `Uri`, `Version`, arrays, collections, types with `TypeConverterAttribute`, framework types, complex types with public settable properties or a public constructor, and records with a constructor. A `ByteSize` or similar non-framework type with no converter and no settable state is reported at the property. No code fix.

### E128422: Shared state file is written in place

Flags `File.Create(...)` and `File.WriteAll*` calls that write a persistent state path in a member that serializes state. The path must come from a field or property of the enclosing type that the type also reads back through a `File` read call. A path under `Path.GetTempPath()`, a random or GUID file name, and an export-only type stay silent. The rule notes a path under `LocalApplicationData` in the message.

The code fix accepts `File.Create` in a `using` declaration or `using` statement and `File.WriteAll*` in an expression statement when the path is a simple identifier or member chain. It writes a random temp file in the target directory, commits it with `File.Move(..., overwrite: true)`, and deletes the temp file in a guarded `finally` block. It declines when the member reads or catches, when the stream is used after the serialize call, or when `File.Move(string, string, bool)` is absent.

### E128423: `FindNode` omits the innermost tie break for an invocation

Flags a `SyntaxNode.FindNode` call that omits `getInnermostNodeForTie: true`, or sets it to a value that is not the constant `true`, when the result is expected to be an `InvocationExpressionSyntax`. A shared span with an argument node makes `FindNode` return the argument instead of the invocation, so the code fix declines silently. The rule reads a direct pattern match, an `as` expression, a cast, and a local variable that later feeds one of those forms. It also flags a `RegisterNodeFix<InvocationExpressionSyntax>` call without the tie-break argument. A result that expects another node kind stays silent.

The code fix appends `getInnermostNodeForTie: true`, or replaces a `false` literal with `true`. It declines a non-constant flag expression.

### E128424: Timeout `CancellationTokenSource` is not linked to the caller token

Flags a local timeout `CancellationTokenSource` in a member that takes a `CancellationToken` when the source token reaches an awaited call and no `CreateLinkedTokenSource` call combines the source token with the caller token. A timeout source is a constructor with an argument or a source that later calls `CancelAfter`. The rule follows a direct `.Token` member access, a local token alias, and a linked source over the timeout token. It reports the constructor expression and names the source variable and caller token. No code fix.

### E128425: Benchmark body constructs a target with side-effecting setup

Flags a `new T(...)` expression in a method marked `[Benchmark]` when `T` is declared in source and a constructor in its chain calls `Process.Start`, a same-type helper that calls one, or `File` or `Directory` I/O. The measured operation then includes process or file setup. The walk follows same-type constructor and method calls up to three levels. BCL types, trivial constructors, a method without the BenchmarkDotNet attribute, and a compilation without `BenchmarkDotNet.Attributes.BenchmarkAttribute` stay silent. No code fix.

### E128426: Async fast path ignores a canceled token

Flags an `async` method that takes a `CancellationToken` and returns `Task<T>` or `ValueTask<T>` for an acquired resource type when a return expression appears before any reference to the token parameter. An acquired resource type is `WaitHandle` or a type whose name ends in `Lease`, `Handle`, `Permit`, `Slot`, or `Reservation`. The rule requires a later token reference in the same method. A check before the first return, a token check inside the lock, a token argument in the first return, and a method that never observes the token stay silent.

The code fix inserts `cancellationToken.ThrowIfCancellationRequested();` as the first statement. It declines when any return expression is not a new object, an `await`, or inside a lock, so a cached fast path keeps its contract.

### E128427: Faulted single-flight entry stays in the map

Flags a `TrySetException` call in a rethrowing `catch` block when its `TaskCompletionSource` comes from a `ConcurrentDictionary` field that the same type uses as a single-flight cache. The map value is a task, a `TaskCompletionSource`, or a type with a task or source member. The `GetOrAdd`, indexer, or local assignment supplies the key expression. The rule stays silent when the catch removes or replaces the entry, does not rethrow, or carries a comment or method name that declares failure memoization. It reports at the `TrySetException` call with the map field name.

The code fix inserts `_ = map.TryRemove(key, out _);` before the statement that completes the entry. It accepts a literal, identifier, `this`, or member-chain key whose root is in scope in the catch. It declines an invocation key, a key local declared inside the `try` block, and a call outside a statement list.

### E128428: Test method returns early when a fixture is missing

Flags an xUnit `[Fact]` or `[Theory]` method that returns early under an `if` guard whose condition checks `File.Exists` or `Directory.Exists` for a missing fixture. The condition can negate the check with `!`, `== false`, or `is false`, or combine it with other checks. The missing fixture then turns the test into a pass with no assertion run. A guard that calls `Assert.Skip`, `Assert.SkipWhen`, `Assert.SkipUnless`, `Skip.If`, or `Assert.Fail`, a guard that throws, a `[Fact(Skip = ...)]` attribute, a helper method, and a `Dispose` cleanup stay silent. A positive existence check stays silent. No code fix.

```csharp
// Before (warns)
if (!File.Exists("fixture.html"))
{
    return;
}

// After
Assert.SkipWhen(!File.Exists("fixture.html"), "The fixture is missing.");
```

### E128429: Process kill catch omits documented exceptions

Flags a filtered catch around `Process.Kill(entireProcessTree: true)` whose positive type pattern omits `AggregateException`, `NotSupportedException`, `Win32Exception`, or `InvalidOperationException`. A `||` chain of type tests counts each tested type. A sibling or outer catch-all, a full pattern, and an unfiltered catch stay silent. `Kill()` and `Kill(false)` stay silent.

The code fix adds each missing exception type to the filter with `or`. It qualifies a type when its short name does not resolve to that type. It declines negated patterns, patterns that declare a variable, and filters without an `is` pattern.

### E128430: Concurrent dictionary count gate before TryGetValue is redundant

Flags `Count > 0`, `Count != 0`, the reversed forms, or `!IsEmpty` before a direct `TryGetValue` operand in an `&&` condition. Both operands must use the same local, parameter, or readonly field. The lookup key must be a constant, local, or parameter. Only local or parameter reads can separate the operands. `Count` and `IsEmpty` acquire bucket locks. `TryGetValue` already returns false for a missing key.

The code fix drops the gate operand and keeps the other operands.

### E128431: JSON source context mismatches HTTP JSON options

Flags a source-generated `JsonSerializerContext` registered by `ConfigureHttpJsonOptions` when its generated options differ from the HTTP JSON options. The rule compares the properties that `JsonSerializerContext.IsCompatibleWithOptions` checks: `PropertyNamingPolicy`, `DefaultIgnoreCondition`, `RespectNullableAnnotations`, `IgnoreReadOnlyFields`, `IgnoreReadOnlyProperties`, and `IncludeFields`. A context with no `JsonSourceGenerationOptions` attribute, a context that omits `JsonSerializerDefaults.Web`, a context that sets an explicit `JsonKnownNamingPolicy.CamelCase` naming policy with the remaining options at their defaults, and a context that sets one compared property to a non-HTTP value are each classified from the attribute. A lambda that changes another serializer option, adds a converter, or passes the options parameter elsewhere stays silent because the ambient options are unknown.

The code fix adds `JsonSerializerDefaults.Web` to the context attribute, adds the attribute when it is missing, or replaces `JsonSerializerDefaults.General`. It declines when another compared property still differs or when an explicit naming policy overrides the constructor default.

### E128432: Minimal API handler wraps the result value

Flags an expression-bodied minimal API handler lambda passed to a `Delegate` endpoint mapping overload whose body is `TypedResults.Ok(value)`, `TypedResults.Json(value)`, `Results.Ok(value)`, or `Results.Json(value)` with one argument. Returning the value directly lets the endpoint choose the typed serialization path at build time instead of allocating and executing a result wrapper on each request. A method handler, a block body, an async lambda, a declared lambda return type, a second argument such as a status code or options, a string value, a nullable or target-typed value, an object-typed value, a task value, and a generic wrapper whose type argument differs from the value type stay silent.

The code fix replaces the wrapper call with its value expression.

### E128433: Extension indexer on an array or string is ignored

Ships in the Roslyn 5.12 build, so it needs the .NET SDK 11.0 or later.

Flags an extension indexer declared in an extension block whose receiver type is an array or `string`. Element access on an array or a string never considers an extension indexer, so the declaration is dead API. The compiler reports no diagnostic on the declaration. An extension indexer on any other receiver type stays silent. No code fix: renaming or removing the declaration changes the API.

### E128434: Deferred sequence extension indexer inside a loop

Ships in the Roslyn 5.12 build, so it needs the .NET SDK 11.0 or later.

Flags an element access bound to an extension indexer on a deferred `IEnumerable<T>` receiver inside a loop. The access must use an index that changes with the loop. Each access walks the sequence, so the loop turns a linear walk into quadratic work. A receiver with an instance indexer, a constant index, a read outside a loop, and a read inside a lambda stay silent. No code fix: materializing the sequence changes deferred evaluation.

### E128435: Union or closed-hierarchy switch statement omits a case type

Ships in the Roslyn 5.12 build, so it needs the .NET SDK 11.0 or later.

Flags a switch statement over a union or a closed hierarchy that has no arm for a case type and no default section that throws. CS8509 checks only switch expressions, so the missing case type falls through silently. A switch expression, an open base type, a switch that ends in a null, discard, or `var` arm, and a switch with a throwing default stay silent. E128220 owns the discard or `var` arm in a switch expression, and E128088 owns the enum switch. No code fix: the arm body belongs to the developer.

### E128436: Union or closed-hierarchy switch expression has no null arm

Ships in the Roslyn 5.12 build, so it needs the .NET SDK 11.0 or later.

Flags an exhaustive switch expression over a union or a closed hierarchy that has no null arm. A default union has a null `Value`, so the switch expression throws `SwitchExpressionException` at runtime with no compiler warning. An unguarded null, discard, or `var` pattern stays silent, including inside parentheses or an `or` pattern. A switch with a missing case type and an open base type stay silent. E128220 owns the discard or `var` arm. No code fix: the null arm body is a design choice.

### E128437: Union with multiple object-shaped cases has no JSON classifier

Ships in the Roslyn 5.12 build, so it needs the .NET SDK 11.0 or later.

Flags a union that a `System.Text.Json.JsonSerializer` call uses in the compilation when the union has two or more object-shaped case types and no `JsonUnion` `TypeClassifier`. Serialization writes the active case with no type marker, so deserialization of two object shapes is ambiguous and throws. A union with one object-shaped case, value-only cases, a `TypeClassifier`, and a union that no serializer call uses stay silent. No code fix: the classifier or an explicit discriminator is an API contract choice.

### E128458: Ring-buffer snapshot copies one element at a time

Flags a descending `for` loop that copies a `List<T>` ring-buffer snapshot into an array one element at a time. The loop walks an index from a value minus one, wraps at zero to `size - 1`, assigns `result[i] = source[index]`, decrements the index, and checks cancellation on every element. The list length must be clamped to the loop bound with `Math.Clamp(..., 0, size)`, and the target array must use that same bound. The rule stays silent when the loop has another statement, the source is an array, the bound is not clamped, or a written local changes before the loop.

The code fix uses `List<T>.CopyTo` and `Array.Reverse` when a stable token cannot be canceled and the bounds permit a bulk copy. It keeps the original loop for other cases and skips token evaluation when the count is zero. It offers no fix when it cannot preserve token evaluation or when code outside the loop uses the index.

### E128459: Logging providers remain after raising the minimum log level

Flags an `ILoggingBuilder.SetMinimumLevel` call with `Warning`, `Error`, `Critical`, or `None` when the same logging builder has no `ClearProviders` call in the enclosing member or compilation unit. Raising the level suppresses messages, but the host still creates an Activity and a logging scope per request while a provider is registered. The rule stays silent for `Information` and lower, for a different builder that calls `ClearProviders`, and for a chained `ClearProviders().SetMinimumLevel(...)` call. No code fix: removing providers removes warning and error logs, which is an application policy choice.

### E128460: Non-async Task method returns `Task.FromResult`

Reports a non-async method that returns `Task` or `Task<T>` and returns `Task.FromResult(...)` on at least one path. A completed path allocates a Task object; a `ValueTask` return avoids that allocation. The rule is silent unless the project sets `e128_prefer_valuetask_return = true`, because changing the return type changes the API contract. It skips async methods, iterators, `ValueTask` returns, overrides, virtual methods, interface implementations, and `FromResult` calls inside a nested function or lambda. No code fix: the return type change needs an API review.

### E128461: Direct PipeReader Deserialization

Reports an inline `PipeReader.AsStream()` argument to `JsonSerializer.DeserializeAsync` or `DeserializeAsyncEnumerable` when the matching reader overload exists. The rule defaults to Info. No automatic fix: the caller must confirm reader completion and cancellation behavior.

### E128462: Direct UTF-8 JSON Serialization

Reports `Encoding.UTF8.GetBytes(JsonSerializer.Serialize(...))` when the compilation provides a matching `SerializeToUtf8Bytes` overload. The rule defaults to Info. The fix replaces the two calls with that overload. Decoding UTF-8 before deserialization stays silent.

### E128464: Unobserved Task.WhenEach Item

Reports an `await foreach` loop over a direct `Task.WhenEach` call when the loop never reads the completed task. The rule defaults to Warning. It skips cases where other code can observe the inputs. No automatic fix: awaiting the task can change when the loop stops.

### E128465: Bounded Channel TryWrite Result Is Discarded

Reports a `ChannelWriter<T>.TryWrite` statement that ignores its result when every visible channel creation is bounded and uses the wait mode. The rule defaults to Warning. It skips unbounded and drop modes, an explicit `_ =` discard, and channels with an unknown source. No automatic fix: the caller chooses rejection, waiting, or retry.

### E128466: Channel Writer Is Never Completed

Reports a local channel that one scope writes and reads but never completes with `Complete` or `TryComplete`. The rule defaults to Warning. It skips a channel or writer that escapes the scope. No automatic fix: the producer owns the completion point.

### E128467: Parallel Body Mutates a Non-Concurrent Collection

Reports a `Parallel.For`, `ForEach`, `ForEachAsync`, or `Invoke` lambda that calls a mutating method on a captured collection from `System.Collections.Generic`. For `Invoke`, the rule reports only when two actions mutate the same collection. The rule defaults to Warning. It skips calls inside `lock`, collections created in the body, and lambda parameters. No automatic fix.

### E128468: Field Write Follows Value Task Source Completion

Reports a write to a field of the current instance after `SetResult` or `SetException` on a mutable `ManualResetValueTaskSourceCore<T>` field of that instance in the same block. A continuation can run before the write. The rule defaults to Warning. No automatic fix: the reset order belongs to the source design.

### E128469: Task.WhenAny Drain Loop

Reports a `while (collection.Count > 0)` or `!= 0` loop that calls `Task.WhenAny` on the collection and removes the completed task when `Task.WhenEach` is available. Throttle loops and loops that add tasks stay silent. The rule defaults to Info. No automatic fix: a rewrite must keep fault handling and observation order.

### E128470: Wait Registration Captures ExecutionContext

Reports `ThreadPool.RegisterWaitForSingleObject` outside a static field initializer when `UnsafeRegisterWaitForSingleObject` is available. The rule defaults to Info. No automatic fix: the unsafe call hides culture, principal, activity, and `AsyncLocal` state from the callback.

### E128471: Keyed HttpClient Registered as Transient

Reports an explicit `ServiceLifetime.Transient` on a keyed `HttpClient` registration through `AddAsKeyed`. The container then holds every client and handler it resolves. The rule defaults to Warning. No automatic fix: the lifetime changes instance sharing.

### E128472: HTTP JSON Options Disable the Fast Path

Reports a converter addition when the same HTTP JSON options callback registers a generated context and clears the default encoder. A converter prevents use of the generated serialization handler with those options. The rule defaults to Info. No automatic fix: removing a converter can change the JSON contract.

### E128473: UTF-8 Text Result Sets the Default Status Code

Reports a UTF-8 `Results.Text` or `TypedResults.Text` call that passes a constant status code of 200. The rule defaults to Info. No automatic fix: omitting the status code preserves the status that middleware or a filter set earlier.

### E128474: Typed Header Collection Read Only for a Count

Reports a typed `AcceptEncoding` or `ContentEncoding` collection whose `Count` only tests for values. The rule defaults to Info. No automatic fix: `NonValidated.TryGetValues` also returns true for a header that holds only invalid values.

### E128475: Frozen Conversion Drops the Source Comparer

Reports `ToFrozenDictionary` or `ToFrozenSet` with no comparer when the visible source collection uses a non-default comparer. The frozen copy then misses keys that the source finds. The rule defaults to Warning. It skips unknown comparers and sources it cannot trace. No automatic fix.

### E128476: Alternate Lookup Comparer Does Not Support the Alternate Key

Reports `GetAlternateLookup<T>()` when the visible collection comparer cannot support the alternate key, which throws `InvalidOperationException`. The rule defaults to Warning. No automatic fix.

### E128477: Per-Byte Hex Loop

Reports a loop whose only statement appends `ToString("x2")` or `ToString("X2")` of each byte to a `StringBuilder`. `Convert.ToHexString` or `Convert.ToHexStringLower` replaces the loop. The rule defaults to Info. No automatic fix.

### E128481: Regex Match Count Without Materialization

Reports `regex.Matches(input).Count` when the compilation provides `Regex.Count(string)`. Calls that take a start index and calls that use the match collection stay silent. The diagnostic defaults to Info. No code fix.

### E128482: Route Group Overrides Endpoint Antiforgery Requirement

Reports an endpoint with explicit antiforgery-required metadata when the same route group calls `DisableAntiforgery`. The group convention runs after endpoint metadata. The rule defaults to Warning. It skips aliases, conditional calls, escaping groups, and metadata that it cannot prove. No automatic fix: the developer must choose the policy owner.

### E128483: Discarded Task Callee Catches Only Specific Exceptions

Reports a discard assignment `_ = CallAsync()` that drops a `Task` or `ValueTask` when the called source method has catch clauses and none of them catches `System.Exception` without a filter. An exception outside the catch clauses faults an unobserved task. The rule follows a method that only returns another call's task. It skips a metadata or interface callee, a callee with no catch clause, a callee with a catch-all, catches inside a nested lambda or local function, and a task that is stored, returned, passed, or awaited. The rule defaults to Warning. No automatic fix: the caller chooses whether to observe the task or catch every exception in the callee.

## Requirements

- .NET SDK 10.0+ (Roslyn 5.9 host compiler required, and an older host fails with `E128PKG0001`)
- Visual Studio 2022 17.8+, Rider 2024.1+, or `dotnet build` from CLI

## License

MIT. See the [analyzer license](https://github.com/e128/dotnet-reference/blob/main/src/E128.Analyzers/LICENSE).
