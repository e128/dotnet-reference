# Code Fixer Decisions: Security
*Updated: 2026-12-04T04:06:09Z*

Rationale removed from source comments. Each section names the type or rule that
carried it. Read this page before you change or delete the matching check.

## CertificateValidationBypassCodeFixProvider

- Deletes only the accepting callback assignment or the `SslStream` callback
  argument. A callback that inspects the chain or the policy errors keeps its
  code.
- Accepts the fix only for the constant-true shapes that the analyzer isolates.
  A resolved local or method may change between the analysis and the fix.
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

## Declined fixes

Each rule below reports a peer, deployment, or policy decision. A mechanical
rewrite would pick a value that the caller must choose.

- E128143: The RSA key size and the approved curve are policy values.
- E128144: The authenticated cipher mode is a peer and policy decision.
- E128145: The PBKDF2 iteration count is a policy value.
- E128146: The TLS protocol floor is a deployment policy value.
- E128148: The approved cipher set is a policy value.
- E128149: The AES-GCM tag size is a peer contract decision.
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
- E128266: The certificate trust decision is a policy decision.
- E128268: The symmetric key derivation is a policy decision.
- E128272: The post-quantum migration is a protocol and design decision.

## Conditional candidates

A later session can promote one of these rules after its gate lands.

- E128142: Needs a typed-declaration flow check in the analyzer.
- E128227: Needs a default body cap constant.
- E128267: Needs a default output cap constant and a total-variable
  introduction.

Related: [Decision Records](summary.md) explains how to use this page.
