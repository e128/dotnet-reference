# Security Policy

## Supported Versions

The latest minor release of `E128.Analyzers` receives security updates.
Older releases do not. The reference web app and CLI are samples, not a hosted
service.

| Version | Supported |
| --- | --- |
| 3.22.x | Yes |
| Earlier | No |

## Reporting a Vulnerability

Use GitHub private vulnerability reporting:

https://github.com/e128/dotnet-reference/security/advisories/new

Do not open a public issue for a suspected vulnerability.

Include these items in the report:

- The affected version.
- The diagnostic ID or project.
- The steps that reproduce the issue.
- The expected impact.
- Any suggested fix.

Do not include real credentials, customer data, or production secrets in the
report. Use a reserved example value instead.

## Response

The maintainer acknowledges a report within five business days. The maintainer
then sends an assessment and a disclosure timeline. A confirmed defect ships in
the next patch release.

## Scope

In scope:

- The `E128.Analyzers` NuGet package, including analyzers and code fixes.
- The reference web app and CLI when run as documented.
- Repository scripts, hooks, and CI configuration.

Out of scope:

- Findings that require a compromised machine or a hostile local account.
- Social engineering.
- Denial of service from intentionally hostile input to a reference sample.
- Defects in a third-party dependency. Report those to the upstream project.

## Safe Harbor

Security research is authorized when it follows this policy. Do not access data
that is not yours, do not disrupt the service, and allow reasonable time for a
fix before disclosure.
