# Analyzer Candidates: Batch 2 Skips

*Updated: 2026-12-09T18:01:36Z*

The 2026-12-06 batch resolved five shapes without a new analyzer. Each decision
names the owner and the evidence. The main declined list lives in
[skipped-decisions.md](skipped-decisions.md).

## Sonar S6585 Rejects a Culture-Invariant ISO-8601 Format

**Pattern**: a custom `DateTime` format literal that renders a culture-invariant
ISO-8601 stamp.

**Why skipped**: S6585 already owns the shape. The `s` standard specifier with a
literal `Z` produces the same text, so the workaround is better than a
suppression.

**Evidence**: the build-time-hotspots read on 2026-11-26 found the workaround in
place and correct.

**Source**: `session friction`, 2026-11-26.

## CA1508 and E128221 Reject the Obvious Union Read

**Pattern**: a positive `is` pattern, a switch arm, or a cast over an exhaustive
union.

**Why skipped**: CA1508 is an SDK rule with no per-shape exemption. The `is not`
guard reads sound code and needs no suppression. No E128 rule can change the SDK
rule.

**Evidence**: watch-dedupe-and-tooling-hygiene on 2026-12-05.

**Source**: `session friction`, 2026-12-05.

## TextRemovalRule Threshold Is Not a Required Parameter

**Pattern**: a consumer repository `TextRemovalRule` constructed without an explicit
`MaxTextLength`.

**Why skipped as an analyzer**: the type is local to the consumer repository, so a package rule
would match a name that no other consumer uses. The source fix makes the
parameter required and states the threshold at every call site.

**Evidence**: 17 files changed in the consumer repository on 2026-12-06. The Harvest build and
90 sanitizer tests pass.

**Source**: `text-audit-ablation sweep`, 2026-12-04.

## Unparenthesized Await Replaces a Receiver

**Pattern**: a code fix builds `SyntaxFactory.AwaitExpression` and substitutes
it for a member-access receiver without parentheses.

**Why skipped as a package rule**: the parent exists only in the run-time tree.
The repository helper `FixSyntax.WrapAwaitReceiver` owns the shape, and
`AwaitExpressionConstructionTests` fails on a construction outside it.

**Evidence**: four fixers route through the helper on 2026-12-06.

**Source**: `session fix`, 2026-12-01.

## DI-Registered Type Has a Non-Public Constructor

**Pattern**: a concrete type registered in the container with only a non-public
constructor.

**Why skipped as an analyzer**: an analyzer cannot see the registration list.
`DependencyInjectionTests` builds the real registration with `ValidateOnBuild`
and `ValidateScopes`, so a type the container cannot construct fails the test.

**Evidence**: `tests/Architecture.Tests/DependencyInjectionTests.cs` on
2026-12-06.

**Source**: `text-audit-ablation sweep`, 2026-12-04.
