## Release 3.50.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128483 | E128-Reliability | Warning | A discarded task call runs a source method that catches only specific exceptions.

## Release 3.49.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128461 | E128-Performance | Info | JsonSerializer can read a PipeReader directly instead of using a stream adapter.
E128462 | E128-Performance | Info | Serialize JSON directly to UTF-8 bytes instead of encoding the serialized string.
E128464 | E128-Reliability | Warning | A Task.WhenEach loop discards the completed task.
E128465 | E128-Reliability | Warning | A bounded channel write discards the TryWrite result.
E128466 | E128-Reliability | Warning | A local channel is written and read without completing its writer.
E128467 | E128-Reliability | Warning | A parallel callback mutates a shared non-concurrent collection.
E128468 | E128-Reliability | Warning | A field write follows completion of a value task source.
E128469 | E128-Performance | Info | A loop drains tasks with WhenAny and Remove.
E128470 | E128-Performance | Info | A wait registration captures the caller's execution context.
E128471 | E128-Reliability | Warning | A keyed HttpClient registration explicitly uses the transient lifetime.
E128472 | E128-Performance | Info | HTTP JSON options prevent use of the generated serialization fast path.
E128473 | E128-Performance | Info | A UTF-8 text result explicitly sets the default status code.
E128474 | E128-Performance | Info | A typed header collection is read only to test for values.
E128475 | E128-Reliability | Warning | A frozen collection conversion drops a known source comparer.
E128476 | E128-Reliability | Warning | GetAlternateLookup uses a comparer that does not support the alternate key.
E128477 | E128-Performance | Info | A loop formats each byte as a separate hex string.
E128481 | E128-Performance | Info | A Regex match collection is used only for its count.
E128482 | E128-Security | Warning | A route group overrides an explicit endpoint antiforgery requirement.

## Release 3.48.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128001 | E128-Design | Warning | E128-Design | Warning | Matches path words, not substrings, so direction and profile stay silent. Skips an override and an interface implementation, because the parameter type is fixed. Ignores a local that the method assigns again.
E128003 | E128-Design | Warning | E128-Design | Warning | Stays silent inside nameof.
E128006 | E128-Style | Warning | E128-Style | Warning | Targets Encoding.Default on .NET 10 and later, stays silent inside nameof, and the fix keeps UTF-8 without a byte order mark.
E128008 | E128-Design | Warning | E128-Design | Warning | Stays silent inside nameof, and reports GetAwaiter only when GetResult follows.

## Release 3.47.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128030 | E128-Design | Warning | E128-Design | Info | Default severity raised from Info to Warning.
E128184 | E128-Security | Warning | E128-Security | Info | Default severity raised from Info to Warning.
E128197 | E128-Reliability | Warning | E128-Reliability | Info | Default severity raised from Info to Warning.
E128202 | E128-Security | Warning | E128-Security | Info | Default severity raised from Info to Warning.
E128271 | E128-Performance | Warning | E128-Performance | Info | Default severity raised from Info to Warning.
E128272 | E128-Security | Warning | E128-Security | Info | Default severity raised from Info to Warning.
E128319 | E128-Reliability | Warning | E128-Reliability | Info | Default severity raised from Info to Warning.
E128320 | E128-Reliability | Warning | E128-Reliability | Info | Default severity raised from Info to Warning.
E128324 | E128-Reliability | Warning | E128-Reliability | Info | Default severity raised from Info to Warning.
E128362 | E128-Performance | Warning | E128-Performance | Info | Default severity raised from Info to Warning.
E128364 | E128-Testing | Warning | E128-Testing | Info | Default severity raised from Info to Warning.
E128371 | E128-Performance | Warning | E128-Performance | Info | Default severity raised from Info to Warning.
E128372 | E128-Performance | Warning | E128-Performance | Info | Default severity raised from Info to Warning.
E128373 | E128-Performance | Warning | E128-Performance | Info | Default severity raised from Info to Warning.
E128398 | E128-Style | Warning | E128-Style | Info | Default severity raised from Info to Warning.
E128411 | E128-Performance | Warning | E128-Performance | Info | Default severity raised from Info to Warning.

## Release 3.46.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128458 | E128-Performance | Warning | Ring-buffer snapshot copies one element at a time
E128459 | E128-Performance | Warning | Logging providers remain after raising the minimum log level
E128460 | E128-Performance | Warning | Non-async Task method returns Task.FromResult

## Release 3.45.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128433 | E128-Design | Warning | Extension indexer on an array or string is ignored
E128434 | E128-Performance | Warning | Deferred sequence extension indexer inside a loop
E128435 | E128-Design | Warning | Union or closed-hierarchy switch statement omits a case type
E128436 | E128-Design | Warning | Union or closed-hierarchy switch expression has no null arm
E128437 | E128-Reliability | Warning | Union with multiple object-shaped cases has no JSON classifier

## Release 3.44.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128431 | E128-Reliability | Warning | JSON source context mismatches HTTP JSON options
E128432 | E128-Performance | Warning | Minimal API handler wraps the result value

## Release 3.43.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128429 | E128-Reliability | Warning | Process kill catch omits documented exceptions
E128430 | E128-Performance | Warning | Concurrent dictionary count gate before TryGetValue is redundant

## Release 3.42.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128428 | E128-Testing | Warning | Test method returns early when a fixture is missing

## Release 3.40.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128421 | E128-Design | Warning | Bound options property type is not configuration-bindable
E128422 | E128-Reliability | Warning | Shared state file is written in place
E128423 | E128-Reliability | Warning | FindNode omits the innermost tie break for an invocation
E128424 | E128-Reliability | Warning | Timeout CancellationTokenSource is not linked to the caller token
E128425 | E128-Performance | Warning | Benchmark body constructs a target with side-effecting setup
E128426 | E128-Reliability | Warning | Async fast path ignores a canceled token
E128427 | E128-Reliability | Warning | Faulted single-flight entry stays in the map

## Release 3.39.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128415 | E128-Performance | Warning | StringBuilder snapshot through ToString plus Clear
E128416 | E128-Performance | Warning | IPAddress.TryParse with a discarded result
E128417 | E128-Performance | Warning | Prefix-count loop reimplements CommonPrefixLength
E128418 | E128-Performance | Warning | First-match loop reimplements a MemoryExtensions search
E128419 | E128-Reliability | Warning | Closed type serialized without InferClosedTypePolymorphism
E128420 | E128-Reliability | Warning | HybridCache entry created without explicit options

## Release 3.38.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128413 | E128-Reliability | Warning | HttpClient timeout at or below the pipeline timeout
E128414 | E128-Reliability | Warning | JsonElement parsed through a document or serializer

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128135 | E128-Performance | Warning | E128-Performance | Warning | Also reports the Average reduction shape and matches generic TensorPrimitives reductions.
E128227 | E128-Security | Warning | E128-Security | Warning | Also reports HttpClient.GetStringAsync and GetByteArrayAsync reads with no size bound.
E128255 | E128-Performance | Warning | E128-Performance | Warning | Also reports loops for Clamp, LeadingZeroCount, ConvertTruncating, Decrement, Increment, Remainder, Divide, IsNaN, and IsPow2.

## Release 3.37.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128412 | E128-Reliability | Warning | Required JSON constructor parameter has no default

## Release 3.36.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128411 | E128-Performance | Info | Async method over a synchronously completed ValueTask

## Release 3.35.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128103 | E128-Reliability | Warning | E128-Reliability | Warning | Accepts `HttpClient:name` entries in `e128_registered_services` for named client registrations in another compilation.
E128157 | E128-Security | Warning | E128-Security | Warning | Treats a compound qualifier before a `Hash` suffix as hash, so a plain content hash comparison stays silent.
E128217 | E128-Performance | Warning | E128-Performance | Warning | Reports a return only when the method returns existing storage. A return diagnostic asks for a reference return instead of `in`. A helper that only throws stays silent.

## Release 3.34.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128399 | E128-Performance | Warning | Struct equality uses default ValueType.Equals
E128400 | E128-Performance | Warning | Generic switch boxes nullable and enum values
E128401 | E128-Performance | Warning | Interpolated exception message built inline in a hot method
E128402 | E128-Performance | Warning | Throw helper method lacks DoesNotReturn
E128403 | E128-Performance | Warning | decimal.GetBits allocates an int array
E128404 | E128-Performance | Warning | Convert.ChangeType inside a loop
E128405 | E128-Performance | Warning | Expression delegate compiled once in generic code never tiers
E128406 | E128-Performance | Warning | Stackalloc byte buffer written and read through BitConverter
E128407 | E128-Performance | Warning | BigInteger arithmetic in a 128-bit conversion
E128408 | E128-Performance | Warning | ConcurrentDictionary GetOrAdd closure capture
E128409 | E128-Performance | Warning | Non-generic enumerator boxes value-type elements
E128410 | E128-Performance | Warning | Generic virtual method call on a hot path

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128084 | E128-Performance | Warning | E128-Performance | Warning | Also reports a value-type `foreach` over `List<T>` and rewrites it to `CollectionsMarshal.AsSpan`.
E128207 | E128-Performance | Warning | E128-Performance | Warning | Also covers `GetGenericArguments`, `GetInterfaces`, `GetProperties`, `GetMethods`, `GetMembers`, and `GetCustomAttributes`.
E128217 | E128-Performance | Warning | E128-Performance | Warning | Lowers the size threshold to 16 bytes, includes known 16-byte metadata structs, and covers hot helper returns.

## Release 3.33.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128379 | E128-Security | Error | RSA use where a post-quantum algorithm is available
E128380 | E128-Security | Warning | Secret member printed by record ToString
E128381 | E128-Security | Info | Unzeroed key and password buffers
E128382 | E128-Security | Warning | Remote query string built by interpolation
E128383 | E128-Security | Warning | Credentials formatted into an ODBC connection string
E128384 | E128-Security | Warning | Regex replacement string built from a runtime value
E128385 | E128-Reliability | Warning | Placeholder await of a completed task
E128386 | E128-Reliability | Warning | Blocking wait in a synchronous function
E128387 | E128-Reliability | Warning | Task.Run wraps a single log call
E128388 | E128-Reliability | Warning | Add IDisposable interface
E128389 | E128-Reliability | Warning | Call Dispose(true)
E128390 | E128-Reliability | Warning | Call Dispose(false)
E128391 | E128-Reliability | Warning | SuppressFinalize on a sealed type
E128392 | E128-Reliability | Warning | Seal a class with no virtual DisposeAsyncCore
E128393 | E128-Reliability | Warning | Equals parameter without NotNullWhen
E128394 | E128-Reliability | Warning | Rethrow of a stored exception without ExceptionDispatchInfo
E128395 | E128-Reliability | Warning | Unsigned or int arithmetic that wraps before widening to long
E128396 | E128-Reliability | Warning | Exception message passed to a log method without the exception
E128397 | E128-Reliability | Warning | Assembly.GetTypes without a ReflectionTypeLoadException handler
E128398 | E128-Style | Info | Elapsed time measured by wall-clock subtraction

## Release 3.32.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128366 | Reliability | Warning | Redirected process stream is never read
E128367 | Reliability | Warning | Cancelled process wait leaves the child running
E128368 | Reliability | Warning | Unfiltered cancellation catch exits the loop
E128369 | Reliability | Warning | Async lambda passed to a synchronous overload
E128370 | Unsafe | Warning | Pointer from a fixed statement escapes its scope
E128371 | Performance | Info | ToArray copy before a span overload
E128372 | Performance | Info | Certificate RawData allocates a copy
E128373 | Performance | Info | gRPC metadata key is not lowercase
E128374 | Style | Warning | Variable is named underscore
E128375 | Testing | Warning | Test data source is named by a string
E128376 | Reliability | Warning | Symbol identity compared by display string
E128377 | Performance | Warning | Type resolution runs for every node
E128378 | Reliability | Warning | KeepNoTrivia removal drops directive lines

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128156 | E128-Security | Error | E128-Security | Error | Also covers `ClientWebSocketOptions` and `WinHttpHandler` certificate callbacks.
E128269 | E128-Reliability | Warning | E128-Reliability | Warning | Also reports a `GetSyntax` call that supplies the location argument of `Diagnostic.Create`.

## Release 3.30.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128365 | Design | Warning | Nullable error string in a tuple return type

## Release 3.29.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128008 | E128-Design | Warning | E128-Design | Warning | Stays silent inside a synchronous-only override or interface implementation, matching the E128093 guard.
E128080 | E128-Design | Error | E128-Design | Error | Reports a record positional parameter once, not once each for the parameter and its synthesized member.

## Release 3.28.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128045 | E128-Design | Warning | E128-Design | Warning | The terminal-adapter exemption matches the interface name in any namespace, so a consumer's own ITerminalWriter or ITerminalPrompt implementation stays silent.
E128066 | E128-Performance | Warning | E128-Performance | Warning | A call whose receiver is a Skip view stays silent, because the view enumerates only up to the skip count plus the early exit.
E128078 | E128-Reliability | Warning | E128-Reliability | Warning | The element type comes from the rightmost compound selector, because that compound is the subject QuerySelector matches.
E128080 | E128-Design | Error | E128-Design | Error | The ChunkSize suffix is removed, because chunk sizes in text splitting APIs count characters or tokens, not bytes.
E128152 | E128-Performance | Warning | E128-Performance | Warning | The documented constant-bound exemption names a compile-time constant. A loop bound read from a parameter still raises the tier.
E128226 | E128-Performance | Warning | E128-Performance | Warning | A set whose Add result gates control flow stays silent, because the collection expression cannot express a dedup gate.
E128288 | E128-Reliability | Warning | E128-Reliability | Warning | A disposed captured primary constructor parameter stays silent, because the compiler lowers it into an instance field the instance owns.

## Release 3.26.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128346 | Security | Warning | Forwarded headers trust boundary removed
E128347 | Security | Warning | Database connection without enforced TLS
E128348 | Security | Warning | Sensitive diagnostics enabled outside development
E128349 | Security | Warning | Fixed salt in password-based key derivation
E128350 | Reliability | Warning | Unobserved task result
E128351 | Reliability | Warning | Type with a disposable field should implement IDisposable
E128352 | Reliability | Warning | Property returns a created disposable
E128353 | Reliability | Warning | Return type does not indicate disposal
E128354 | Reliability | Warning | Member mixes injected and created ownership
E128355 | Reliability | Warning | Member returns a created and cached disposable
E128356 | Reliability | Warning | Dispose a disposable asynchronously
E128357 | Reliability | Warning | Do not use a finalizer
E128358 | Reliability | Warning | Prefer a using statement
E128359 | Reliability | Warning | Dispose the previous value before reassignment
E128360 | Reliability | Warning | Do not lock on a publicly accessible instance
E128361 | Performance | Warning | Use span membership instead of IndexOf
E128362 | Performance | Info | Unnecessary async and await
E128363 | Style | Warning | Method too long
E128364 | Testing | Info | Sealed class passed to NSubstitute

## Release 3.25.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128345 | E128-Performance | Warning | Ported from ZeroAlloc.Analyzers ZA0302.
E128344 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0053.
E128343 | E128-Design | Warning | Ported from Meridian.Analyzer MER0011.
E128342 | E128-Performance | Warning | Ported from ZeroAlloc.Analyzers ZA0108.
E128341 | E128-Performance | Warning | Ported from ZeroAlloc.Analyzers ZA0301.
E128340 | E128-Performance | Warning | Ported from ZeroAlloc.Analyzers ZA0110.
E128339 | E128-Performance | Warning | Ported from ZeroAlloc.Analyzers ZA0803.
E128338 | E128-Design | Warning | Ported from Meridian.Analyzer MER0007.
E128337 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0010.
E128336 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0012.
E128335 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0050.
E128334 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0055.
E128333 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0056.
E128332 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0047.
E128331 | E128-Performance | Warning | Ported from ZeroAlloc.Analyzers ZA0111.
E128330 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0045.
E128329 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0043.
E128328 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0048.
E128327 | E128-Reliability | Warning | Ported from Meridian.Analyzer MER0059.
E128326 | Reliability | Warning | Core package version behind its group in Directory.Packages.props

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128192 | E128-Reliability | Warning | E128-Reliability | Warning | Reports a raw GetBuffer array that escapes before a written range.

## Release 3.22.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128003 | E128-Design | Warning | E128-Reliability | Warning | The rule lives in the Design folder, so the category now matches the source.
E128004 | E128-Design | Warning | E128-Reliability | Warning | The rule lives in the Design folder, so the category now matches the source.
E128071 | E128-Security | Error | E128-Security | Warning | The FIPS hash policy ships at error.
E128075 | E128-Security | Error | E128-Security | Warning | The FIPS random policy ships at error.
E128187 | E128-Performance | Info | E128-Performance | Warning | The cap is advisory, so the rule ships at info.
E128197 | E128-Reliability | Info | E128-Reliability | Warning | The month duration shape is advisory, so the rule ships at info.
E128324 | E128-Reliability | Info | E128-Reliability | Warning | The type-initializer write shape is advisory, so the rule ships at info.

## Release 3.21.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128299 | E128-Reliability | Warning | Reports a using expression that holds a Task of a disposable result instead of the result
E128300 | E128-Style | Warning | Reports an Async suffix that does not match the awaitable return type
E128301 | E128-Reliability | Warning | Reports legacy thread-switching calls such as ThreadHelper.Invoke, Dispatcher.Invoke, and SynchronizationContext.Post
E128302 | E128-Reliability | Warning | Reports Task.Wait, Task.WaitAll, Task.WaitAny, and GetResult on a configured awaiter
E128303 | E128-Reliability | Warning | Reports an await or return of a Task that the function did not start
E128304 | E128-Reliability | Warning | Reports a discarded SwitchToMainThreadAsync awaitable and offers an await fix
E128305 | E128-Reliability | Warning | Reports use of a main-thread type before a thread check or a switch to the main thread
E128306 | E128-Reliability | Warning | Reports Lazy of Task and JoinableTaskFactory.Run inside a Lazy value factory
E128307 | E128-Reliability | Warning | Reports a call that omits the JoinableTaskFactory or JoinableTaskContext overload
E128309 | E128-Design | Warning | Reports async void event-handler methods and local functions that E128007 does not inspect
E128310 | E128-Reliability | Warning | Reports an async lambda or anonymous method converted to a void delegate
E128311 | E128-Reliability | Warning | Reports JoinableTaskFactory.Run and JoinableTask.Join in a non-public member
E128312 | E128-Reliability | Warning | Reports a blocking call in an async context and offers an await of the Async sibling
E128313 | E128-Reliability | Warning | Reports JoinableTaskFactory.Run in a public sync method that has no Async sibling
E128314 | E128-Reliability | Warning | Reports ContinueWith and StartNew overloads that omit a TaskScheduler
E128315 | E128-Reliability | Warning | Reports a direct invocation of an AsyncEventHandler
E128316 | E128-Reliability | Warning | Reports a thread assertion inside a conditional or loop body
E128317 | E128-Reliability | Warning | Reports a thread assertion in an async method and offers a switch to the main thread
E128318 | E128-Reliability | Warning | Reports a dropped awaitable in a function that is not async
E128319 | E128-Reliability | Info | Reports a type that implements the VS IAsyncDisposable without System.IAsyncDisposable and offers a fix
E128320 | E128-Reliability | Info | Reports a type test on the VS IAsyncDisposable without a test for System.IAsyncDisposable
E128321 | E128-Reliability | Warning | Reports null returned from a Task-returning method and offers a completed task fix
E128322 | E128-Reliability | Warning | Reports a JoinableTaskContext created with a null SynchronizationContext and offers two fixes
E128323 | E128-Reliability | Warning | Reports ThreadStatic on an instance field, property, or event
E128324 | E128-Reliability | Warning | Reports initialization of a ThreadStatic member in a type initializer
E128325 | E128-Reliability | Info | Reports an async method whose only await ends the body and offers to remove async

## Release 3.20.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128107 | E128-Testing | Info | E128-Testing | Info | MagicConstantEcho counts a literal again when the condition reads a member or a shadowing lambda parameter that has the same name as a production parameter
E128108 | E128-Testing | Warning | E128-Testing | Warning | MagicConstantEcho counts a literal again when the condition reads a member or a shadowing lambda parameter that has the same name as a production parameter
E128162 | E128-Reliability | Warning | E128-Reliability | Warning | Reports a method group that is not an argument, such as a delegate assigned to a local, after Dispose

## Release 3.19.1

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128107 | E128-Testing | Info | E128-Testing | Info | MagicConstantEcho keeps silent on a literal returned from a branch the production method selects with its own parameter
E128220 | E128-Design | Warning | E128-Design | Warning | Code fix adds the missing case arms before the null arm, and its title names the SS019 conflict
E128200 | E128-Unsafe | Warning | E128-Unsafe | Warning | Code fix rewrites a non-escaping function pointer local as a Func or Action delegate

## Release 3.19.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128162 | E128-Reliability | Warning | E128-Reliability | Warning | Exempts a method group passed as an argument, such as an assertion helper.
E128217 | E128-Performance | Warning | E128-Performance | Warning | Skips an async method and an iterator, where `in` is illegal. Ships a code fix that adds `in` to the parameter and the call sites.

## Release 3.18.1

## Release 3.18.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128287 | E128-Reliability | Warning | Ported from IDisposableAnalyzers IDISP004.
E128286 | E128-Reliability | Warning | Ported from IDisposableAnalyzers IDISP001.
E128288 | E128-Reliability | Warning | Ported from IDisposableAnalyzers IDISP007.
E128289 | E128-Reliability | Warning | Ported from IDisposableAnalyzers IDISP011.
E128291 | E128-Reliability | Warning | Ported from IDisposableAnalyzers IDISP023.
E128290 | E128-Reliability | Warning | Ported from IDisposableAnalyzers IDISP013.
E128285 | E128-Security | Warning | Ported from DotnetSecurityAnalyzers DSA007.
E128284 | E128-Security | Warning | Ported from DotnetSecurityAnalyzers DSA006.
E128283 | E128-Security | Warning | Ported from DotnetSecurityAnalyzers DSA005.
E128282 | E128-Security | Warning | Ported from DotnetSecurityAnalyzers DSA003.
E128281 | E128-Security | Warning | Ported from DotnetSecurityAnalyzers DSA001.
E128292 | E128-Reliability | Warning | Guard predicate returns true from a catch block.
E128293 | E128-Security | Warning | Type is activated from a run-time name or bytes.
E128294 | E128-Security | Warning | gRPC detailed errors are enabled.
E128295 | E128-Security | Warning | gRPC call credentials are sent over a plaintext channel.
E128296 | E128-Security | Warning | Cipher uses a literal or reused IV or nonce.
E128297 | E128-Reliability | Warning | Command action discards the exit code.
E128298 | E128-Performance | Warning | Redundant QuerySelectorAll materialization before an enumerate-and-remove loop.

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128076 | E128-Reliability | Warning | E128-Reliability | Warning | Narrowed to live AngleSharp collections. QuerySelectorAll is a static snapshot.
E128165 | E128-Security | Warning | E128-Security | Warning | Widened to post-quantum private-key import sinks.
E128280 | E128-Reliability | Warning | E128-Reliability | Warning | Exempts assertion delegates such as Assert.ThrowsAsync.

## Release 3.15.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128280 | E128-Reliability | Warning | Ported from AsyncFixer AsyncFixer06.
E128279 | E128-Reliability | Warning | Ported from AsyncFixer AsyncFixer05.
E128278 | E128-Reliability | Warning | Ported from AsyncFixer AsyncFixer04.

## Release 3.14.1

## Release 3.14.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128275 | E128-Security | Warning | Ported from SecuritySharp.Analyzers SES1513.
E128276 | E128-Performance | Warning | Ported from PerformanceSharp.Analyzers PSH1022.
E128277 | E128-Reliability | Warning | Ported from HttpClient.Resilience.Analyzers HCR087.

## Release 3.13.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128273 | E128-Reliability | Warning | A `\s` escape in a RegexOptions.Multiline pattern matches a newline. Use `[ \t]` for horizontal whitespace.
E128274 | E128-Reliability | Warning | Synchronous directory enumeration in an async method blocks the caller. Move it off the async path.

## Release 3.12.4

## Release 3.12.3

## Release 3.12.2

## Release 3.12.1

## Release 3.12.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128272 | E128-Security | Info | Opt-in post-quantum migration review for classical encryption, signing, and key agreement.

## Release 3.11.2

## Release 3.11.1

## Release 3.11.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128270 | E128-Reliability | Warning | Pooled buffer rented and never returned
E128271 | E128-Performance | Info | MemoryStream round trip copies a byte array

## Release 3.10.2

## Release 3.10.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128269 | E128-Reliability | Warning | Declaration syntax from DeclaringSyntaxReferences is read with a SemanticModel in scope and no syntax tree check.

## Release 3.9.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128014 | E128-Reliability | Warning | E128-Reliability | Warning | Reads an escaped literal paren or dot as an atom, and compares two classes by membership. A markdown-link atomic group, `(\w+\))+`, and `([ab]+[cd])+` stay silent.
E128218 | E128-Design | Info | E128-Design | Info | Recognizes a two-member bool cluster, a separate-site lifecycle pair, a nullable union, and a nullable-plus-bool pair. Adds ref-alias, ref-return, Unsafe, and CompareExchange writes. Changes the title.
E128263 | E128-Security | Warning | E128-Security | Warning | Accepts a guarded `+=` separator append, a guarded separator conditional, and a parameter whose callers pass a safe root.

## Release 3.8.1

## Release 3.8.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128256 | E128-Security | Warning | A logger call passes a local filesystem path.
E128257 | E128-Design | Warning | A property on a configuration-bound options type is not public.
E128258 | E128-Reliability | Warning | A service lookup throws a generic exception with no key.
E128259 | E128-Design | Info | A type name is the plural of a sibling type.
E128260 | E128-Reliability | Warning | Retained memory is read after its owner is disposed.
E128261 | E128-Unsafe | Warning | Byte-wise access of a padded struct.
E128262 | E128-Design | Info | IHttpContextAccessor injected into a plain service.
E128263 | E128-Security | Warning | A containment test compares a root with no directory separator.
E128264 | E128-Security | Warning | Overlapping alternatives in a repeated [GeneratedRegex] group.
E128265 | E128-Security | Warning | Non-constant regex pattern with no timeout.
E128266 | E128-Security | Warning | Certificate chain result ignored or policy weakened.
E128267 | E128-Security | Warning | Decompression loop with no output bound.
E128268 | E128-Security | Warning | Symmetric key set from a text encoding.

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128033 | E128-Reliability | Warning | E128-Reliability | Warning | Resolves the Bind receiver type and accepts BindConfiguration.
E128013 | E128-Reliability | Warning | E128-Reliability | Warning | Counts three or more unbounded wildcards.
E128014 | E128-Reliability | Warning | E128-Reliability | Warning | Reports a repeated group whose last atom is optional.

## Release 3.7.1

## Release 3.7.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128254 | E128-Unsafe | Warning | A reflection write sets a static readonly field of a non-framework type. The runtime inlines the field, so the new value reaches no inlined read.
E128255 | E128-Performance | Warning | An element-wise loop over a float or double span reimplements TensorPrimitives.Add or TensorPrimitives.Multiply.

## Release 3.6.1

## Release 3.6.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128253 | E128-Performance | Warning | A struct used as a dictionary or set key without IEquatable&lt;T&gt; boxes the key on each lookup.

## Release 3.5.6

## Release 3.5.3

## Release 3.5.1

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128252 | E128-Performance | Info | Removed. The span API never avoids the allocation, because both Convert base64 calls take or return a string.

## Release 3.5.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128238 | E128-Reliability | Warning | Array compared by reference
E128239 | E128-Reliability | Warning | Stream.Read count is discarded
E128240 | E128-Reliability | Warning | Blocking call inside a lock
E128241 | E128-Security | Warning | CORS wildcard with credentials
E128242 | E128-Security | Warning | Antiforgery missing on a state-changing action
E128243 | E128-Reliability | Warning | Span over a list invalidated by a later mutation
E128244 | E128-Reliability | Warning | Zero guard after the division
E128245 | E128-Reliability | Warning | Enum cast outside the member set
E128246 | E128-Reliability | Warning | Flags member value is not a power of two
E128247 | E128-Performance | Warning | Readonly field of a mutable struct
E128248 | E128-Reliability | Warning | Floating-point loop counter
E128249 | E128-Performance | Warning | Array regrown inside a loop
E128250 | E128-Reliability | Warning | Dead store to a private field
E128251 | E128-Reliability | Warning | Loop has no exit path
E128252 | E128-Performance | Info | Base64 conversion allocates a string

## Release 3.4.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128232 | E128-Design | Warning | The dynamic keyword defeats compile-time type checking
E128233 | E128-Performance | Warning | Parallel.For runs one delegate per item
E128234 | E128-Reliability | Warning | A FileStream position is shared across parallel readers
E128235 | E128-Performance | Warning | Readonly array field re-read inside a loop
E128236 | E128-Testing | Warning | A test waits a fixed delay instead of a signal
E128237 | E128-Testing | Warning | A test is disabled outside the xUnit Skip form

## Release 3.3.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128229 | E128-Performance | Warning | Middleware binds the Func<Task> next delegate
E128230 | E128-Performance | Warning | Static files served through the runtime pipeline
E128231 | E128-Performance | Warning | Split result enumerated without a stored array

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128084 | E128-Performance | Warning | E128-Performance | Warning | Also reports a List indexer loop that reads list[i]
E128135 | E128-Performance | Warning | E128-Performance | Warning | Also reports a min or max loop with a neutral initial value

## Release 3.2.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128228 | E128-Security | Warning | Token validation flag set to constant false

## Release 3.1.1

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128220 | E128-Design | Warning | E128-Design | Warning | Also reports a when-guarded discard or var arm because a guard never closes the arm
E128221 | E128-Design | Warning | E128-Design | Warning | Message names a case pattern only, because a compiler-declared union exposes no TryGetValue member

## Release 3.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128227 | E128-Security | Warning | HTTP body read without a size bound

## Release 3.0.0

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128160 | E128-Reliability | Warning | E128223 reports the read-then-wait shape that replaced the hand-rolled process capture, so the rule guards a shape no caller writes.

## Release 2.11.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128223 | E128-Reliability | Warning | Hand-rolled process capture instead of Process.RunAndCaptureText
E128224 | E128-Performance | Warning | Read-only MemoryStream over a string or byte array
E128225 | E128-Design | Warning | Abstract base with members should be closed
E128226 | E128-Performance | Warning | Comparer set built by a constructor and an Add loop

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128220 | E128-Design | Warning | E128-Design | Warning | Also reports a switch over a closed class hierarchy that ends in a discard arm

## Release 2.10.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128219 | E128-Design | Warning | Memberless abstract base with all derivation in one assembly should be closed
E128220 | E128-Design | Warning | Union switch ends in a discard or var arm instead of a null arm
E128221 | E128-Design | Warning | Union Value read or case cast outside a pattern match

## Release 2.9.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128222 | E128-Security | Warning | Path.Combine of a root FullName and a run-time leaf with no containment check

## Release 2.8.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128218 | E128-Design | Info | E128-Design | Info | Recognizes a forwarding accessor pair, a mutable struct, and a cross-type write. Adds `e128_state_min_transition_bodies`.

## Release 2.7.0

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128062 | E128-Testing | Warning | E128-Testing | Warning | Recognizes Net110 as a known reference-assembly version, so the rule reports in a net11.0 test project.

## Release 2.6.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128218 | E128-Design | Info | Boolean flags encode one state.

## Release 2.5.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128203 | Performance | Warning | HTTP request inside a loop creates N+1 round trips
E128204 | Performance | Warning | Database command inside a loop runs one round trip per iteration
E128205 | Performance | Warning | Collection filled in a loop has a known final count
E128206 | Performance | Warning | Empty loop body spins the CPU
E128207 | Performance | Warning | Reflection lookup inside a loop
E128208 | Performance | Warning | Concurrent dictionary lookup done twice
E128209 | Performance | Warning | `GetBytes(...).Length` inside a loop allocates a byte array
E128210 | Performance | Warning | Regex instance created inside a loop
E128211 | Performance | Warning | `Task.Delay` in a loop has no cancellation token
E128212 | Performance | Warning | `ToCharArray` result used only for indexing or iteration
E128213 | Performance | Warning | `Activator.CreateInstance` inside a loop
E128214 | Performance | Warning | HTTP handler does not enable automatic decompression
E128215 | Performance | Warning | `StringBuilder` created without capacity for a known append count
E128216 | Performance | Warning | Unbounded channel can grow without limit
E128217 | Performance | Warning | Large struct passed by value

## Release 2.4.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128202 | E128-Security | Info | Unvalidated JWT claims used as an identity.

## Release 2.3.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128199 | E128-Maintainability | Info | Direct recursion in a method.
E128200 | E128-Unsafe | Warning | Function pointer type instead of a delegate.
E128201 | E128-Maintainability | Info | Conditional directive count past the ceiling.

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128187 | E128-Performance | Info | E128-Performance | Warning | Severity lowered. The default cap is the processor count, not one task per item.
E128197 | E128-Reliability | Info | E128-Reliability | Warning | Severity lowered. A 28 to 31 day span is often a fixed retention window, not a calendar month.

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128022 | Design | Warning | Removed. Other rules cover this check.

## Release 2.2.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128154 | E128-Reliability | Warning | A singleton registration whose implementation type takes a scoped service in its constructor is reported. The singleton keeps the first scoped instance for the life of the application. A second descriptor on the same id reports an Entity Framework Core DbContext registered as a singleton through AddSingleton, TryAddSingleton, AddKeyedSingleton, a typeof(...) overload, or a constant ServiceLifetime.Singleton lifetime.
E128155 | E128-Reliability | Warning | A call in a foreach body that mutates the collection the loop enumerates is reported. The enumerator throws InvalidOperationException on the next step.
E128156 | E128-Security | Error | An HttpClientHandler certificate validation callback that accepts every certificate is reported. A callback that reads the chain or the policy errors is not reported.
E128157 | E128-Security | Warning | An equality, inequality, or SequenceEqual comparison over a secret-derived byte sequence is reported. Use CryptographicOperations.FixedTimeEquals instead.
E128159 | E128-Reliability | Warning | A TaskCompletionSource created without TaskCreationOptions.RunContinuationsAsynchronously is reported. A computed options value is not reported. A second descriptor on the same id reports SetResult, SetException, or SetCanceled on a source stored in a field.
E128161 | E128-Reliability | Warning | A Path.Combine call with a constant rooted or parent segment is reported. A rooted segment discards every earlier segment.
E128162 | E128-Reliability | Warning | A read of a local after the same block calls Dispose on it is reported. The object throws ObjectDisposedException on the next member call that reads its state.
E128163 | E128-Reliability | Warning | An ImmutableArray field that no initializer and no assignment reaches is reported. The default array throws NullReferenceException on read.
E128164 | E128-Security | Warning | A string literal that starts with http:// or https:// and carries a host is reported outside a test compilation. Attribute arguments, namespace and schema hosts, and example hosts are not reported. A property initializer on an Options type and a const or static readonly field are not reported; a local const inside a method is.
E128165 | E128-Security | Warning | A credential-named string literal of 8 or more characters, and a connection string that holds a password, are reported outside a test compilation. An empty value, a format placeholder, and an uppercase value joined by underscores are not reported.
E128166 | E128-Security | Warning | An ILogger call that passes a value, or an interpolated hole, named for a credential or personal-data word is reported outside a test compilation. Cancellation tokens and metadata names such as TokenCount are not reported.
E128167 | E128-Style | Warning | A TODO, FIXME, or HACK comment that does not match e128_tracked_ref_pattern is reported. The default pattern accepts AB#123 and #123.
E128168 | E128-Testing | Warning | A Fact or Theory Skip reason that does not match e128_tracked_ref_pattern is reported.
E128169 | E128-Style | Warning | An Obsolete attribute with no message, or an empty message, is reported.
E128170 | E128-Reliability | Warning | A constant index of 1 or more taken from a string.Split result with no Length read in the member is reported. Index 0 and from-end indexes are not reported.
E128171 | E128-Testing | Warning | An xUnit test whose whole body is one Assert.Fail call is reported.
E128172 | E128-Testing | Warning | A catch of Exception or XunitException with no rethrow, around a try block that calls Assert, is reported.
E128173 | E128-Style | Warning | A SuppressMessage or ExcludeFromCodeCoverage attribute with no Justification, or a blank one, is reported.
E128174 | E128-Design | Warning | A constructor or primary constructor with more class or interface parameters than e128_max_ctor_dependencies is reported. The default ceiling is 7.
E128175 | E128-Reliability | Warning | A SemaphoreSlim.Wait or WaitAsync call with no later try/finally that calls Release on the same semaphore is reported. The plain and CancellationToken overloads are checked. A timeout overload and a wait inside a releasing try are not reported.
E128176 | E128-Reliability | Warning | An event subscription in a disposable type whose handler reads the subscriber instance is reported when no Dispose or DisposeAsync method removes the same event. A static handler and a handler that reads only a parameter or a local are not reported.
E128177 | E128-Reliability | Warning | A record member with a mutable collection type is reported, because the generated equality compares it by reference. An immutable collection, an abstract property, a computed property, a static member, and a const field are not reported.
E128178 | E128-Reliability | Error | Two members of one type that map to the same JsonPropertyName value are reported. An ignored member, an indexer, a static member, and an override of the base member are not reported. The rule stays off when System.Text.Json is absent from the compilation.
E128179 | E128-Design | Warning | An AddOptions or Configure registration that binds configuration with no validation call is reported. A bare AddOptions, the delegate overload of Configure, and PostConfigure are not reported.
E128180 | E128-Performance | Warning | An Entity Framework Core materializing call inside a loop body is reported. A call in a foreach source expression, a for initializer, or with no enclosing loop is not reported. The rule stays off when EF Core is absent from the compilation.
E128181 | E128-Reliability | Warning | An assignment of Timeout.InfiniteTimeSpan or TimeSpan.FromMilliseconds(-1) to HttpClient.Timeout is reported. A computed value is not reported.
E128182 | E128-Reliability | Warning | A second enumeration of one IAsyncEnumerable value in one method body is reported. An inline-created sequence, an EnumeratorCancellation parameter, and an iterator with yield are not reported.
E128183 | E128-Reliability | Warning | A Task.WhenAny result that is discarded or stored in a local that the block never reads is reported. An awaited, returned, stored, or passed result is not reported.
E128184 | E128-Security | Info | A recursive Directory.Delete or DirectoryInfo.Delete is reported when the path is a parameter, a member read, or a Path.Combine over either. A path under Path.GetTempPath, a literal, and a StartsWith guard are not reported.
E128185 | E128-Performance | Warning | A SaveChanges or SaveChangesAsync call on an Entity Framework Core context inside a loop body is reported. A call in a foreach source expression, a for initializer, or with no enclosing loop is not reported. The rule stays off when EF Core is absent from the compilation.
E128186 | E128-Reliability | Warning | An await expression inside a finally block is reported. An await in a try block, a catch clause, a local function, or a lambda declared in the finally body is not reported, and neither is an await inside a nested try.
E128187 | E128-Performance | Warning | A Parallel.ForEachAsync call with no ParallelOptions argument, or with an inline initializer that sets no MaxDegreeOfParallelism, is reported. Options held in a variable, a parameter, a field, or a factory call are not reported.
E128188 | E128-Reliability | Warning | A catch filter that reads Message, StackTrace, or ToString on the caught exception is reported. A filter that reads HResult or InnerException, or reads the member on another object, is not reported.
E128189 | E128-Reliability | Warning | A GCHandle.Alloc result stored in a local with no Free call in the same body is reported. A local that is passed to a method, returned, or stored in a field or a collection is not reported.
E128190 | E128-Performance | Warning | A FileStream construction with no asynchronous switch is reported: useAsync omitted or false, and no FileOptions.Asynchronous. A useAsync value of true, an options value with Asynchronous, a non-constant argument, and the SafeFileHandle overload are not reported.
E128191 | E128-Security | Warning | An X509Certificate2 PFX constructor or an X509CertificateLoader.LoadPkcs12 call is reported when the flags omit EphemeralKeySet. A constant flags value with EphemeralKeySet, a non-constant flags value, a byte array constructor, and a constructor with no flags parameter are not reported.
E128192 | E128-Reliability | Warning | A MemoryStream.GetBuffer call is reported when the receiver was created without publiclyVisible: true. A creation with publiclyVisible: true, a non-constant flag, and a receiver that is a field, a property, or a method result are not reported.
E128193 | E128-Reliability | Warning | An assignment to a disposable field inside a loop with no earlier dispose call on that field in that loop is reported. A disposal before the assignment, a local, a parameter, a property, a compound assignment, and an assignment outside a loop are not reported.
E128194 | E128-Reliability | Warning | A Lazy<T> field initialized with LazyThreadSafetyMode.None is reported. An omitted mode, ExecutionAndPublication, PublicationOnly, a non-constant mode, and a local, parameter, or property initializer are not reported.
E128195 | E128-Reliability | Warning | A constant configuration key read through IConfiguration, GetSection, or GetConnectionString is reported when no JSON additional file defines the key. The rule stays off when no parsable JSON additional file is present. A key in the e128_added_configuration_keys option is accepted.
E128196 | E128-Reliability | Warning | A write to a JsonSerializerOptions member after the same body passes the instance to JsonSerializer is reported. The serializer freezes the instance on first use, so the write throws InvalidOperationException.
E128197 | E128-Reliability | Warning | A TimeSpan.FromDays call with a 28 to 31 day constant added to or subtracted from a DateTime or DateTimeOffset is reported. A calendar month has no fixed day count. A span held in a variable is not reported.
E128198 | E128-Reliability | Warning | A two-argument string.Substring call whose count is a Length value minus a positive constant is reported. A short string makes the count negative, so the call throws ArgumentOutOfRangeException. A length test on the same string in an enclosing condition clears the report.

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128001 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128002 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128003 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128004 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128005 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128006 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128007 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128008 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128009 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128010 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128011 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128012 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128013 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128014 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128015 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128016 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128017 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128018 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128019 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128020 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128021 | E128-Design | Error | Design | Error | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128023 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128024 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128025 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128026 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128027 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128028 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128029 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128030 | E128-Design | Info | Design | Info | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128031 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128032 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128033 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128034 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128035 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128036 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128037 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128038 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128039 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128040 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128041 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128042 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128043 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128044 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128045 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128046 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128047 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128048 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128049 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128050 | E128-Design | Error | Design | Error | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128051 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128052 | E128-Design | Info | Design | Info | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128053 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128054 | E128-Testing | Warning | Testing | Warning | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128055 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128056 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128057 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128058 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128059 | E128-Design | Error | Design | Error | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128060 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128061 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128062 | E128-Testing | Warning | Testing | Warning | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128063 | E128-Style | Error | Style | Error | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128064 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128065 | E128-Style | Warning | Style | Warning | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128066 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128067 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128068 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128069 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128070 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128071 | E128-Security | Warning | Security | Warning | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128072 | E128-Performance | Info | Performance | Info | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128073 | E128-Testing | Warning | Testing | Warning | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128074 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128075 | E128-Security | Warning | Security | Warning | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128076 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128077 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128078 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128079 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128080 | E128-Design | Error | Design | Error | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128081 | E128-Performance | Info | Performance | Info | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128082 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128083 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128084 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128085 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128086 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128087 | E128-Design | Warning | Design | Warning | The category gains the E128- prefix, so category-E128-Design selects the rules of one area.
E128088 | E128-Maintainability | Warning | Maintainability | Warning | The category gains the E128- prefix, so category-E128-Maintainability selects the rules of one area.
E128089 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128090 | E128-Maintainability | Info | Maintainability | Info | The category gains the E128- prefix, so category-E128-Maintainability selects the rules of one area.
E128091 | E128-Security | Warning | Security | Warning | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128092 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128093 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128094 | E128-Style | Error | Style | Error | The category gains the E128- prefix, so category-E128-Style selects the rules of one area.
E128096 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128097 | E128-Testing | Warning | Testing | Warning | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128098 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128099 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128100 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128101 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128102 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128103 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128104 | E128-Testing | Warning | Testing | Warning | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128105 | E128-Testing | Warning | Testing | Warning | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128106 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128107 | E128-Testing | Info | Testing | Info | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128108 | E128-Testing | Warning | Testing | Warning | The category gains the E128- prefix, so category-E128-Testing selects the rules of one area.
E128109 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128110 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128111 | E128-Reliability | Warning | Reliability | Warning | The category gains the E128- prefix, so category-E128-Reliability selects the rules of one area.
E128112 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128113 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128114 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128115 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128116 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128117 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128118 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128119 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128120 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128121 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128122 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128123 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128124 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128125 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128126 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128127 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128128 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128129 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128131 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128132 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128133 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128134 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128135 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128136 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128137 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128138 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128139 | E128-Unsafe | Warning | Unsafe | Warning | The category gains the E128- prefix, so category-E128-Unsafe selects the rules of one area.
E128140 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128141 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.
E128142 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128143 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128144 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128145 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128146 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128147 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128148 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128149 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128150 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128151 | E128-Security | Error | Security | Error | The category gains the E128- prefix, so category-E128-Security selects the rules of one area.
E128152 | E128-Performance | Warning | Performance | Warning | A coordinate step adds no loop depth. An inner loop whose trip count reads an element the enclosing loop produced, such as a cell inside a row, no longer counts against that enclosing loop.
E128153 | E128-Performance | Warning | Performance | Warning | The category gains the E128- prefix, so category-E128-Performance selects the rules of one area.

## Release 1.67.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128153 | Performance | Warning  | List.RemoveAt(0) in loop creates O(n²) complexity

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128152 | Performance  | Warning      | Performance  | Warning      | Loop depth counts only varying trip counts, `cubic` becomes a tier, recursion is classified by argument contraction, and memoization needs a read and a write.

## Release 1.66.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128142 | Security    | Error    | Do not instantiate a Managed or CNG cryptography type
E128143 | Security    | Error    | Use an RSA key of at least 3072 bits or an approved curve
E128144 | Security    | Error    | Use an authenticated cipher mode
E128145 | Security    | Error    | Use a strong PBKDF2 configuration
E128146 | Security    | Error    | Use TLS 1.2 or later
E128147 | Security    | Error    | RNGCryptoServiceProvider is deprecated
E128148 | Security    | Error    | Do not use a cipher excluded by policy
E128149 | Security    | Error    | Use the full 16-byte AES-GCM tag
E128150 | Security    | Error    | Do not use SHA-3, SHAKE or KMAC
E128151 | Security    | Error    | Use an HMAC key at least as long as the hash output
E128152 | Performance | Warning  | Flags complexity past the e128_max_complexity ceiling: nested loops depth 2+ and non-memoized recursion

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128071 | Security     | Error        | Security     | Warning      | FIPS cryptography policy. A broken algorithm is a build-breaking defect.
E128075 | Security     | Error        | Security     | Warning      | FIPS cryptography policy. A predictable RNG in a security context is a build-breaking defect.

## Release 1.60.4

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128131 | Performance | Warning  | Parse UTF-8 bytes with the span overload instead of a decoded string
E128132 | Performance | Warning  | Do not use a culture comparer for a dictionary or hash set key
E128133 | Performance | Warning  | Use an alternate lookup instead of a temporary string key
E128134 | Performance | Warning  | Use BitOperations.PopCount instead of a shift loop
E128135 | Performance | Warning  | Use TensorPrimitives.Sum instead of a sum loop
E128136 | Unsafe      | Warning  | Do not pair a pointer parameter with a separate length parameter
E128137 | Unsafe      | Warning  | Do not bind to a non-public BCL member through reflection
E128138 | Unsafe      | Warning  | Do not build dynamic methods with raw IL
E128139 | Unsafe      | Warning  | Do not move a non-blittable type through an unaligned access
E128140 | Performance | Warning  | Use a span bulk method instead of an element loop
E128141 | Performance | Warning  | Use a u8 literal instead of Encoding.UTF8.GetBytes

## Release 1.42.1

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128112 | Unsafe      | Warning  | Use Unsafe.BitCast instead of Unsafe.As
E128113 | Unsafe      | Warning  | Use the unaligned Unsafe read and write methods
E128114 | Unsafe      | Warning  | Index the array instead of bypassing its bounds check
E128115 | Unsafe      | Warning  | Do not reinterpret between bool and int
E128116 | Performance | Warning  | Do not use MethodImplOptions.AggressiveOptimization
E128117 | Performance | Warning  | Use LibraryImport instead of DllImport
E128118 | Unsafe      | Warning  | Do not reinterpret bytes as a non-blittable type
E128119 | Unsafe      | Warning  | Use an inline array instead of a fixed-size buffer
E128120 | Unsafe      | Warning  | Do not skip local initialization without a measured reason
E128121 | Performance | Warning  | Use SequenceEqual instead of an element-by-element loop
E128122 | Performance | Warning  | Guard an expensive log argument with IsEnabled
E128123 | Performance | Warning  | Use GeneratedRegex for a constant pattern
E128124 | Performance | Warning  | Cache SearchValues in a static readonly field
E128125 | Unsafe      | Warning  | Pin the object explicitly with fixed
E128126 | Unsafe      | Warning  | Do not write to a string through a fixed pointer
E128127 | Unsafe      | Warning  | Do not create a null managed reference
E128128 | Unsafe      | Warning  | Keep the delegate alive while native code holds its function pointer
E128129 | Unsafe      | Warning  | Do not bulk-copy a type that holds references

## Release 1.42.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128109 | Reliability | Warning  | stackalloc must be bounded and outside loops
E128110 | Reliability | Warning  | Zero a pooled buffer in a finally block before Return
E128111 | Reliability | Warning  | Pooled buffer used after Return

## Release 1.41.12

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128107 | Testing      | Info         | Testing      | Info         | Disabled by default; predicates recalibrated (DuplicateCoverage keys on the whole test body, SelfFulfillingExpected requires same-expression operands, NoAssertion exempts a void-returning production call)
E128108 | Testing      | Warning      | Testing      | Warning      | Disabled by default; predicates recalibrated (DuplicateCoverage keys on the whole test body, SelfFulfillingExpected requires same-expression operands, NoAssertion exempts a void-returning production call)

## Release 1.41.3

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
E128107 | Testing  | Info     | Test matches one low-value test condition
E128108 | Testing  | Warning  | Test matches two or more low-value test conditions

## Release 1.41.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128101 | Reliability | Warning  | Verify process output file exists after WaitForExit before reading
E128102 | Performance | Warning  | Use SearchValues<char> for IndexOfAny scans
E128103 | Reliability | Warning  | Resolve a service type that has no registration in the compilation
E128104 | Testing     | Warning  | Assert call whose operands are all literals
E128105 | Testing     | Warning  | Test method calls an out-of-repo resolver without a skip guard
E128106 | Performance | Warning  | Index a collection with a bound taken from a different collection

## Release 1.39.0

### New Rules

Rule ID | Category        | Severity | Notes
--------|-----------------|----------|------
E128094 | Style           | Error    | Pragma warning disable placed before a file-scoped namespace declaration
E128097 | Testing         | Warning  | Comment inside a type that holds an xUnit Fact or Theory member
E128088 | Maintainability | Warning  | Switch over an enum does not case every member and has no default arm

## Release 1.38.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128093 | Reliability | Warning  | Use async DbConnection/DbCommand *Async overload instead of sync method (outside already-async methods)
E128096 | Reliability | Warning  | Detect synchronous call to async local function via .Result or .Wait()
E128098 | Performance | Warning  | Detect chained string Replace calls
E128099 | Reliability | Warning  | Detect process exit waits without a timeout
E128100 | Reliability | Warning  | Catch filter reads negated token state on OperationCanceledException

## Release 1.35.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|------
E128091 | Security    | Warning  | ProcessStartInfo.Arguments assigned a built string instead of ArgumentList
E128092 | Reliability | Warning  | Use async File.*Async overload instead of sync method (outside already-async methods)

## Release 1.31.0

### New Rules

Rule ID | Category        | Severity | Notes
--------|-----------------|----------|------
E128076 | Reliability     | Warning  | Materialize QuerySelectorAll result before iterating
E128077 | Reliability     | Warning  | TextContent string match requires a preceding length guard
E128078 | Reliability     | Warning  | GetAttribute("href") on element that does not carry href
E128079 | Reliability     | Warning  | CompositeDetection with single generic ID selector lacks specificity
E128080 | Design          | Error    | Use ByteSize for data-size values to avoid unit ambiguity
E128081 | Performance     | Info     | Use StringBuilderPool instead of new StringBuilder()
E128082 | Design          | Warning  | Do not unwrap ByteSize via cast
E128083 | Performance     | Warning  | Use ImmutableCollectionsMarshal.AsImmutableArray instead of ImmutableArray.Create(x.ToArray())
E128084 | Performance     | Warning  | Use CollectionsMarshal.AsSpan with Slice instead of List.GetRange
E128085 | Performance     | Warning  | Use foreach+AddRange instead of SelectMany.ToList
E128086 | Reliability     | Warning  | ArrayPool buffer used as SqliteParameter value without Size
E128087 | Design          | Warning  | Static numeric field should not be incremented with ++/--
E128089 | Reliability     | Warning  | Bare .Parse() call without TryParse
E128090 | Maintainability | Info     | Reflection in test methods — use public API instead

## Release 1.26.1

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128066 | Performance | Warning  | Linear lookup inside loop creates O(n²) complexity
E128067 | Performance | Warning  | String concatenation in loop creates O(n²) allocations
E128068 | Performance | Warning  | Sort operation inside loop creates O(n² log n) complexity
E128069 | Performance | Warning  | List.Insert(0, ...) in loop creates O(n²) complexity
E128070 | Reliability | Warning  | Pool Rent() capacity must be bounded
E128071 | Security    | Warning  | Use a FIPS-approved hash algorithm
E128072 | Performance | Info     | Prefer SHA256.HashData() over SHA256.Create()
E128073 | Testing     | Warning  | Test method missing [Trait("Category", ...)] attribute
E128074 | Design      | Warning  | Readonly struct property should use init accessor
E128075 | Security    | Warning  | Use RandomNumberGenerator instead of Random in crypto context

## Release 1.23.3

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128055 | Style       | Warning  | Unbalanced pragma warning disable — disable without matching restore
E128056 | Reliability | Warning  | FileInfo.Exists TOCTOU race — check then read without try/catch
E128057 | Reliability | Warning  | Unprotected cleanup in finally block — File/Directory.Delete without try/catch
E128058 | Design      | Warning  | List<T> returned as IReadOnlyList<T> without .AsReadOnly()
E128059 | Design      | Error    | Interface method parameter unused in implementation
E128060 | Design      | Warning  | Dictionary<K,V> returned as IReadOnlyDictionary<K,V> without .AsReadOnly()
E128061 | Design      | Warning  | Static readonly array should be ImmutableArray<T>
E128062 | Testing     | Warning  | Test uses outdated ReferenceAssemblies — does not match project target framework
E128063 | Style       | Error    | Private static member name contains a mid-name underscore
E128064 | Reliability | Warning  | Disk write-then-read round-trip — use the in-memory value instead of reading back from disk
E128065 | Style       | Warning  | Pragma bundling — #pragma warning disable with multiple IDs; use one pragma per ID

## Release 1.8.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
E128054 | Testing  | Warning  | Class creates temp directory without cleanup interface

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
E128003 | Design       | Warning      | Reliability  | Warning      | Recategorized to match Design/ directory
E128004 | Design       | Warning      | Reliability  | Warning      | Recategorized to match Design/ directory

## Release 1.6.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128031 | Reliability | Warning  | AddSingleton factory returns IDisposable
E128032 | Design      | Warning  | Concrete-only DI registration with available interface
E128033 | Reliability | Warning  | Options class bound via .Bind() has init-only property
E128034 | Reliability | Warning  | Constructor news a DI-registered type
E128035 | Reliability | Warning  | Concrete-type DI dependency without direct registration
E128036 | Design      | Warning  | Task.Run wrapping async lambda — unnecessary thread pool hop
E128037 | Reliability | Warning  | Unbounded Task.WhenAll over async Select
E128038 | Reliability | Warning  | Task.WhenAll async lambda missing CancellationToken propagation
E128039 | Reliability | Warning  | Catch filter must exclude OperationCanceledException
E128040 | Reliability | Warning  | Concurrency limit must be positive
E128041 | Reliability | Warning  | JsonDocument.RootElement must not escape the document's using scope
E128042 | Design      | Warning  | Convert.ToInt32/ToInt64 wrapping ExecuteScalar without null guard
E128043 | Style       | Warning  | Do not use the null-forgiving operator
E128044 | Design      | Warning  | Type implements IAsyncDisposable but not IDisposable
E128045 | Design      | Warning  | Avoid direct System.Console usage
E128046 | Design      | Warning  | Class has excessive user-defined inheritance depth
E128047 | Style       | Warning  | #pragma warning disable without justification comment
E128048 | Design      | Warning  | Use switch instead of if/else-if chain on enum values
E128049 | Design      | Warning  | Avoid [DynamicallyAccessedMembers] attribute
E128050 | Design      | Error    | Use TimeSpan for duration values
E128051 | Reliability | Warning  | HttpClient missing OperationCanceledException catch
E128052 | Design      | Info     | Mutable collection on public API
E128053 | Design      | Warning  | Collection-of-string path parameter

## Release 1.5.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128027 | Performance | Warning  | Use FrozenSet/FrozenDictionary for static readonly collections
E128028 | Reliability | Warning  | Task.FromResult wraps sync I/O that has an async alternative
E128029 | Performance | Warning  | Replace multi-string OR-chain with HashSet.Contains
E128030 | Design      | Info     | Do not compare FileSystemInfo types by reference

## Release 1.4.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128019 | Design      | Warning  | Do not pass CancellationToken by 'in' reference
E128020 | Reliability | Warning  | Do not use 'in' modifier with mutable structs
E128021 | Design      | Error    | Do not use 'in' modifier with ref struct parameters
E128022 | Design      | Warning  | Remove ConfigureAwait(false) in application code
E128023 | Reliability | Warning  | Avoid hardcoded /tmp path — use Path.GetTempPath()
E128024 | Style       | Warning  | Non-XML-doc comment above method declaration
E128025 | Style       | Warning  | Guid.NewGuid() used in temp file path — use GetRandomFileName
E128026 | Performance | Warning  | Redundant HashSet allocation in FrozenSet creation

## Release 1.3.5

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128015 | Performance | Warning  | Use string interpolation instead of string.Format
E128016 | Reliability | Warning  | DateTime.Parse/ParseExact missing DateTimeStyles parameter
E128017 | Design      | Warning  | Use primary constructor parameter directly
E128018 | Performance | Warning  | Use ToArray() instead of ToList() for read-only foreach iteration

## Release 1.3.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128011 | Reliability | Warning  | [GeneratedRegex] attribute is missing matchTimeoutMilliseconds
E128012 | Reliability | Warning  | RegexOptions.Compiled is redundant in [GeneratedRegex]
E128013 | Reliability | Warning  | [GeneratedRegex] pattern has overlapping quantifiers
E128014 | Reliability | Warning  | [GeneratedRegex] pattern has nested quantifiers

## Release 1.2.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128009 | Performance | Warning  | Use MinBy/MaxBy instead of OrderBy().First()
E128010 | Performance | Warning  | HttpClient call missing HttpCompletionOption.ResponseHeadersRead

## Release 1.1.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128006 | Style       | Warning  | Use Encoding.UTF8 instead of Encoding.Default
E128007 | Design      | Warning  | Avoid async void methods (non-event-handler)
E128008 | Design      | Warning  | Avoid sync-over-async (.Result / .GetAwaiter().GetResult())

## Release 1.0.0

### New Rules

Rule ID | Category    | Severity | Notes
--------|-------------|----------|-------
E128001 | Design      | Warning  | Use FileInfo or DirectoryInfo instead of string for file system paths
E128002 | Style       | Warning  | Use string.Empty instead of ""
E128003 | Reliability | Warning  | Use TimeProvider instead of DateTime/DateTimeOffset direct access
E128004 | Reliability | Warning  | Use IHttpClientFactory instead of new HttpClient()
E128005 | Design      | Warning  | Seal classes that have no subclasses
