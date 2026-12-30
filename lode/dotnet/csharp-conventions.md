# C# Conventions
*Updated: 2026-12-30T17:52:49Z*

Write these idioms on the first pass. `.editorconfig` and the analyzer set
cover most C# style. This file covers the gaps, the constructs to avoid, and
the search to run before you write a utility.

## Language Version

Projects compile at `LangVersion` `latest` from `Directory.Build.props`. The
three analyzer projects pin `LangVersion` to `14.0` for the formatter reason.
See [.NET 11 Upgrade Practices](net11-upgrade.md).

Primary constructors are off. `csharp_style_prefer_primary_constructors` is
`false`. Collection expressions are on.
`dotnet_style_prefer_collection_expression` is `true`. Use `var` everywhere.
Use file-scoped namespaces. See [Practices](../practices.md) Code Style
Choices.

## Null Handling

- Write `is null` and `is not null`. Never write `== null` or `!= null`.
- Trust the nullable annotation. Do not add a null check when the type proves
  the value is present.
- Use the null-conditional operator where it applies, for example
  `scope?.Dispose()`.
- Use `ObjectDisposedException.ThrowIf` instead of a hand-written disposed
  check.

The null-forgiving operator ban lives in
[Quality Gates](../../rules/quality-gates.md).

## Expressions and Patterns

- Use pattern matching and a switch expression in place of an `if` chain.
- Use `nameof` for every member name that you write as a string literal.
- Keep the final `return` statement of a method on its own line.

## Collection Counts

- Read a collection count from `.Count`, `.Length`, or a lookup property.
- Never loop or sum to derive a count that the collection already exposes.
- Use the count directly to presize a collection or to initialize an array.

## Buffers and Spans

Choose buffer storage by size and lifetime. Do not pool only to avoid an allocation. A 16-byte buffer is often cheaper on the heap than in a pool.

- Give every rented `ArrayPool<T>` buffer one owner. Zero the whole array before `Return`. Return it from `finally` only when every consumer is finished. E128110 and E128270 enforce this.
- Do not let a rented buffer outlive the method unless ownership moves with an explicit `return`. E128111 reports a use after `Return`.
- Cap the rental size. Define a fallback for input above the cap, because the pool keeps the largest array it ever handed out.
- Use `stackalloc` for a small fixed size outside a loop. No universal cap is safe, because recursion multiplies it. E128109 enforces a 1024-byte cap and rejects a loop.
- Never pass an unbounded external length to `stackalloc`.
- A `Span<T>` cannot cross an `await`. Use `Memory<T>` for bytes that outlive the method.
- A span avoids a copy only while the source stays valid and unchanged. Copy when the caller keeps the bytes.
- For a tiny fixed buffer, measure both forms. Pooling adds rent and return work. E128070 caps a rent, but it does not make the rent faster.
- Look for hidden copies: `ToArray`, `Encoding.GetBytes`, and `MemoryStream.ToArray`. Prefer a destination-span overload. E128271 reports a `MemoryStream` round trip that copies an array.

## Formatting

- Declare one file-scoped namespace per file.
- Write one `using` directive per line.
- Put a blank line before an XML documentation comment that follows code.
- Leave no trailing whitespace on any line.

Implicit usings are disabled. Give every C# file explicit `using` directives.
The format gate lives in [Quality Gates](../../rules/quality-gates.md).

## Naming

`.editorconfig` owns every enforced naming rule. An interface begins with `I`.
A type and a non-field member use PascalCase. A private instance field uses a
leading underscore and camelCase. A static readonly field and a constant use
PascalCase. A local constant uses camelCase.

Each rule is an error, so IDE1006 fails the build. The
`NamingStyleCodeFixProvider` repairs a violation. Rider names the rules by its
own labels, such as `Local constants`. The repository rules keep the IDE and
the build in agreement.

Rider normalizes an acronym inside a name, so `MLKem` becomes `MlKem` and
`GCHandle` becomes `GcHandle`. Roslyn's PascalCase accepts both forms. Prefer
the Rider form when a name carries an acronym.

## Repository Files

- Never hand-edit `global.json`. The dependency automation owns the SDK pin.
- Keep build output under `artifacts/`. No `bin` or `obj` folder sits beside a
  project.

## Constructs to Avoid

Never generate these. Each one compiles cleanly and produces incorrect or
fragile code.

- Inject `TimeProvider` through DI instead of calling `DateTime.Now` or `DateTime.UtcNow` directly.
  Direct calls hide the clock dependency and prevent controlled tests.
- Use `IHttpClientFactory` instead of `new HttpClient()`.
  The factory handles socket lifetime, DNS changes, and the HTTP pipeline.
- Use `async Task` instead of `async void` outside an event handler.
  An `async void` caller cannot observe completion or exceptions.
- Await throughout instead of calling `.Result` or `.GetAwaiter().GetResult()`.
  Blocking on async work can deadlock.

Never hardcode a URL, a secret, or another security-relevant default in
source. Expose it through a strongly-typed options class. See
[security.md](../../rules/security.md).

## Reuse Before You Write

Search for an existing implementation before you write new utility code.
Duplicate code is a maintenance burden. Call the existing code. When it almost
fits, refactor it so both callers share it. Never copy a helper into a second
file.

Search first before you implement any of these:

- String helpers or extensions: `rg 'static.*string' src/ -g '*.cs'`.
- Path manipulation utilities: `rg 'Path\.|FileInfo' src/`.
- Collection helpers: `rg 'static.*IEnumerable' src/`.
- HTTP or fetching: `rg 'HttpClient|IHttpClientFactory' src/`.

Use `rg` or `fd` for these lookups. Both are fast and cheap. Analyzer and
code fix helpers have their own catalog in
[shared-helpers.md](analyzers/shared-helpers.md).

## Regex

The partial-property contract and example live in
[Quality Gates](../../rules/quality-gates.md).

## Related

- [Practices](../practices.md): design principles and code style choices
- [SOLID](../coding-standards/solid.md): design order and module depth
- [Analyzers](analyzers.md): the rules that enforce these idioms
- [Pooled Buffer Rules](analyzers/pooled-buffer-rules.md): buffer and `stackalloc` detection shapes
- [Analyzer Authoring](analyzers/authoring.md): rules for writing an analyzer
- [Shell Authoring](../infrastructure/shell-authoring.md): the shell script gate
