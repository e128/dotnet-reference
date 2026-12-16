# Guidance Template

Source text for the Integrated Guidance step. Integrate missing requirements into the
target active instruction file. Adapt paths and commands to the target.

## Instruction Placement

Put a rule in the build when a tool can check it. Put a rule in the instruction file only
when no tool can check it, or the model needs it before it chooses an implementation. When
the build enforces warnings and code style, state that the build is also the linter. State
what to do instead of only what to avoid. Keep one good example of each convention in the
code. Separate old code that agents must not copy from old code that they may change. Do not
add instructions that make a headless agent stop and ask.

## Behavior Verification

Do not rely on a green build or passing unit tests to prove that a change works. Use a
repository script that builds, runs the tests, starts the app, and calls the changed
behavior over its real interface. Call an API endpoint over HTTP, for example. Read the
agent final summary too, and check its claims with the script.

## Design Challenge

Apply these questions before you settle a design, and again in review.

- Reduce the problem to its irreducible constraints and rebuild it from zero.
- Ask what a principal architect would immediately rewrite before starting.
- Design the single test that breaks this design on day one.
- Ask which higher-level abstraction would make this problem disappear.

## State Machines

Make state machines explicit so their states and transitions are clear. When you find an
implicit state machine, refactor it to an explicit model when you can preserve and verify
its behavior. Otherwise report the candidate and its blocker. Ask before changing public
contracts or observable behavior.

## Module Design

Make each module deep: a simple interface hiding a lot of behavior. If deleting a module
would only push its complexity back onto its callers, it earns its place. If nothing would
be lost, merge it away. Put each concept in the one module that owns it, and pull special
cases, ordering rules, validation, and derived values inside, so callers never have to know
them. Shrink the interface until there is one obvious way to call it: drop any parameter,
flag, or option that the module can work out itself, that every caller passes the same way,
or that nobody reads. Then move every caller to the new shape and delete the old path
completely.

Favor reusable internal classes and methods over duplication when reuse keeps ownership and
behavior clear. Avoid abstractions without a present need.

## Dangerous Operations

Never weaken a gate without approval. A weaker gate can hide failures. Reference Cleanup
preauthorizes only narrow, evidence-backed runtime exceptions for ReferenceTrimmer. Fix
other findings, or ask for approval and record the exception.

## Reference Cleanup

Keep ReferenceTrimmer installed and enabled, with experimental symbol analysis. Preserve
XML documentation settings. With documentation generation off, symbol mode misses
references used only in `cref` attributes. Inspect runtime, reflection, plugin, build, and
test use before removing a reported reference. Remove only high-confidence project-local
unconditional items. Ask before shared, imported, conditional, central-pin, or published
package-contract changes. Verify affected builds, tests, and documented runtime checks, and
restore exact removals that break them.

For a proven runtime dependency, you can add a narrow item-level ReferenceTrimmer
exception: package `TreatAsUsed="true"`, project `NoWarn="RT0002"`, or assembly
`NoWarn="RT0001"`. Preserve existing metadata, record evidence and authorization, and ask
about uncertain cases. Add no blanket suppression. Preserve test source and expectations
during reference cleanup.

## Analyzer Fixes

Keep SDK analyzer policy enabled. Set version-matched Meziantou `Usage`, `Performance`, and
`Security` rules to errors, including disabled-by-default rules, except ConfigureAwait
diagnostics. Keep those diagnostics disabled, including `CA2007`, `MA0004`, and `xUnit1030`.
After an authorized Meziantou version change, refresh the version-matched rule inventory
and verify effective per-ID settings. Preserve other analyzer policies and ask before
changing explicit overrides or adding suppressions outside the preauthorized
ReferenceTrimmer runtime exceptions and ConfigureAwait exclusions.

Fix production findings first with behavior-preserving corrections. Exclude tests and
generated code from bulk fixes. Leave existing tests unchanged unless a compile or analyzer
error requires a minimal correction, and record why. Preserve assertions, expected values,
cases, and fixtures. Ask before changing public contracts or observable behavior. Verify the
build and actual test execution.

## Pull Request Evidence

Include these results under Tests and Tooling in each pull request description. Use the
repository documented commands and report the revision and test scope.

- **Analyzers:** For analyzer, configuration, reference cleanup, or analyzer-fix changes,
  report the relevant package versions and policies. Include reference dispositions,
  runtime evidence, conflicts, authorized exceptions, fixes, necessary test edits, and
  build and test results.
- **Architecture tests:** Report passed and total counts. Describe changes to production
  projects, `ProjectReference` edges, baselines, rules, and exclusions, with the reason for
  each. Compare the evaluated graph with the captured baseline when project or reference
  files change, because frozen tests alone do not discover every graph change.
- **Pipeline images:** Identify each pipeline validation result, changed hosted-image
  labels, required compatibility fixes, and pre-build cleanup paths. Prefer compatible
  `ubuntu-26.04`, fall back to `ubuntu-24.04`, and do not retain `ubuntu-22.04`. Separate
  local validation from hosted run results and unresolved template dependencies.

When a check did not run, write "not run" and the reason. Never present stale evidence as
current.

These requirements add no hosted gate and do not authorize pull request creation or
baseline replacement.
