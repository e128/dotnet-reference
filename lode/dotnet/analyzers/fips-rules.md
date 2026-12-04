# FIPS Cryptography Rules
*Updated: 2026-12-04T14:51:09Z*

The Security analyzer set enforces organization cryptography policy. All rules
report an error, so a policy break fails the build by default. E128071,
E128075, E128147, and E128150 are the rules with a code fix. The rule text lives
in `src/E128.Analyzers/README.md`. This file records the policy values and the
invariants that the rule set shares.

## Rule Map

| Rule    | Policy subject                                  |
| ------- | ----------------------------------------------- |
| E128071 | Blocked hash, cipher and padding algorithms     |
| E128075 | `System.Random` in a security context           |
| E128142 | Managed and CNG concrete type creation          |
| E128143 | RSA key size and named curve                    |
| E128144 | Cipher mode                                     |
| E128145 | PBKDF2 work factor and PRF                      |
| E128146 | TLS protocol version                            |
| E128147 | Obsolete `RNGCryptoServiceProvider`             |
| E128148 | Ciphers excluded by name                        |
| E128149 | AES-GCM tag size                                |
| E128150 | SHA-3, SHAKE and KMAC policy block              |
| E128151 | HMAC key length                                 |

## Policy Values

- Every rule reports an error. A policy break fails the build by default, so a
  consumer must fix the code or lower the severity in its own configuration.
  This repository has no exception. CA5394 and S2245 also cover insecure
  randomness, so E128075 and those rules can report the same code. See
  [redundant-rules.md](redundant-rules.md).
- RSA keys use at least 3072 bits. Approved curves are P-384 and P-521.
- PBKDF2 uses at least 600,000 iterations.
- AES-GCM uses the full 16-byte tag.
- An HMAC key is at least as long as the hash output.
- TLS is 1.2 or later.
- Organization policy blocks SHA-3, SHAKE and KMAC. NIST does not block them.
  The rule reports policy, not a NIST prohibition.
- E128150 reads direct use of SHA-3, SHAKE and KMAC types and hash names. It
  does not read post-quantum APIs. `MLKem`, `MLDsa`, `SlhDsa` and
  `CompositeMLDsa` pass, including the SHAKE parameter sets, because the
  platform provider runs the hash. `PostQuantumProviderCalls_NoReport` pins this.
  A direct `Shake128` or `Shake256` call still reports, even inside a managed
  post-quantum scheme. No consumer makes that call, so no exemption exists.
  Re-score the exemption when a consumer builds a managed scheme that needs
  SHAKE. NIST defines the schemes in
  [FIPS 203](https://csrc.nist.gov/pubs/fips/203/final),
  [FIPS 204](https://csrc.nist.gov/pubs/fips/204/final) and
  [FIPS 205](https://csrc.nist.gov/pubs/fips/205/final).
- DSA signature generation is blocked. DSA verification of an existing
  signature stays allowed.
- The E128071 fix maps each blocked hash type to its SHA-2 replacement, so the
  digest of existing data changes. The E128075 fix maps `Random.Shared.Next` to a
  single replacement. The other rules leave the replacement choice to the caller.
- Every rule analyzes generated code with
  `GeneratedCodeAnalysisFlags.Analyze | ReportDiagnostics`. Generated crypto
  code runs in production, so it meets the same policy.

## One Diagnostic per Type

E128071 reports a blocked type. E128148 reports a type whose name matches an
excluded cipher. `FipsTypeClassifier` gives each type one verdict, so the two
rules never report the same type. E128148 skips a type that E128071 blocks,
because the type or a base type is in the E128071 set. E128071 stops its
factory-name analysis when E128148 owns the type, so a call site also produces
one diagnostic.

E128148 matches a role word only when it ends the type name. `IdeaEngine`
reports. `IdeaRankingAlgorithm` and `IdeaManagedService` do not.

`FipsTypeClassifier` caches the verdict per compilation, so each rule reads the
shared verdict and holds no private copy.

Both rules inspect the static members `Create`, `HashData`, `TryHashData` and
`HashDataAsync`, which produce a value without `new`.

## Shared Helper

`FipsSymbolHelpers` in `src/E128.Analyzers/Security/` holds symbol matching,
constant resolution, hash-name reporting and buffer-length reading. The type
lives in three partial files: the core helpers, `FipsSymbolHelpers.BufferLength`
and `FipsSymbolHelpers.Assignments`. The buffer-length helpers cap
source-derived encoded text at 1 MiB before a decode or scan. An over-cap value
falls through to the fail-closed report. Rules call the helpers instead of
matching source text. `FipsTypeClassifier` holds the type verdict.

The helper also owns the hash tables. `Sha3TypeNames` and `Sha3AlgorithmNames`
hold the SHA-3 spellings for `FipsSha3Analyzer`. `HashOutputBytes` maps a hash
name to its output length for `FipsHmacKeyLengthAnalyzer`. `HashNamesByOid` maps
an object identifier to its hash name, and `ForbiddenHashOids` derives the
blocked subset for `FipsUnapprovedHashAnalyzer`. No rule keeps a private copy.

Invariants:

- Type matching uses symbols. A `using` alias or `using static` cannot hide a
  blocked type.
- E128071 reads the assignment target member name before it walks the
  assignment. A deconstruction assignment always enters the walk, because its
  targets appear only after the split.
- A hash name resolves through a static property, a constructor, a
  `FromOid` call, a conditional, a `??` or a switch expression. It also resolves
  through an unreassigned local or a `readonly` field that no constructor and no
  `init` setter writes.
- A name that appears more than once at one call site or one store reports once.
- A collection probe such as `Equals` or `Contains` on a framework type is
  skipped. A method that application code declares is not skipped.
- E128142 computes the factory suggestion once in `CryptoFactorySuggestion`,
  which serves the message text and the code fix. The report covers only the
  parameterless and keepable-argument shapes, so the fixable set matches the
  reported set.
- E128146 and E128149 carry a fixer: E128146 deletes a constant-true weak-TLS
  switch, and E128149 moves a literal tag size or tag buffer to 16 bytes.
- A buffer length resolves from an array creation, a collection expression, a
  `stackalloc`, `Encoding.GetBytes` and `Convert.FromBase64String` or
  `Convert.FromHexString` with a constant argument.
- A buffer length also resolves through a slice or a range: `AsSpan`, `AsMemory`,
  `Slice`, `RuntimeHelpers.GetSubArray`, an index expression and an array range.
  A non-constant bound makes the length unknown.
- E128143, E128145 and E128149 report a key size or work factor the rule
  cannot resolve, because a policy break must fail the build. A hash name the
  rule cannot resolve stays unreported.
- E128146 reads a mask without reporting it: a comparison, an `is` pattern, a
  bit test of a member or an OR of members, and a removal with `&=` or
  `x & ~member`. The complement of allowed members reports, and so does an
  `&` of two complements, which set every protocol that neither removes.
- E128144 and E128146 read a cast from another enum by its constant value. A
  cast from the same enum type is skipped, because the member reports.
- No rule reads memory or a runtime value.

## Hash Name Stores

A `HashAlgorithmName` that a wrapper receives as a variable is not resolved. The
store check reports a mutable field initializer, a property initializer and an
assignment to a `HashAlgorithmName` target. A `readonly` field resolves at each
use, so its initializer is not reported twice.

```csharp
private HashAlgorithmName _name = HashAlgorithmName.SHA1;          // reported
private static readonly HashAlgorithmName Ok = HashAlgorithmName.SHA256; // not reported
```

## Adding a Rule

Follow [authoring.md](authoring.md) and
[new-analyzer-checklist.md](new-analyzer-checklist.md). Assign the next
free id from [catalog.md](../analyzer-candidates/catalog.md). Add a row to
`AnalyzerReleases.Unshipped.md` and the README table in the same change. Run
`scripts/readme-table-diff.sh --analyzer`.

## Related

- [analyzers.md](../analyzers.md): analyzer strategy and the category map
- [catalog.md](../analyzer-candidates/catalog.md): the ID map and free IDs
- [../../terminology.md](../../terminology.md): the FIPS term
