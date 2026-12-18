# Security Rule Detail Notes
*Updated: 2026-12-18T21:49:00Z*

Detection shape and exclusions for the E128 security rules that the main rule
table cannot show. The severity and the code-fix status live in
`src/E128.Analyzers/README.md`. The shared rule notes live in
[rule-details.md](rule-details.md). The analyzer strategy lives in
[analyzers.md](../analyzers.md).

### E128157: Fixed-time comparison of a secret-derived value

Flags a variable-time equality test whose operand name or producer marks a
secret. The weak-name path treats a name that ends in `Hash` as a hash when any
other weak word is a compound qualifier such as `expected`. As a result, a
plain content hash comparison stays silent. A weak word such as `token` or
`digest` still reports, and a secret-name or HMAC producer check runs first.
The code fix replaces `SequenceEqual` with `CryptographicOperations.FixedTimeEquals`
and declines a possibly null or reassigned operand.

### E128227: HTTP body read without a size bound

Flags `HttpContent.ReadAsStringAsync`, `HttpContent.ReadAsByteArrayAsync`,
`HttpClient.GetStringAsync`, and `HttpClient.GetByteArrayAsync`. All four buffer
the whole response body in memory. An untrusted server can then answer with a
body that exhausts the heap.

The rule matches the method symbol, so a user type with the same method name
stays silent. A body bound counts when it sits in the enclosing method body or
the enclosing lambda body, and the rule resolves the bound by symbol, not by
name text:

- A resolved `HttpContent.LoadIntoBufferAsync` call whose first parameter is
  `long`, with or without a trailing `CancellationToken`. The parameterless
  overload and the `CancellationToken`-only overload do not bound anything.
- A null-safe `ContentLength` comparison on the same receiver chain. The check
  must precede and dominate the read. A read inside the `then` branch needs a
  condition that is false when `ContentLength` is `null`. A read outside it
  needs a condition that is true when `null` and a `then` branch that throws
  or exits, so a chunked response fails closed. The branch must exit on every
  path, so a conditional return inside it does not bound the read. A plain `>`
  guard is false when `null`, so it never bounds the read.
- A local whose initializer is a `ContentLength` access on the same chain
  counts as the bound variable.
- For an `HttpClient` read, a `MaxResponseContentBufferSize` write on the same
  client chain. The write is an assignment statement or an object initializer
  on a local client, explicit or target-typed. It must precede and dominate the
  read. A write inside a branch the read can skip does not bound it. A bound that
  the client reassigns before the read does not count, and a bound inside a `try`
  block does not dominate the read.

A `MaxResponseContentBufferSize` setting does not bound a direct content read.
The setting caps the client buffer only, so a read through
`HttpContent.ReadAsStringAsync` stays unbounded. For an `HttpClient` read, the
same setting is the bound. A bound in a different method or type is invisible,
so a client configured in a composition root needs a bound in the read scope or
an analyzer suppression at the read site.

An in-memory content type needs no bound: `ByteArrayContent`, its derived
`StringContent` and `FormUrlEncodedContent`, `ReadOnlyMemoryContent`, and
`JsonContent`. `StreamContent` and `MultipartContent` stay in scope, because
their source size is unknown at the read site.

`TextReader.ReadToEndAsync` stays out of scope. A file or console reader has no
local cap to detect, and every file read would report. The fix inserts the
`LoadIntoBufferAsync` bound before the read statement. The cap comes from the
`e128_http_body_max_bytes` option.

The fix inserts the bound only on `HttpContent` reads. A read outside an awaited
context gets no fix. So do an underivable receiver chain, an already bounded
read, and a read outside a statement list. A braceless `if` body is the last
shape, because the insert needs a list position. The code fix stays on
`HttpContent` reads, because an `HttpClient` bound needs a response-level
rewrite.

`tests/.globalconfig` and `benchmarks/.globalconfig` set E128227 to `none`. A
test reads a fixed response from its own app, and a benchmark must not add a
check to the measured path.

The rule needs `System.Net.Http.HttpContent` for the content shape and
`System.Net.Http.HttpClient` for the client shape. Without that type it
registers no action for that shape. A consumer with no HTTP reference gets no
report.

### E128228: Token validation flag set to constant false

Flags an assignment of a literal `false` to a validation flag on
`Microsoft.IdentityModel.Tokens.TokenValidationParameters`. The analyzer resolves
the property symbol and the containing type, so an unrelated type with the same
property name stays silent. One `SimpleAssignmentExpression` action covers an
object initializer assignment and an assignment after construction.

Five flags default to `true`: `ValidateIssuer`, `ValidateAudience`,
`ValidateLifetime`, `RequireExpirationTime`, and `RequireSignedTokens`.

`ValidateIssuerSigningKey` defaults to `false`. The rule reports that flag with
its own message, because the assignment matches the default and changes no
runtime behavior.

The rule reports only a literal `false`, including a parenthesized literal. A
value read from configuration, a local, or a `const` stays silent, because the
rule cannot judge it. The safe value depends on the deployment, so the rule
carries no code fix.

The rule needs `Microsoft.IdentityModel.Tokens.TokenValidationParameters`.
Without that type it registers no action, so a consumer with no JWT reference
gets no report.

The analyzer declares two descriptors with one ID. The test harness cannot infer
a named markup diagnostic when descriptors share an ID, so the tests supply an
explicit `DiagnosticResult` with a keyed location.

### E128264: Overlapping Alternatives in a Repeated Group

Severity: **Warning**. Category: `E128-Security`. `GeneratedRegexAnalyzer` reports
it from the pattern literal of a `[GeneratedRegex]` attribute, in the same pass
as E128013 and E128014. `GeneratedRegexBacktrackingHelpers.HasOverlappingAlternation`
finds a non-atomic group with an unbounded outer quantifier (`*`, `+`, or
`{n,}`), splits its body at top-level `|` characters, and compares the first
atom of every branch pair with `AtomsCanMatchSameText`. A pair that can match the
same first text reports, as in `^(a|ab)+$`, `^(a|a?)+$`, and `^(?:foo|foobar)*$`.

The rule stays silent for an atomic group and for a group with a bounded outer
quantifier. It carries no code fix, because the safe rewrite depends on the
language the pattern accepts. The attribute pattern must be a string literal.

### E128265: Non-Constant Regex Pattern With No Timeout

Severity: **Warning**. Flags `new Regex(pattern)` and the static `Regex.Match`,
`IsMatch`, `Replace`, and `Split` calls when all of these hold:

- The argument bound to the `pattern` parameter is not a compile-time string.
- No argument has type `TimeSpan`.
- No `RegexOptions` argument is a constant that carries `NonBacktracking`.

A `RegexOptions` value that is not a constant does not count as a mitigation.
The rule needs `System.Text.RegularExpressions.Regex`. It carries no code fix,
because the caller decides between `Regex.Escape`, pattern validation, and a
timeout.

### E128266: Certificate Chain Bypass

Severity: **Warning**. Two shapes report:

- A `Build` call on `X509Chain` used as an expression statement, so the `bool`
  result is discarded.
- A simple assignment to `X509ChainPolicy.VerificationFlags` whose constant value
  includes `AllowUnknownCertificateAuthority`, `IgnoreNotTimeValid`,
  `IgnoreWrongUsage`, or `IgnoreCtlNotTimeValid`, or an assignment of
  `X509RevocationMode.NoCheck` to `RevocationMode`.

A flag value that is not a constant stays silent. E128156 owns the validation
callback. The fix replaces a constant weakening with `X509VerificationFlags.NoFlag`
and deletes an `|=` statement. The `RevocationMode.NoCheck` and
discarded-`Build` shapes get no fix.

### E128267: Decompression Loop With No Output Bound

Severity: **Warning**. Reports a `while`, `do`, or `for` loop when all of these
hold:

- The loop body calls `Read` or `ReadAsync` on a receiver typed `GZipStream`,
  `DeflateStream`, or `BrotliStream`, or on a subtype that inherits the called
  method from a base type.
- The loop body calls `Write`, `WriteAsync`, `CopyTo`, or `CopyToAsync` on a
  receiver typed `MemoryStream`.
- No comparison in the loop condition or in an `if` inside the loop uses `<`,
  `<=`, `>`, or `>=` against a `.Length` or `.Position` member access or an
  identifier whose name contains `max`, `limit`, `cap`, or `bound`.

A `foreach` loop and a `ZipArchive` entry stream typed as `Stream` stay silent.
The bound test reads names, so a comparison against `buffer.Length` counts as a
bound. The fix introduces a running total before the loop, adds the chunk count
after each write, and throws past the cap. The cap comes from the
`e128_decompression_max_output_bytes` option. The `CopyTo` shape gets no fix.
A write count that is not an identifier or literal declines the whole fix,
because a partial bound leaves another write unbounded. A write statement that
is not in a statement list, such as the body of a braceless `if`, also
declines the whole fix.

### E128268: Symmetric Key From a Text Encoding

Severity: **Warning**. Flags an assignment to the `Key` property of a
`SymmetricAlgorithm` type when the right side is
`Encoding.UTF8.GetBytes(...)`, or the same call on `ASCII`, `Unicode`, `UTF32`,
or `Latin1`. The receiver must resolve to `System.Text.Encoding`, so a user type
with the same member names stays silent. A key from a local variable, a
`Rfc2898DeriveBytes` call, or a random generator stays silent. The rule carries
no code fix.

### E128272: Post-Quantum Migration Review

Severity: **Info**, disabled by default. The rule reports a framework call that
can need a post-quantum review:

- `RSA.Encrypt` and `RSA.TryEncrypt` suggest `MLKem`.
- `SignData`, `TrySignData`, `SignHash`, and `TrySignHash` on `RSA` or `ECDsa`
  suggest `MLDsa`.
- ECDH secret agreement and key derivation calls suggest `MLKem`.

The rule walks `OverriddenMethod` to the framework declaration. An override
reports, and a hidden method with the same name stays silent. A framework
provider subclass in the same assembly also reports, so
`RSACryptoServiceProvider.Encrypt(byte[], bool)` and
`RSACryptoServiceProvider.SignData(byte[], object)` report. Verification,
decryption, key management, symmetric cryptography, and generated code stay
silent. A family registers only when its suggested type has a public static
`GenerateKey` method that returns that type.

The rule carries no code fix. ML-KEM is a key encapsulation mechanism, not a
replacement for RSA data encryption. Platform support also varies by provider.
See the
[Microsoft platform matrix](https://learn.microsoft.com/dotnet/standard/security/cross-platform-cryptography#post-quantum-cryptography).

### E128293: Run-time Type Activation

Reports `Activator.CreateInstance` over `Type.GetType` or `Assembly.GetType`
with a name that is not written in source. It also reports
`Assembly.Load(byte[])`, `Assembly.Load(Stream)`, and
`AssemblyLoadContext.LoadFromStream`. A literal type name, `typeof(T)`, and a
literal byte array stay silent. The rule follows a local initialized from a type
lookup in the same method. A cross-method flow is out of scope. No code fix.

### E128294: gRPC Detailed Errors

Reports `GrpcServiceOptions.EnableDetailedErrors = true` in an object
initializer or an assignment. A constant `false` and a non-constant value stay
silent. No code fix applies, because development needs the option.

### E128295: gRPC Credentials Over Plaintext

Reports `GrpcChannel.ForAddress` with a constant `http://` address and a
`GrpcChannelOptions` that sets `Credentials`. A loopback address, `https://`,
and a channel without credentials stay silent. An `Intercept` chain is out of
scope. No code fix applies.

### E128296: Literal or Reused IV or Nonce

Reports a literal, zero-initialized, or `static readonly` value assigned to
`SymmetricAlgorithm.IV`, and a literal or static nonce passed to `AesGcm` or
`AesCcm` `Encrypt` or `Decrypt`. A random source, a parameter, and an instance
field stay silent. Cross-call reuse is out of scope. No code fix applies.
