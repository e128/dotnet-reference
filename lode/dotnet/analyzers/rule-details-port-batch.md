# Rule Details: Port Batch
*Updated: 2026-12-16T16:51:59Z*

Detection shapes for E128346 to E128364, ported from a sibling analysis
package. Each rule is narrower than its source where the source depends on a
project policy or a whole-program decision. The candidate file records the
score and the owner check for each shape:
[performance-sweep.md](../analyzer-candidates/performance-sweep.md).

## Security

- E128346 reports a `ForwardedHeaders` configuration that clears or leaves the
  default known proxies and networks empty. An explicit proxy or network entry
  clears the finding.
- E128347 reads a connection string or a `DbConnection` construction whose
  transport allows plaintext. `Encrypt=False`, `Encrypt=Optional`,
  `TrustServerCertificate=True`, and a plaintext URI trigger it. A strict
  encryption setting clears the finding.
- E128348 reports a sensitive diagnostic switch enabled outside development.
  The rule reads `IsDevelopment`, an environment name, and the ASP.NET Core
  diagnostic option. A development guard clears the finding.
- E128349 reports a password-based key derivation call with a literal salt, a
  fixed byte array, or a constant string. A random or per-record salt clears
  the finding.

## Reliability

- E128350 reports a discarded `Task` or `Task<T>` invocation used as a whole
  expression statement. An `await`, an assignment, a `_ =` discard, a return,
  and an async function stay silent.
- E128351 reports a type with a disposable field that does not implement
  `IDisposable` or `IAsyncDisposable`. A field assigned from an injected value
  stays silent. A same-type static factory is tracked to the symbol end.
- E128352 reports a property whose getter returns a created disposable. A
  cached field read stays silent.
- E128353 reports a method return type that hides disposal, such as a created
  disposable returned as a base type with no documented owner. A fixed
  interface signature stays silent.
- E128354 reports one member that receives both an injected value and a created
  value. Only constructor parameters and same-type factories count as
  injection and creation.
- E128355 reports a method that returns both a created disposable and a cached
  disposable on different paths.
- E128356 reports a `using` declaration or statement over an
  `IAsyncDisposable` value in a scope that can await. A type parameter
  constrained to `IAsyncDisposable` counts. A lock above the statement blocks
  the rewrite and clears the finding.
- E128357 reports a finalizer declaration. A `SafeHandle` field does not change
  the answer, because the finalizer still exists.
- E128358 reports an explicit `Dispose` call on a created local that a using
  scope could own. A borrowed use, a capture, and a later read clear it.
- E128359 reports a reassignment of a private disposable field when nothing in
  the method releases the previous value. An earlier read, a helper call, and a
  `ref` or `out` write clear it. The rule covers `IDisposable` only.
- E128360 reports a lock on a public or protected instance field of a type
  visible outside the assembly. A weak identity type stays with CA2002.

## Performance

- E128361 reports a framework string, char span, or byte span `IndexOf` call
  compared only for membership. The supported bounds and operators are `>= 0`,
  `< 0`, `> -1`, `<= -1`, `== -1`, and `!= -1`. Only value-only and
  `StringComparison` overloads qualify, so start or count overloads stay silent.
  A non-literal bound, a non-ordinal string overload, a `CA2249` owned form, an
  expression tree, a lookalike span type, and a missing `Contains` overload
  clear the finding.
- E128362 reports an async method that awaits one task as its only statement
  and returns it. A second await, an earlier statement, a statement after the
  await, or another return clears the finding. The rule offers no code fix
  because the rewrite moves where an exception surfaces.

## Style and Testing

- E128363 reports a method, accessor, or expression body above a configured
  line or statement limit. The limits come from `e128_max_method_lines` and
  `e128_max_method_statements`.
- E128364 reports a sealed class passed to `NSubstitute.Substitute.For`. The
  rule is `Info`, because the substitute still builds with a runtime failure
  that a test can detect.

Code fixes ship for E128346 to E128349 where the replacement is mechanical.
The other rules report only.

## Related

- [Rule Details](rule-details.md): the main rule catalog.
- [Analyzer Summary](summary.md): project layout and assembly bands.
