# Code Fixer Decisions: Security
*Updated: 2026-12-04T19:27:28Z*

Rationale removed from source comments. Each section names the type or rule that
carried it. Read this page before you change or delete the matching check.

## CertificateValidationBypassCodeFixProvider

- Deletes only the accepting callback assignment or the `SslStream` callback
  argument. A callback that inspects the chain or the policy errors keeps its
  code.
- Accepts the fix only for the constant-true shapes that the analyzer isolates.
  A resolved local or method may change between the analysis and the fix.
- Declines an assignment that is the whole body of a braceless `if`. The
  statement is not in a statement list, and `RemoveNode` throws on it.
- Makes a setup that accepted a self-signed certificate fail on the next
  request. That failure is the purpose of the rule.

## RngServiceProviderCodeFixProvider

- Replaces the parameterless constructor with
  `RandomNumberGenerator.Create()`.
- Declines an instance that flows into a concretely typed declaration. The
  replacement returns the base type, so the assignment would stop compiling.
- Declines a constructor with arguments. `Create()` takes none, and the
  arguments would change the seeded behavior.

## Sha3FamilyCodeFixProvider

- Maps `SHA3_256` to `SHA256`, `HMACSHA3_256` to `HMACSHA256`, and
  `OaepSHA3_256` to `OaepSHA256`. The same map covers the 384 and 512 sizes.
- Skips `Shake*` and `Kmac*`. Neither has a same-length SHA-2 counterpart.
- Changes the digest value, so a stored hash or a peer comparison fails. The
  risk matches the E128071 fixer, and the README states it.

## WeakTlsSwitchCodeFixProvider

- Deletes the whole `AppContext.SetSwitch` statement for the constant-true
  `DontEnableSchUseStrongCrypto` and `DontEnableSystemDefaultTlsVersions`
  switches. The switch re-enables weak TLS, and no weaker statement keeps the
  call, so removal is the only mechanical repair.
- The provider repeats the two switch names in front of the analyzer, because
  the analyzer constants are private. A name change in the analyzer needs the
  same change here.
- Declines the protocol member, the weak-bit cast, and the complement shapes.
  The correct protocol value is a deployment decision, and a rewrite would
  pick it for the caller.
- Declines a switch statement that is the whole body of a braceless `if`. The
  statement is not in a statement list, and `RemoveNode` throws on it.

## AesGcmTagSizeCodeFixProvider

- Replaces a literal `tagSizeInBytes` argument below 16 with 16 and resizes a
  literal-sized `Encrypt` or `Decrypt` tag buffer to 16. The 16-byte tag is
  the house policy minimum, and the analyzer message already states it.
- Declines any size that is not a numeric literal. A const local or a readonly
  field owns the value at its definition site, and the fix must not leave the
  site and the call at two different sizes.

## ChainVerificationFlagsCodeFixProvider

- Replaces a nonzero `VerificationFlags` assignment value with
  `X509VerificationFlags.NoFlag`, and deletes a compound `|=` statement. Both
  repairs restore the default state, which checks everything.
- Declines a `RevocationMode.NoCheck` assignment and a discarded chain Build
  result. The revocation choice and the follow-up check are caller decisions,
  and no constant restores them.
- Declines a compound assignment that is the whole body of a braceless `if`.
  The statement is not in a statement list, and `RemoveNode` throws on it.

## HttpBodyBoundCodeFixProvider

- Inserts `await <content chain>.LoadIntoBufferAsync(<cap>);` before the
  statement that encloses an awaited read. The bound must precede the read on
  the same chain, and the statement boundary is the only safe insertion point.
- Reads the cap from the `e128_http_body_max_bytes` option with a safe default
  of 134_217_728. The cap is a caller decision, so the fix never invents one.
- Declines a read whose innermost statement is not in a statement list. A
  braceless `if` body is that shape, and the insert needs a list position.
- Declines a read that is not awaited, a receiver root that is not derivable,
  a read in a field initializer, and a read inside an expression-bodied
  function. The inserted `await` needs an awaitable context and a statement.
- Offers no fix-all. Two inserts in one member work as single fixes, but a
  batch merge needs a dominance guard the provider cannot prove. The analyzer
  already proved the absence of a dominating bound, so the provider does not
  repeat that proof.
- The receiver root helper lives in `HttpContentChain` and is shared with the
  analyzer, so both sides tie bounds to the same chain.

## DecompressionBoundCodeFixProvider

- Declares `var total = 0;` before the reported loop and, after every
  MemoryStream write statement inside the loop, adds the written count to the
  total and throws past the cap with
  `ArgumentOutOfRangeException.ThrowIfGreaterThan`. That is exactly the shape
  the analyzer accepts as a running-total bound.
- Reads the cap from the `e128_decompression_max_output_bytes` option with a
  safe default of 1_073_741_824. The cap is a caller decision.
- Declines the CopyTo shape, because a single call has no per-write statement
  to follow. A write count that is not an identifier or a literal declines the
  whole fix, because the total needs the exact written count for every write.
- Declines a write statement whose parent is not a block or a switch section.
  A write in a braceless `if`, `for`, or `while` body has no statement list to
  receive the two inserted statements.
- Offers no fix-all. The insertions sit inside a loop body, and a batch merge
  needs a dominance guard the provider cannot prove.

## CryptoFactoryCodeFixProvider

- Replaces a direct Managed or CNG creation with the abstract factory call,
  and keeps an RSA or DSA key size or an ECCurve curve argument. The
  structured rewrite lives in `CryptoFactorySuggestion`, which the analyzer
  reads for its message text, so the report and the fix cannot drift.
- The analyzer reports only what the fix can repair: a parameterless creation
  and a single keepable argument. Shapes whose only remedy is a typed
  declaration or a concrete-type member are no longer reported.
- Declines a concretely typed declarator, a pass-through to a concretely
  typed parameter, and a field or property target. The factory returns the
  base type, so the rewrite would stop compiling at those targets.
- Declines a creation that carries an object initializer. The factory call is
  an invocation, so it cannot carry the initializer, and dropping the
  initializer would discard the caller's settings.

## Declined fixes

Each rule below reports a peer, deployment, or policy decision. A mechanical
rewrite would pick a value that the caller must choose.

- E128143: The RSA key size and the approved curve are policy values.
- E128144: The authenticated cipher mode is a peer and policy decision.
- E128145: The PBKDF2 iteration count is a policy value.
- E128148: The approved cipher set is a policy value.
- E128151: The HMAC key material is caller data.
- E128164: The URL must come from bound configuration, which is deployment data.
- E128165: The secret must come from configuration, and the fix must not invent it.
- E128166: The redaction shape for a logged value is application policy.
- E128184: The safe delete root is deployment policy.
- E128191: The PFX key storage choice is a deployment decision.
- E128202: The JWT claim validation rules are policy.
- E128228: The token validation flag value is a security policy decision.
- E128241: The allowed CORS origins are deployment policy.
- E128265: The regex timeout value is a policy value.
- E128268: The symmetric key derivation is a policy decision.
- E128272: The post-quantum migration is a protocol and design decision.

Related: [Decision Records](summary.md) explains how to use this page.
