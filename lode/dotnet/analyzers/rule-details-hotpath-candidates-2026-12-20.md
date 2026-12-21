# Rule Details: Telemetry Hotpath Candidates 2026-12-20
*Updated: 2026-12-21T03:26:58Z*

This file records the detection shapes for the three telemetry hotpath
candidates implemented on 2026-12-20. The source read lives in
[telemetry-hotpath-perf-fixes-2026-12-20.md](../analyzer-candidates/telemetry-hotpath-perf-fixes-2026-12-20.md)
and
[telemetry-hotpath-hardening-fixes-2026-12-20.md](../analyzer-candidates/telemetry-hotpath-hardening-fixes-2026-12-20.md).

## Design

- **E128421, Bound options property type is not configuration-bindable.**
  Reports a public settable property on a type bound through
  `AddOptions<T>().Bind(...)`, `BindConfiguration(...)`, or
  `Configure<T>(IConfiguration)`. The rule resolves the options type through the
  framework extension symbols. It checks public instance properties with a public
  setter and a public getter or no getter. It unwraps a nullable value type.
  Allowed shapes are primitives, `string`, enums, arrays, collections, types with
  `TypeConverterAttribute`, framework types, the listed scalar BCL types, and
  complex types with public settable state or a public constructor. A record with
  a public constructor is allowed. The report sits on the property identifier
  with the property, options, and property type names. No code fix, because the
  boundary mapping is a caller decision. Detection is one pass over the options
  type properties when the binder call occurs. The rule stays silent for a
  non-public member, a static member, an indexer, a property without a setter, a
  path that does not target `OptionsBuilder<T>`, and a type with no binding call.

## Reliability

- **E128368, Unfiltered cancellation catch swallows caller cancellation.**
  The loop scope is unchanged. The widening adds a method scope for a catch with
  no `when` filter when the caught type derives from
  `OperationCanceledException`. The enclosing member chain supplies each
  `CancellationToken` parameter. The rule stays silent when the catch block has
  a throw statement or calls `ThrowIfCancellationRequested` on a caller token.
  The walk skips lambdas and local functions in the catch block. A preceding
  catch in the same `try` clears the report when it catches cancellation and its
  filter reads a non-negated caller `IsCancellationRequested` property. A negated
  filter does not clear the report.
- **E128422, Shared state file is written in place.** Reports `File.Create` and
  the six `File.WriteAll*` methods on a state path. The member must contain a
  serialization call, matched by the method name text `Serialize` or
  `WriteObject` on a `*Serializer` type. The path must trace through fields,
  properties, and locals to a field or property of the enclosing type. The type
  must read that symbol back through a `File` read call or `File.Exists`. A path
  derived from `Path.GetTempPath`, `Path.GetTempFileName`,
  `Path.GetRandomFileName`, or `Guid.NewGuid` stays silent. A path that comes
  from a parameter or a local with no field root stays silent. The rule adds a
  `LocalApplicationData` note when the path expressions reference
  `SpecialFolder.LocalApplicationData`.
- **E128422 code fix.** Handles `File.Create` in a `using` declaration with the
  serialize call next, `File.Create` in a `using` statement with a block, and
  `File.WriteAll*` in an expression statement. It accepts a simple identifier or
  member chain path. It writes a random temp file beside the target, commits with
  `File.Move(..., overwrite: true)`, and deletes the temp file in a `finally`
  block whose `File.Delete` call has its own `IOException` catch. It declines a
  path with a call, a member with a read or catch, a stream used after the
  serialize call, a directive or comment on the statement, a taken temp name,
  and a compilation without the three-argument `File.Move` overload.

## Related

- [index.md](../analyzer-candidates/index.md): open candidate rows
- [catalog.md](../analyzer-candidates/catalog.md): shipped rules
- [Analyzer Authoring](authoring.md): rule registration and code fix rules
- [Code Fix Failure Modes](code-fix-failure-modes.md): decline and safety rules
