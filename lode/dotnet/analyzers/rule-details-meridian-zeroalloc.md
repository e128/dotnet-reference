# Rule Details: Meridian and ZeroAlloc Ports
*Updated: 2026-12-19T20:06:29Z*

Detection shapes for E128327 to E128345 and the E128192 widening. Each detector
is narrower than its source where the source has a policy or a whole program
decision. The sweep file records the score and the owner check for each rule:
[meridian-zeroalloc-port-review-2026-12-10.md](../analyzer-candidates/meridian-zeroalloc-port-review-2026-12-10.md).

## Rules

- E128327 follows a local declared from `IndexOf`, `LastIndexOf`, `FindIndex`,
  or `BinarySearch` on a string, array, or list. A comparison with `-1` or `0`
  earlier in the block clears it. An upward comparison also clears it when the
  other side is a non-negative constant, a `Length` member, or a `Count`
  member. A downward comparison such as `index < 5` does not clear it.
  For relational patterns, the rule evaluates the full constant bound.
  `index is > -1` clears the diagnostic, but `index is >= -1` does not.
- E128328 reads `Message` or `ToString` on an exception in a condition, switch
  governing expression, or catch filter. A log argument stays silent. The
  receiver type must expose an instance property or field below `Exception`;
  a chain with no data member, such as `PlaywrightException` or
  `InvalidOperationException`, stays silent because the message is the only
  discriminator.
- E128329 reads a positional LINQ selector from a dictionary or set with no
  ordering step in the chain. A sorted collection stays silent.
- E128330 reports a catch-all clause around an awaited token call. A filter, a
  preceding cancellation catch, or a rethrow clears it.
- E128331 reads `Keys` or `Values` in a `foreach` or a LINQ chain. A stored
  snapshot, `Any`, `Count`, and `LongCount` stay silent.
- E128332 reports a delegate or event call inside a `lock` body.
- E128333 reports a generic `Enum.Parse` or `TryParse` result with no
  `Enum.IsDefined` read. A flags enum stays silent. The detector matches only
  a method named `Parse` or `TryParse`, so `Enum.IsDefined`,
  `Enum.GetValues`, and the other generic `Enum` methods stay silent.
- E128334 reports a multi-byte `BitConverter` call with no `IsLittleEndian`
  branch. A single-byte conversion stays silent.
- E128335 reports an instance `GetHashCode` outside a `GetHashCode` or
  `Equals` body. `string.GetHashCode` stays with MA0021.
- E128336 collects every source `IHealthCheck` and every `AddCheck` or
  `AddTypeActivatedCheck` registration, then reports the unmatched type.
- E128337 reports `new Timer`. Clock reads stay with E128003.
- E128338 reports an `IConfiguration` read outside `Program`, `Startup`, a
  `*Configuration` type, or an `*OptionsSetup` type. A read whose receiver is
  a parameter of the enclosing method stays silent, because the caller made
  the handoff explicit. That covers the registration pattern
  `AddXxx(this IServiceCollection, IConfiguration)`. A method that carries a
  test attribute, such as `Fact` or `TestMethod`, also stays silent, because
  the test is the composition root of its own binding assertion.
- E128339 reports `Enum.GetName`, `GetNames`, or `GetValues` in a loop.
- E128340 reports a private `params T[]` parameter that the body only reads.
  The fix writes `params ReadOnlySpan<T>` and adds `using System`.
- E128341 reports a constant byte array of 256 bytes or fewer that does not
  escape. A read that hands the buffer to a method whose bound parameter is a
  byte array also escapes, because the rewrite onto a span local would not
  compile. A parameter of type Span, ReadOnlySpan, Memory, or ReadOnlyMemory
  stays silent, as does a receiver of CopyTo or a slice. An AsSpan or AsMemory
  receiver escapes. E128345 reports a constant byte array of 4 KB or more.
- E128342 removes `ToList` on a `List<T>` and `ToArray` on a `T[]`.
- E128343 reports a static mutable field on a `ControllerBase` descendant or a
  `*Handler` type.
- E128344 reports an integral `Math.Abs` result used as the left operand of
  `%`.
- E128192 also reports a raw `GetBuffer` array that is returned, passed as an
  argument, or stored in a field or property.

## Code Fixes

- E128331 rewrites a `var` foreach over `Keys` or `Values` to a pair
  deconstruction. An explicit element type keeps the diagnostic and gains no
  fix.
- E128340 rewrites the parameter type and adds the `System` using. A parameter
  with an attribute keeps the diagnostic and gains no fix. The fix also declines
  when a reference to the parameter would not compile against a span: an
  extension-method receiver such as LINQ, a member the span does not declare,
  or a target type the span cannot convert to.
- E128342 removes the copy. A parenthesized conditional receiver keeps the
  diagnostic and gains no fix.

## Related

- [Rule Details: Package Ports](rule-details-package-ports.md)
- [Porting Third-Party Rules](porting-third-party-rules.md)
- [Analyzer Candidates](../analyzer-candidates/index.md)
