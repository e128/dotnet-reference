# Meridian and ZeroAlloc Port Review
*Updated: 2026-12-28T14:17:02Z*

Read of the Meridian.Analyzer and ZeroAlloc.Analyzers rule catalogs against the
shipped E128 rules and the installed rule sets. Both packages are already
adopted, pinned, and active. This review asks a different question: which rules
earn an E128 port, so that a consumer of the E128 package gets the shape, or so
that a narrower E128 detector replaces a noisy one.

The two packages are dev-only dependencies here. A consumer of
`E128.Analyzers` does not restore them. That gap is the main reason to port a
shape that the packages already report in this repository.

## Sources

| Package                 | Version | License | Rules | Active here |
| ----------------------- | ------- | ------- | ----- | ----------- |
| Meridian.Analyzer       | 0.8.0   | MIT     | 63    | 26          |
| ZeroAlloc.Analyzers     | 1.13.2  | MIT     | 64    | 44          |

The active count is the package's `At error` count from the
`scripts/rule-count.sh` report. A test-only override does not
change the count for source code.

## Method

1. Read the published rule documentation and the public examples. The port
   method in [porting-third-party-rules.md](../analyzers/porting-third-party-rules.md)
   keeps the source implementation out of the first pass.
2. Compare each shape against the shipped E128 table in
   `src/E128.Analyzers/README.md`.
3. Compare each shape against the installed packages: Meziantou, Roslynator,
   Sonar, SharpSource, CancelCop, the .NET analyzers, and the AOT analyzers.
4. Score the open shapes on the register rubric: frequency 0 to 2, coverage gap
   0 to 1, expressibility 0 to 1, and value 0 to 1. A score of 3 or more earns a
   port recommendation.
5. Drop a shape when an installed rule owns it. A partial owner counts as an
   owner only when the E128 rule would report a subset of the same construct.

## Top Twenty

Rank orders the list by score, then by defect severity, then by how often the
shape appears in ordinary service code. A port does not remove the package. The
package stays for its broader family, as the threading ports do.

| Rank | Rule     | Shape                                                                 | Score | Action |
| ---- | -------- | --------------------------------------------------------------------- | ----- | ------ |
| 1    | MER0059  | `IndexOf`, `FindIndex`, or `BinarySearch` result used as an index or range with no miss guard | 5/5 | Port |
| 2    | MER0048  | Exception message text drives a branch, switch, or catch filter        | 5/5 | Port |
| 3    | MER0043  | `First`, `Last`, `ElementAt`, `Take`, or `Skip` on a dictionary or set before any ordering step | 5/5 | Port |
| 4    | MER0045  | Broad catch around cancellation-aware await converts cancellation into a failure | 5/5 | Port a narrower shape |
| 5    | ZA0111   | `foreach` or LINQ over `ConcurrentDictionary.Keys` or `.Values`        | 5/5 | Port with a fix |
| 6    | MER0047  | Delegate or event invocation inside a `lock` body                      | 4/5 | Port |
| 7    | MER0060  | `MemoryStream.GetBuffer` array escapes before a written range is applied | 4/5 | Extend E128192 |
| 8    | MER0056  | Generic `Enum.Parse` or `TryParse` result with no `Enum.IsDefined` proof | 4/5 | Port |
| 9    | MER0055  | Multi-byte `BitConverter` conversion with no explicit byte order       | 4/5 | Port |
| 10   | MER0050  | Instance `GetHashCode` used outside an equality hash                  | 4/5 | Port a narrower shape |
| 11   | MER0012  | `IHealthCheck` implementation with no matching registration           | 4/5 | Port |
| 12   | MER0010  | Timer construction, or `Task.Delay`, outside a `TimeProvider` boundary | 4/5 | Port a narrower shape |
| 13   | MER0007  | Raw `IConfiguration` read outside the composition root                | 4/5 | Port with options |
| 14   | ZA0803   | `Enum.GetName` or `Enum.GetValues` inside a loop                      | 4/5 | Port |
| 15   | ZA0110   | `params T[]` parameter that the method only reads                     | 4/5 | Port for non-public methods |
| 16   | ZA0301   | Small fixed-size byte array allocated per call                        | 4/5 | Port |
| 17   | ZA0108   | `ToList` on a `List<T>`, or `ToArray` on a `T[]`                      | 4/5 | Port with a fix |
| 18   | MER0011  | Mutable static state in a controller or authentication handler        | 4/5 | Port |
| 19   | MER0053  | Signed `Math.Abs` result used as the left operand of `%`              | 3/5 | Port |
| 20   | ZA0302   | Large temporary array allocated per call without a pool               | 3/5 | Port with pooling policy |

## Port Notes

**MER0059.** E128170 owns a `Split` index and E128198 owns a `Substring` count.
E128106 owns an index from another collection. No rule owns a search result that
reaches an index or a range. Report only a known miss value of `-1` used without
a comparison, and cover `IndexOf`, `LastIndexOf`, `FindIndex`, and
`BinarySearch`.

**MER0048.** E128188 owns the catch filter case. The broader branch, switch, and
conditional cases stay open. Report text reads such as `ex.Message.Contains`,
not a structured exception property. Message text is localized and unstable.

**MER0043.** A `Dictionary` and a `HashSet` publish no order. A positional
selector over one returns a value that can change between runs. Report only a
direct dictionary or set source, or one reached through `Keys` or `Values`. A
preceding `OrderBy`, `OrderByDescending`, `ThenBy`, or `ThenByDescending`
clears the report.

**MER0045.** E128039 owns a catch filter. E128051 owns an `HttpClient` catch.
The general shape stays open: an awaited call that receives a token inside a
`try`, a catch-all clause, and no preservation of `OperationCanceledException`.
Report a rethrow, a preceding cancellation catch, or a filter that excludes
the exception as a preserving shape.

**ZA0111.** E128208 owns `ContainsKey` then indexer on the same dictionary. The
`Keys` and `Values` snapshot is a different cost and a different lock profile.
The fix must decline a loop body that writes to the same dictionary.

**MER0047.** E128240 owns a blocking call inside a lock. A delegate call is not
a blocking call. The hazard is reentrancy and a deadlock through the callee.
Report a delegate-typed or event invocation in a lock body. Keep the lock
expression outside the report location.

**MER0060.** E128192 owns the hidden-buffer throw. The new shape is a stale
range: the raw array escapes before the caller applies the written length.
Extend E128192 rather than add an ID. Report a return, a field or member store,
and an argument to a `byte[]` parameter. Accept `AsSpan(offset, length)` and
`ToArray` as a written range.

**MER0056.** An undefined numeric value can enter through `Enum.Parse<T>` or
`Enum.TryParse<T>`. Add `Enum.IsDefined` in the immediate flow as the clear.
Keep the rule on an ordinary enum. A flags enum accepts a bit combination.

**MER0055.** `BitConverter` uses the host byte order. A multi-byte read or write
needs an explicit order or a `BinaryPrimitives.Read*Endian` call. Keep the rule
on a multi-byte conversion. A single-byte conversion is portable.

**MER0050.** MA0021 owns `string.GetHashCode`. The general instance hash is
open. The rule as published over-reports a legitimate dictionary seed. Narrow
it to a hash that crosses a durable boundary: persistence, serialization, a log,
a file name, or a process-to-process key.

**MER0012.** A health check type that nothing registers runs never. The rule
reads an `IHealthCheck` implementation and the generic registration methods.
Report a source implementation with no matching registration in the
compilation. An assembly outside the compilation stays out.

**MER0010.** E128003 owns direct clock reads. MA0166 and MA0167 own a missing
`TimeProvider` argument. Timer construction and a `Task.Delay` outside a loop
stay open. Report construction in production code, not in a test or a
`TimeProvider` implementation.

**MER0007.** A configuration read outside the composition root hides a
dependency and blocks a test override. The rule needs an exempt namespace list
and an exempt type list. Default the lists to the host startup types. Report
`IConfiguration` member reads and `.Bind` calls outside the exempt set.

**ZA0803.** E128207 owns a `System.Type` member lookup in a loop. The `Enum`
static methods are a separate reflection path. Report `GetValues`, `GetNames`,
and `GetName` inside a loop body. A one-shot call stays silent.

**ZA0110.** MA0109 asks for a `Span<T>` overload. This rule changes the
declaration to `params ReadOnlySpan<T>`. Restrict the rule to a non-public
method that only reads the array. Skip an override, an interface
implementation, a virtual method, and a method group use.

**ZA0301.** E128109 and PSH1009 own stack safety. This rule owns adoption for a
small fixed ceiling. Cap the suggestion at 256 bytes. Skip an async method, an
iterator, and a buffer that escapes the method.

**ZA0108.** SS041 owns materialization before a deferred call. A copy of an
already materialized value is a different waste. The fix is mechanical. Keep
the rule to a source whose static type already equals the result type.

**MER0011.** MA0069 owns a visible non-constant static field. A private static
mutable field stays open. Report a controller or an authentication or session
handler with a static field that is not `readonly`, or a `readonly` field of a
mutable collection type.

**MER0053.** `Math.Abs(int.MinValue)` returns `int.MinValue`. A modulo then
returns a negative bucket index. The shape is rare and the repair is a cast to
`long` or an unsigned type. Report an integral `Math.Abs` result used directly
as the left operand of `%`.

**ZA0302.** E128070, E128110, and E128270 own rent bounds, zeroing, and return.
This rule owns adoption. A port must carry the pool-zeroing policy in the same
diagnostic, or a consumer can copy secret material into a shared pool. Keep the
recommendation at 4 KB and above, and require a `finally` return.

## Declined Overlaps

These shapes have an owner, or the shape costs more than the rule returns.
They stay out of the register.

| Source                       | Shape                                      | Owner or reason |
| ---------------------------- | ------------------------------------------ | --------------- |
| MER0035                      | Route boundary passes `CancellationToken.None` | MA0032, MA0040 |
| MER0036                      | String ordering comparer missing           | MA0002 |
| MER0038                      | `SemaphoreSlim` release ownership          | E128175 |
| MER0040                      | `JsonElement` lifetime                     | E128041 |
| MER0046                      | `TaskCompletionSource` continuation option | E128159 |
| MER0049                      | Array reference equality                   | E128238 |
| MER0051                      | Async lambda converts to a void delegate   | E128310, MA0147 |
| MER0052                      | Collection mutation during `foreach`       | E128155 |
| MER0057                      | Midpoint rounding missing                  | MA0193 |
| MER0058                      | Bounded `stackalloc`                       | E128109, PSH1009 |
| MER0023                      | Detached task ownership                    | MA0134 |
| MER0062, MER0063             | Readability and vocabulary rules           | Repository style |
| ZA0101, ZA0102               | `FrozenDictionary`, `FrozenSet`            | E128027 |
| ZA0103                       | `CollectionsMarshal.AsSpan` iteration      | E128084 |
| ZA0104                       | `SearchValues`                             | E128102, E128124 |
| ZA0105                       | `TryGetValue` over `ContainsKey`           | CA1854, E128208 |
| ZA0106                       | Materialization before a deferred call     | SS041 |
| ZA0107                       | Collection presize                         | E128205 |
| ZA0109                       | Zero-length array                          | PSH1001 |
| ZA0201                       | Concatenation in a loop                    | E128067, PSH1206 |
| ZA0203                       | `Substring` to `AsSpan`                    | CA1846 |
| ZA0204                       | `string.Format` alternatives               | E128015, MA0111 |
| ZA0205                       | `CompositeFormat` cache                    | PSH1223 |
| ZA0206                       | Span `ToString` before a call              | SS064 |
| ZA0209                       | Boxing in string concatenation             | RCS1198 |
| ZA0210                       | UTF-8 literal                              | E128141 |
| ZA0211                       | Span-based `Split`                         | E128231 |
| ZA0212                       | Parse versus `TryParse`                    | E128089 |
| ZA0303                       | Rented array never returned                | E128270 |
| ZA0304                       | Static lookup table                        | E128061 |
| ZA0401                       | `LoggerMessage` source generator           | CA1848, E128122 |
| ZA0501                       | Value type boxing in a loop                | RCS1198 |
| ZA0601                       | LINQ in a loop                             | E128066 to E128068 own the material cases, and a broad rule adds allocation noise |
| ZA0603 to ZA0605             | LINQ count, any, indexer                   | PSH1103, PSH1106, RCS1080, MA0098, MA0112 |
| ZA0606                       | `foreach` over an interface-typed variable | The declared type is often fixed by an API, and the signal is weak |
| ZA0607                       | Multiple enumeration                       | CA1851, PSH1125 |
| ZA0701                       | `GeneratedRegex`                           | E128123, MA0110 |
| ZA0801                       | `Enum.HasFlag` boxing                      | Inert on `net11.0` |
| ZA0802                       | `Enum.ToString` allocation                 | Low value outside a test fixture |
| ZA0901                       | Sealing                                    | E128005 |
| ZA1101                       | Redundant async and await                  | RCS1174, PSH1311 |
| ZA1102                       | `CancellationTokenSource` dispose          | CA2000 |
| ZA1104                       | `Span<T>` in an async method               | Compiler error |
| ZA1401, ZA1402               | Static lambda, state-passing overload      | PSH1000, PSH1011 |
| ZA1501, ZA1502, ZA1503       | Struct hash, finalizer, `IEquatable`       | MA0065, MA0055, E128253 |
| ZA1601                       | Struct field padding                       | Layout changes can break interop and serialization |
| ZA1602                       | False sharing                              | Opt-in and niche |
| ZA1701 to ZA1710             | Native AOT breakers                        | Deferred. The `IsAotCompatible` projects run IL2026 and IL3050. Recheck each sink before a port |

## Recommendation

Port the five 5/5 shapes first: MER0059, MER0048, MER0043, MER0045, and ZA0111.
They cover a crash, a fragile control-flow decision, a nondeterministic result,
a swallowed cancellation, and a lock-taking snapshot. The six 4/5 correctness
shapes follow. The performance tail can wait for consumer evidence.

Both packages stay installed. A port removes no package. Each ported E128 rule
reports the same shape or a narrower one, and each source rule keeps an owner
note in the port record.

## Outcome

All twenty shapes shipped in E128.Analyzers 3.25.0. Nineteen are new rules from
E128327 to E128345. The twentieth widens E128192. Every source rule that the
port covers holds `none` in `.globalconfig` with the E128 ID as the owner. The
tests, the release rows, and the README rows live with each rule.

## Related

- [index.md](index.md): open candidate register
- [configuration.md](../analyzers/configuration.md): root analyzer policy and the rule-count gate
- [porting-third-party-rules.md](../analyzers/porting-third-party-rules.md): port method and parity matrix
- [analyzer-package-adoption.md](../../decisions/analyzer-package-adoption.md): adoption decision for both packages
- [disabled-rules.md](../analyzers/disabled-rules.md): every `none` rule and its owner
