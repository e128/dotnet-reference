# Rule Details: Harvest Batch E128379 to E128398

*Updated: 2026-12-16T16:51:59Z*

This batch ships twenty rules and two code fixers from a read of the
CodeAnalyzer analyzer suite. The port keeps E128 names, namespaces, IDs, and
conventions. The package version is 3.33.0.

## Security

- **E128379, RSA use where a post-quantum algorithm is available.** Reports
  framework `RSA` encryption when `MLKem` is in the compilation and framework
  `RSA` signing when `MLDsa` is in the compilation. Decrypt, verify, key
  management, and non-framework types stay silent. Severity is Error. No fixer.
- **E128380, Secret member printed by record ToString.** Reports a record with
  a secret-named public instance field or readable property and generated
  formatting. A custom `ToString`, `PrintMembers`, or a base record that seals
  `ToString` stays silent. No fixer.
- **E128381, Unzeroed key and password buffers.** Reports a local byte array
  from a key source that reaches an HMAC, authenticated cipher, or PBKDF2 sink
  without zeroing. A zeroed, reassigned, or escaping local stays silent.
  Severity is Info. No fixer.
- **E128382, Remote query string built by interpolation.** Reports a query
  string with a runtime hole passed to an HTTP client, `Uri`, or request
  message, and a Refit query placeholder with an interpolated value. Escaped
  values and constants stay silent. A `Uri` or constant held in a local
  resolves before the check. No fixer.
- **E128383, Credentials formatted into an ODBC connection string.** Reports a
  credential value after a credential keyword in formatted text that names
  ODBC or flows to `OdbcConnection`. Builder use and escaped values stay
  silent. A reassigned local does not flow to the connection. A nested
  interpolated string contributes its own holes. No fixer.
- **E128384, Regex replacement string built from a runtime value.** Reports the
  `replacement` argument of `Regex.Replace` when it holds a runtime string.
  Constants, a `MatchEvaluator`, a template name, and `Replace("$", "$$")`
  stay silent. No fixer.

## Reliability

- **E128385, Placeholder await of a completed task.** Reports a completed-task
  await that is the only wait in the function. E128362 owns the single-await
  pass-through shape, so the rule stays silent there. No fixer.
- **E128386, Blocking wait in a synchronous function.** Reports instance
  `Task.Wait` in a convertible synchronous method or lambda. E128008 owns
  `GetAwaiter().GetResult()`. Visible API, overrides, interface members,
  constructors, accessors, entry points, finalizers, and expression trees stay
  silent. No fixer.
- **E128387, Task.Run wraps a single log call.** Reports an awaited
  single-argument `Task.Run` around one log call, including a `LoggerMessage`
  method. Extra statements, CPU work, and the cancellation token overload stay
  silent. No fixer.
- **E128388, Add IDisposable interface.** Reports a class with a public
  parameterless `Dispose` method that does not implement `IDisposable`. No
  fixer.
- **E128389, Call Dispose(true).** Reports `Dispose(false)` from `Dispose()`
  when the type is sealed or the overload is virtual. No fixer.
- **E128390, Call Dispose(false).** Reports `Dispose(true)` from a finalizer
  of a sealed type. No fixer.
- **E128391, SuppressFinalize on a sealed type.** Reports
  `GC.SuppressFinalize(this)` when the sealed type chain declares no
  finalizer. No fixer.
- **E128392, Seal a class with no virtual DisposeAsyncCore.** Reports an
  unsealed externally visible `IAsyncDisposable` class with no virtual
  `DisposeAsyncCore` hook. A derived interface or base class counts as the
  contract. No fixer.
- **E128393, Equals parameter without NotNullWhen.** Reports an `Equals`
  override or `IEquatable` implementation whose nullable reference parameter
  lacks `[NotNullWhen(true)]`. No fixer.
- **E128394, Rethrow of a stored exception without ExceptionDispatchInfo.**
  Reports a `throw` of an exception value stored by an earlier catch clause
  outside that clause. A later write that replaces the stored value clears the
  store. No fixer.
- **E128395, Unsigned or int arithmetic that wraps before widening to long.**
  Reports `int` or `uint` addition, subtraction, or multiplication whose
  result widens to `long` without a `long` operand. No fixer.
- **E128396, Exception message logged without the exception.** Reports a
  logger call in a catch clause that logs `exception.Message` without the
  exception. A message local reassigned before the log call stays silent. No
  fixer.
- **E128397, Assembly.GetTypes without a ReflectionTypeLoadException
  handler.** Reports `Assembly.GetTypes` with no covering
  `ReflectionTypeLoadException` catch. No fixer.

## Style and Fixers

- **E128398, Elapsed time measured by wall-clock subtraction.** Reports a
  local from `DateTime.Now` or `UtcNow` or `DateTimeOffset.Now` or `UtcNow`
  subtracted from a second read in the same method. Severity is Info. The fix
  uses `Stopwatch.GetTimestamp()` and `Stopwatch.GetElapsedTime(local)`.
- **E128361, Use Span membership instead of IndexOf membership comparison.**
  This batch adds the missing code fix. It rewrites the comparison to
  `Contains` and keeps the negated form. It binds the candidate with the
  original invocation start position, because a detached syntax node has no
  position. The analyzer accepts only framework string and span `IndexOf`
  overloads that map to `Contains`.

## Shared Helpers

The batch adds `FrameworkTypes.ResolveUnique`, `InvokedCall`, `TypeHierarchy`,
`TaskSymbols`, `SecurityCryptoFacts`, `SecretNameMatcher`,
`ReceiverAssignments`, `DisposalSymbols`, `TypeVisibility`, and
`FrameworkRequiresUnsealed`, and updates `WordSplitter`. The port removes XML docs from the copied source
files because the E128 documentation analyzers reject the source comment
shape. The lode keeps the rationale.

## Batch Lessons

- `$$` is a position indicator in the analyzer test markup. Pass
  `MarkupOptions.TreatPositionIndicatorsAsCode` when a test source contains a
  literal `$$`, as `Replace("$", "$$")` does.
- A missing API test uses `ReferenceAssemblies.NetStandard.NetStandard20` when
  the target must lack a net10 API. E128062 rejects older `ReferenceAssemblies.Net`
  values.
- A class with an explicit interface implementation does not map its public
  method to that interface. Split the public implementation and the explicit
  implementation into separate test types.

## Related

- [rule-details.md](rule-details.md): the main per-rule detection index
- [rule-details-harvest-2026-12-15.md](rule-details-harvest-2026-12-15.md): the prior harvest batch
- [../analyzer-candidates/codeanalyzer-harvest-2026-12-16.md](../analyzer-candidates/codeanalyzer-harvest-2026-12-16.md): source read and skipped shapes
