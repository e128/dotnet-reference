# Reliability Rule Details: JSON
*Updated: 2026-12-20T13:13:01Z*

Detection shape and repair notes for the JSON deserialization reliability rules.

### E128178: Duplicate `JsonPropertyName` value

Severity: **Error**. Flags two members of one type that map to one JSON name.
System.Text.Json throws `InvalidOperationException` at the first serialize or
deserialize call.

An ignored member, an indexer, a static member, and an explicit interface
implementation are skipped. A member that is not public is skipped unless it
carries `[JsonInclude]`. A `[JsonIgnore]` with a condition other than `Always`
keeps the member in the contract. A derived member that overrides or hides the
base member it would collide with is skipped, because it replaces the base member
in the contract. The comparison uses `StringComparer.Ordinal`, so a name pair that
differs only by case does not report. The rule registers a named-type symbol
action, so a partial type is read once.

No code fix. The rename choice belongs to the caller.

## E128412: Required JSON constructor parameter has no default

Severity: **Warning**. Flags a nullable constructor parameter without a default
value on a type deserialized with `RespectRequiredConstructorParameters`.

The rule collects types from a source-generation context with
`JsonSourceGenerationOptions` enabled and from a `JsonSerializer.Deserialize` or
`DeserializeAsync` call whose options expression enables the option. It reads a
constructed options object and a local or field initializer in the same syntax
tree. It does not follow an assignment in a method body.

The parameter is reported when it is nullable, is not `ref`, `out`, `in`, or
`params`, and has no explicit default value. The rule reads a `[JsonConstructor]`
constructor first. Without one, it reads a single public constructor. A type
with a parameterless constructor and a parameterized constructor stays silent.

The code fix adds `= null` when the reported parameter is last or every
following parameter already has a default value. It declines when a later
parameter has no default value.

## E128414: JsonElement parsed through a document or serializer

Severity: **Warning**. Flags `JsonSerializer.Deserialize<JsonElement>` and a
`JsonDocument.Parse` local whose next statement returns `RootElement.Clone()` when default
options apply. `JsonElement.Parse` produces the same detached element without the document
or serializer wrapper.

The rule accepts the input types that `JsonElement.Parse` takes: `string`,
`ReadOnlySpan<char>`, and `ReadOnlySpan<byte>` for `Deserialize`, and `string`,
`ReadOnlyMemory<char>`, and `ReadOnlyMemory<byte>` for `JsonDocument.Parse`. A null,
default, or empty options construction counts as default. A behavior-changing options
argument, a `JsonTypeInfo` overload, a stream or document input, and a document whose
root element escapes stay silent. A document local that has any other statement before
the return also stays silent, because the fix removes the local declaration.

The code fix rewrites both shapes to `JsonElement.Parse` and adds the `System.Text.Json`
using when it is missing. A `ReadOnlyMemory` document input rewrites with `.Span` so the
`ReadOnlySpan` overload compiles. It declines when the invocation no longer matches the
two default shapes.

## Related

- [rule-details-reliability.md](rule-details-reliability.md): the other reliability rules
- [rule-details-reliability-concurrency.md](rule-details-reliability-concurrency.md): async and concurrent rules
- [rule-details-reliability-resources.md](rule-details-reliability-resources.md): resource lifetime rules
