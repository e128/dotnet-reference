# Dotnetarium Review Sweep 2026-12-06
*Updated: 2026-12-07T00:00:00Z*

Read of the Dotnetarium 2.x security analyzer catalog ([dotnetarium/dotnetarium](https://github.com/dotnetarium/dotnetarium)) against the shipped E128 rules and the installed Sonar security rules. Dotnetarium is Apache-2.0, at stable release v2.10.0, with two contributors. The NuGet analyzer needs a Roslyn 5.0 host and targets .NET 8, 10, and 11.

The catalog carries 24 rules, DNA0001 to DNA0024, each mapped to a CWE. Most duplicate a shipped E128 rule or an installed Sonar rule. The other four shapes shipped in E128.Analyzers 3.18.0.

## Candidate Rows Taken

| Dotnetarium | Shape | Score | Result |
|-------------|-------|-------|--------|
| DNA0015 | Fixed encryption IV or nonce | 3/5 | E128296. Sonar S3329 covers a predictable CBC IV only. A literal or reused nonce in another mode had no owner, and a literal assignment is decidable. |
| DNA0018 | gRPC detailed errors enabled | 3/5 | E128294. `GrpcServiceOptions.EnableDetailedErrors = true` leaks exception text to clients. No installed rule read the gRPC option. |
| DNA0019 | gRPC call credentials over plaintext | 3/5 | E128295. E128146 covers the TLS version, not credentials sent on a plaintext channel. |
| DNA0017 | Hardcoded post-quantum private key | 2/5 | E128165 widening. E128165 owns hardcoded secrets, so the PQC key-import sinks joined that rule rather than a new rule. |

## Owned Shapes

These stay out of the register because an installed rule reports them.

| Dotnetarium | Title | Owner |
|-------------|-------|-------|
| DNA0001, DNA0002, DNA0003 | SQL, OS command, XSS | Sonar S2077, S2076, S5131 |
| DNA0004, DNA0005 | Path, open redirect | Sonar S2083, S5146 |
| DNA0006, DNA0007 | LDAP, XPath | Sonar S2078, S2091 |
| DNA0011, DNA0012 | SSRF, dynamic code | Sonar S5144, S1523 |
| DNA0008 | Risky Json.NET TypeNameHandling | Sonar S5773 |
| DNA0009 | Hard-coded secrets in code | E128165 |
| DNA0010 | Insecure cookie configuration | E128283 |
| DNA0013 | Legacy cipher use | E128148, E128071 |
| DNA0014 | ECB mode use | E128144 |
| DNA0016 | Low PBKDF2 work factor | E128145 |
| DNA0020 | TLS certificate validation bypass | E128156, E128266 |
| DNA0021 | XML external entity resolution | Sonar S2755 |
| DNA0022 | Hard-coded network credentials in config | E128284, gitleaks |
| DNA0023 | Unsafe BinaryFormatter deserialization | Sonar S5766 |
| DNA0024 | Unrestricted credentialed CORS | E128241 |

E128 has no dataflow engine, so the taint family stays with the Sonar hotspots. Building one is a separate decision, not a rule candidate.

## Adoption

The watch trigger is met: stable v2.10.0 on the current SDK, the Apache-2.0 question resolved, and two contributors. Adoption would enable 24 security rules at once and needs its own evaluation, so this read records the shapes and does not adopt the package.
