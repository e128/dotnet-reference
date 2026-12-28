# Lode Map
*Updated: 2026-12-28T17:10:20Z*

## Generated Docs

- `docs/`: multi-audience wiki (markdown, Mermaid) built by `/repo-map-wiki`. Entry point: `docs/index.md`. Presentation layer only. This lode remains authoritative.
- `site/out/`: generated GitHub Pages documentation site for E128.Analyzers. Build with `scripts/site.sh build`. See [github-pages.md](infrastructure/github-pages.md).

## Root Files

- [summary.md](summary.md): One-paragraph project snapshot
- [terminology.md](terminology.md): Domain vocabulary
- [practices.md](practices.md): Coding practices and AI preferences
- [rob-pikes-rules.md](rob-pikes-rules.md): Rob Pike's 5 Rules of Programming
- [dependency-policy.md](dependency-policy.md): NuGet dependency selection criteria

## coding-standards/

- [solid.md](coding-standards/solid.md): SOLID principles applied to C#
- [smalltalk-patterns.md](coding-standards/smalltalk-patterns.md): Smalltalk design patterns for C#

## decisions/

- [summary.md](decisions/summary.md): Rationale moved out of source comments, page index, and how to add an entry
- [analyzer-reliability.md](decisions/analyzer-reliability.md): Reliability rule detection limits and Roslyn behavior
- [analyzer-reliability-batch-2.md](decisions/analyzer-reliability-batch-2.md): 2026-12-06 reliability rule decisions
- [analyzer-reliability-hotpath.md](decisions/analyzer-reliability-hotpath.md): 2026-12-20 reliability hotpath rule decisions
- [analyzer-cross-tree.md](decisions/analyzer-cross-tree.md): Cross-tree declaration reads, E128269, and E128033 report location fallback
- [analyzer-security.md](decisions/analyzer-security.md): Security, unsafe, and file-system rule decisions
- [analyzer-performance.md](decisions/analyzer-performance.md): Performance rule gates and rewrite safety
- [analyzer-testing.md](decisions/analyzer-testing.md): Test-code rule heuristics
- [analyzer-design.md](decisions/analyzer-design.md): Design and maintainability rule shapes
- [analyzer-style.md](decisions/analyzer-style.md): Style rule decisions
- [analyzer-package-adoption.md](decisions/analyzer-package-adoption.md): Eight adopted third-party packages and the local E128 analyzer projects, with licenses and dispositions
- [analyzer-package-ports.md](decisions/analyzer-package-ports.md): Ported rules, source licenses, divergences, and the threading package decision
- [analyzer-helpers.md](decisions/analyzer-helpers.md): Shared analyzer helpers and union types
- [analyzer-severity.md](decisions/analyzer-severity.md): The rules that default to Error, and the reason for each
- [code-fixers-design.md](decisions/code-fixers-design.md): Design code fix providers
- [code-fixers-reliability.md](decisions/code-fixers-reliability.md): Reliability code fix providers
- [code-fixers-performance.md](decisions/code-fixers-performance.md): Performance code fix providers
- [code-fixers-style.md](decisions/code-fixers-style.md): Style code fix providers
- [code-fixers-security.md](decisions/code-fixers-security.md): Security code fix providers and declined security fixes
- [code-fixers-other.md](decisions/code-fixers-other.md): Testing, unsafe, and file-system fixes
- [code-fixers-helpers.md](decisions/code-fixers-helpers.md): Shared fixer syntax helpers
- [public-api-baseline.md](decisions/public-api-baseline.md): Public API baselines in three assemblies, with RS0016 and RS0017 at error
- [reference.md](decisions/reference.md): Reference CLI, core, and web app decisions
- [licensing.md](decisions/licensing.md): Split license scope for analyzer projects and package under MIT, rest under MITNC-1.0

## dotnet/

- [build-performance.md](dotnet/build-performance.md): Build timing, analyzer cost, and the --fast path
- [project-structure.md](dotnet/project-structure.md): .NET 11 solution format, CPM, build props/targets, global.json
- [net11-upgrade.md](dotnet/net11-upgrade.md): .NET 11 rules for two SDK bands, conditional TFM list, analyzer reach, unions, closed hierarchies, runtime async
- [testing.md](dotnet/testing.md): MTP, xUnit v3, test authoring, and test-script contracts
- [csharp-conventions.md](dotnet/csharp-conventions.md): C# idioms, async contracts, and reuse searches
- [code-coverage.md](dotnet/code-coverage.md): In-process MTP coverage, Cobertura reports, area mapping, and the CI floors
- [test-patterns.md](dotnet/test-patterns.md): Test family patterns (A-D), fake conventions, naming rules
- [architecture-testing.md](dotnet/architecture-testing.md): ArchUnitNET structural invariant tests (layers, naming, sealed, project boundaries, inventory)
- [analyzers.md](dotnet/analyzers.md): Deny-by-default strategy, analyzer packages, suppression policy
- [release-tracking.md](dotnet/release-tracking.md): AnalyzerReleases.Shipped/Unshipped.md format, RS2000-RS2008 rules, release workflow
- [performance.md](dotnet/performance.md): Runtime knobs, profiling ladder, safe C# hot-path tips
- [aspnet-core-performance.md](dotnet/aspnet-core-performance.md): Web request path, Zstandard compression decision, request logging
- [benchmarks.md](dotnet/benchmarks.md): BenchmarkDotNet project, gate job, baseline, and profile findings
- [unsafe-code.md](dotnet/unsafe-code.md): No-unsafe-code policy, E128 rule coverage map, known gaps
- [implicit-state-machine-rule.md](dotnet/implicit-state-machine-rule.md): E128218 contract, detector families, scope, and noise budget
- [implicit-state-machine-rule-design.md](dotnet/implicit-state-machine-rule-design.md): Field rules, evidence, registration sketch, and test coverage
- [implicit-state-machine-rule-examples.md](dotnet/implicit-state-machine-rule-examples.md): Positive snippets with the expected report
- [implicit-state-machine-rule-examples-negative.md](dotnet/implicit-state-machine-rule-examples-negative.md): Negative snippets that stay silent

### dotnet/analyzer-candidates/

- [index.md](dotnet/analyzer-candidates/index.md): Analyzer candidate queue for active and deferred work
- [catalog.md](dotnet/analyzer-candidates/catalog.md): Settled rules and the shipped release table
- [reviewed-sources.md](dotnet/analyzer-candidates/reviewed-sources.md): Authoritative ledger of normalized source URLs for analyzer candidate research
- [catalog-history.md](dotnet/analyzer-candidates/catalog-history.md): Release, sweep, and narrowing notes that the catalog outgrew
- [catalog-id-maps.md](dotnet/analyzer-candidates/catalog-id-maps.md): ID ranges and rejected-shape table that the catalog outgrew
- [skipped-decisions.md](dotnet/analyzer-candidates/skipped-decisions.md): Current declined shapes with reason and evidence
- [skipped-decisions-2026-12-23.md](dotnet/analyzer-candidates/skipped-decisions-2026-12-23.md): 2026-12-23 capture-ledger triage outcomes and installed owners
- [skipped-decisions-batch-2.md](dotnet/analyzer-candidates/skipped-decisions-batch-2.md): 2026-12-06 batch skips and their owners
- [skipped-decisions-2026-12-18.md](dotnet/analyzer-candidates/skipped-decisions-2026-12-18.md): 2026-12-18 declines for E128049 and E128093
- [skipped-decisions-2026-11.md](dotnet/analyzer-candidates/skipped-decisions-2026-11.md): November 2026 declines for E128252 and two sweep shapes
- [web-research-decisions.md](dotnet/analyzer-candidates/web-research-decisions.md): Web research declines
- [telemetry-hotpath-perf-fixes-2026-12-20.md](dotnet/analyzer-candidates/telemetry-hotpath-perf-fixes-2026-12-20.md): 2026-12-20 telemetry hot-path perf candidates 1 to 6, with code fix sketches and evidence
- [telemetry-hotpath-hardening-fixes-2026-12-20.md](dotnet/analyzer-candidates/telemetry-hotpath-hardening-fixes-2026-12-20.md): 2026-12-20 telemetry hot-path hardening candidates 7 to 10, 12, 13, and 14
- [telemetry-hotpath-friction-fixes-2026-12-20.md](dotnet/analyzer-candidates/telemetry-hotpath-friction-fixes-2026-12-20.md): 2026-12-20 telemetry hot-path analyzer friction candidate 11
- [rule-details-batch-2.md](dotnet/analyzers/rule-details-batch-2.md): 2026-12-06 batch rule shapes
- [declined-packages.md](dotnet/analyzer-candidates/declined-packages.md): Declined and deferred analyzer packages with reason and evidence
- [pooling-sweep-2026-12-02.md](dotnet/analyzer-candidates/pooling-sweep-2026-12-02.md): Pool, stack, and span review with E128270 and E128271 shipped
- [capture-ledger.md](dotnet/analyzer-candidates/capture-ledger.md): Corrections captured before a score, with repeat counts
- [guidance-reads.md](dotnet/analyzer-candidates/guidance-reads.md): Each read of the two guidance documents, the document-only rows, and the unshipped idea
- [net11-conversion-sweep.md](dotnet/analyzer-candidates/net11-conversion-sweep.md): Open .NET 11 conversion shapes with call-site evidence
- [slopwatch-sweep.md](dotnet/analyzer-candidates/slopwatch-sweep.md): 2026-11-18 slopwatch read, with one open and two Tier 2 shapes
- [external-sweep.md](dotnet/analyzer-candidates/external-sweep.md): Closed 2026-11-05 external rule-set sweep, which leaves no candidate open
- [performance-sweep.md](dotnet/analyzer-candidates/performance-sweep.md): Closed twenty-practice performance sweep that shipped E128203 to E128217, with probe evidence
- [async-sweep.md](dotnet/analyzer-candidates/async-sweep.md): Closed async fire-and-forget sweep, every shape already owned
- [unsafe-sweep.md](dotnet/analyzer-candidates/unsafe-sweep.md): 2026-11-25 unsafe practices read, whose two shapes ship as E128260 and E128261
- [consumer-review-sweep.md](dotnet/analyzer-candidates/consumer-review-sweep.md): 2026-11-27 consumer read, whose three shapes ship as E128256 to E128258, plus the E128033 fix
- [consumer-harvest-2026-12-05.md](dotnet/analyzer-candidates/consumer-harvest-2026-12-05.md): 2026-12-05 consumer read, whose five shapes ship as E128273, E128274, and three widenings
- [vulnerability-sweep-2026-11-27.md](dotnet/analyzer-candidates/vulnerability-sweep-2026-11-27.md): 2026-11-27 security checklist read, whose shapes ship as E128263, E128292, and E128293
- [dotnetarium-sweep-2026-12-06.md](dotnet/analyzer-candidates/dotnetarium-sweep-2026-12-06.md): 2026-12-06 Dotnetarium 2.x read, whose four shapes ship as E128294 to E128296 and one E128165 widening
- [meridian-zeroalloc-port-review-2026-12-10.md](dotnet/analyzer-candidates/meridian-zeroalloc-port-review-2026-12-10.md): 2026-12-10 Meridian 0.8.0 and ZeroAlloc 1.13.2 read, with twenty open port candidates and the owned-shape map
- [redos-sweep-2026-11-27.md](dotnet/analyzer-candidates/redos-sweep-2026-11-27.md): 2026-11-27 ReDoS read, whose five rules ship as E128264 to E128268 and whose two widenings ship in E128013 and E128014
- [session-fix-prevention.md](dotnet/analyzer-candidates/session-fix-prevention.md): 2026-12-01 session fix read, whose foreign semantic model shape ships as E128269
- [codeanalyzer-harvest-2026-12-16.md](dotnet/analyzer-candidates/codeanalyzer-harvest-2026-12-16.md): 2026-12-16 CodeAnalyzer read, E128379 to E128398, and skipped shapes
- [giorgi-performance-sweep-2026-12-17.md](dotnet/analyzer-candidates/giorgi-performance-sweep-2026-12-17.md): 2026-12-17 DuckDB.NET performance series read, five shipped candidates, ten open ones, and the owned-shape map

### dotnet/analyzers/

- [summary.md](dotnet/analyzers/summary.md): Domain snapshot, reading order, shared invariants
- [shared-helpers.md](dotnet/analyzers/shared-helpers.md): Shared analyzer and code fix helper inventory and contracts
- [rule-local-helpers.md](dotnet/analyzers/rule-local-helpers.md): Helpers that serve one rule and its fix, with the owner rule
- [new-analyzer-checklist.md](dotnet/analyzers/new-analyzer-checklist.md): Pre-flight checks, netstandard2.0 pitfalls, nullable Roslyn API surprises
- [porting-third-party-rules.md](dotnet/analyzers/porting-third-party-rules.md): Clean-room workflow and tooling for porting a third-party rule into E128
- [authoring.md](dotnet/analyzers/authoring.md): Analyzer registration, analysis APIs, code fixes, and test snippets
- [configuration.md](dotnet/analyzers/configuration.md): Option surfaces, key naming, severity keys, MSBuild properties, additional files
- [symbol-lookups.md](dotnet/analyzers/symbol-lookups.md): Documentation comment IDs, accessibility, interface implementation, data and control flow, scoped registration
- [testing.md](dotnet/analyzers/testing.md): Markup forms, code fix assertions, option injection, Roslyn version alignment
- [test-harness.md](dotnet/analyzers/test-harness.md): Test runners, reference sets, and regression checks
- [redundant-rules.md](dotnet/analyzers/redundant-rules.md): E128 rules that overlap a third-party analyzer
- [disabled-rules.md](dotnet/analyzers/disabled-rules.md): ConfigureAwait policy and every rule that stays below error, with the reason
- [code-fix-patterns.md](dotnet/analyzers/code-fix-patterns.md): Code fix structure: decision list, code-aware library, AddUsing, span widening, tables, registration
- [code-fix-output.md](dotnet/analyzers/code-fix-output.md): Text the fix writes and keeps: literals, formatter, inserted members, trivia, rewrite shape guards
- [code-fix-techniques.md](dotnet/analyzers/code-fix-techniques.md): Fix-all providers, DocumentEditor, speculative bind, error-count guard, generator, attribute update
- [code-fix-failure-modes.md](dotnet/analyzers/code-fix-failure-modes.md): Defect classes found in shipped fixers and the pre-registration checklist
- [performance.md](dotnet/analyzers/performance.md): Analyzer hot-path rules: bind late, resolve types once, scan each scope once
- [package-layout.md](dotnet/analyzers/package-layout.md): three assemblies, NuGet analyzer layout, per-Roslyn folders, build metadata
- [pooled-buffer-rules.md](dotnet/analyzers/pooled-buffer-rules.md): E128109 stackalloc limits, E128110 pooled buffer zeroing, E128111 use after Return
- [fips-rules.md](dotnet/analyzers/fips-rules.md): FIPS rule map, policy values, shared symbol and constant helpers
- [rule-details.md](dotnet/analyzers/rule-details.md): Per-rule detection shape, exclusions, and code-fix behavior for the E128 rules
- [rule-details-performance.md](dotnet/analyzers/rule-details-performance.md): Detection shape for performance rules E128203 to E128210
- [rule-details-performance-tier2.md](dotnet/analyzers/rule-details-performance-tier2.md): Detection shape for performance rules E128211 to E128217
- [rule-details-performance-equality.md](dotnet/analyzers/rule-details-performance-equality.md): Detection shape for the struct-key equality rule E128253
- [rule-details-performance-aspnet.md](dotnet/analyzers/rule-details-performance-aspnet.md): Detection shape for ASP.NET Core performance rules E128229 to E128231
- [rule-details-performance-spans.md](dotnet/analyzers/rule-details-performance-spans.md): Detection shape for element-wise span loop rule E128255
- [rule-details-reliability.md](dotnet/analyzers/rule-details-reliability.md): Detection shape for the reliability rules
- [rule-details-reliability-concurrency.md](dotnet/analyzers/rule-details-reliability-concurrency.md): Detection shape for the async and concurrent reliability rules
- [rule-details-reliability-resources.md](dotnet/analyzers/rule-details-reliability-resources.md): Detection shape for the resource lifetime and shared state rules
- [rule-details-reliability-json.md](dotnet/analyzers/rule-details-reliability-json.md): Detection shape for the JSON reliability rules
- [rule-details-security.md](dotnet/analyzers/rule-details-security.md): Detection shape for the security rules
- [rule-details-union.md](dotnet/analyzers/rule-details-union.md): Detection shape for the union rule family E128219 to E128221
- [rule-details-conversion.md](dotnet/analyzers/rule-details-conversion.md): Detection shape for the .NET 11 conversion rules E128223 to E128226
- [rule-details-roadmap.md](dotnet/analyzers/rule-details-roadmap.md): Detection shape for the roadmap rules E128232 to E128237
- [rule-details-candidates-batch.md](dotnet/analyzers/rule-details-candidates-batch.md): Detection shape for the 2026-11-27 batch E128256 to E128263 and the E128033 fix
- [rule-details-package-ports.md](dotnet/analyzers/rule-details-package-ports.md): Detection shapes for the ported rules E128275 to E128345
- [rule-details-package-ports-parity.md](dotnet/analyzers/rule-details-package-ports-parity.md): Parity records for each port family
- [rule-details-port-batch.md](dotnet/analyzers/rule-details-port-batch.md): Detection shapes for the port batch E128346 to E128364
- [rule-details-meridian-zeroalloc.md](dotnet/analyzers/rule-details-meridian-zeroalloc.md): Detection shapes for the Meridian and ZeroAlloc ports E128327 to E128345
- [rule-details-threading-ports.md](dotnet/analyzers/rule-details-threading-ports.md): Parity records and divergences for the VSTHRD ports E128299 to E128325
- [rule-details-package-alignment.md](dotnet/analyzers/rule-details-package-alignment.md): E128326 package train membership, condition grouping, fix, and limits
- [rule-details-harvest-2026-12-15.md](dotnet/analyzers/rule-details-harvest-2026-12-15.md): Detection shapes for E128366 to E128378, the E128156 and E128269 widenings, and batch lessons
- [rule-details-harvest-2026-12-16.md](dotnet/analyzers/rule-details-harvest-2026-12-16.md): Detection shapes for E128379 to E128398, shared helpers, and batch lessons
- [rule-details-performance-hot-path.md](dotnet/analyzers/rule-details-performance-hot-path.md): Detection shapes for hot-path performance rules E128399 to E128411
- [rule-details-performance-list-loops.md](dotnet/analyzers/rule-details-performance-list-loops.md): Detection shapes for list and reduction loop rules E128084, E128135, and E128207
- [rule-details-web-sweep-2026-12-19.md](dotnet/analyzers/rule-details-web-sweep-2026-12-19.md): Detection shapes for E128415 to E128420, the 2026-12-19 web sweep rules
- [rule-details-hotpath-candidates-2026-12-20.md](dotnet/analyzers/rule-details-hotpath-candidates-2026-12-20.md): Detection shapes for E128421, E128422, and the E128368 widening
- [rule-details-hotpath-candidates-2026-12-21.md](dotnet/analyzers/rule-details-hotpath-candidates-2026-12-21.md): Detection shapes for E128423 to E128427
- [rule-details-app-performance-2026-12-28.md](dotnet/analyzers/rule-details-app-performance-2026-12-28.md): Detection shapes for E128458 to E128460, the reference app performance rules

## dotnet-reference/

- [dep-map.md](dotnet-reference/dep-map.md): NuGet deps, container runtime images, SDK pins + project structure for the production projects and the benchmark project

## infrastructure/

- [claude-code-maintenance.md](infrastructure/claude-code-maintenance.md): Harness maintenance: Claude Code, Codex, and opencode capability map, discovery rules, rule ownership
- [codex-harness.md](infrastructure/codex-harness.md): Codex project trust, configuration, hooks, permissions, skills, agents, and launcher
- [dogfood-analyzers.md](infrastructure/dogfood-analyzers.md): Staged analyzer package, the opt-in build switch, the local stage, and the CI baseline gate
- [instruction-file-maintenance.md](infrastructure/instruction-file-maintenance.md): AGENTS.md and CLAUDE.md as a memory of failures: the six maintenance passes and the stop condition
- [agent-eval-seeds.md](infrastructure/agent-eval-seeds.md): Seed cases and the contract for the judgment eval harness (P6-3)
- [branch-protection-runbook.md](infrastructure/branch-protection-runbook.md): Maintainer steps for the main ruleset, the pull request CI trigger, Renovate auto-merge, and image digest pins
- [integrity-guard.md](infrastructure/integrity-guard.md): Deleted-test, protected-path, severity, workflow, and deny-rule guard and where it runs
- [opencode-guardrails.md](infrastructure/opencode-guardrails.md): opencode v2 plugin hook mapping for Claude Code guardrails, permission and shell hook contracts
- [roslynk-mcp.md](infrastructure/roslynk-mcp.md): Local Roslynk MCP server: tool manifest, harness config, skill and agent wiring, verification
- [code-generation-quality.md](infrastructure/code-generation-quality.md): Mechanisms that drive better AI code generation, ranked by impact, plus the review-to-rule loop
- [podman.md](infrastructure/podman.md): Podman build commands, Dockerfile structure, smoke test patterns
- [nuget-trusted-publishing.md](infrastructure/nuget-trusted-publishing.md): OIDC publishing to nuget.org from GitHub Actions, Roslyn analyzer packaging
- [github-pages.md](infrastructure/github-pages.md): Generated consumer docs site: sources, scripts, payload pin, contract checks, Pages deploy
- [agent-patterns.md](infrastructure/agent-patterns.md): Shared agent patterns: plan convention, budget exhaustion, reflection loop
- [agent-workflow-scripts.md](infrastructure/agent-workflow-scripts.md): Commit log, affected-test selector, and PR body builder contracts
- [agent-worktree-builds.md](infrastructure/agent-worktree-builds.md): The nested-worktree .globalconfig collision and how a delegated build avoids it
- [scaffolding-heuristics.md](infrastructure/scaffolding-heuristics.md): Simplification-agent heuristic definitions (H1-H6)
- [scoring-rubric.md](infrastructure/scoring-rubric.md): Shared four-dimension scoring rubric for strategic analysis agents
- [secret-scanning.md](infrastructure/secret-scanning.md): gitleaks scan in precommit.sh and the CI lint job
- [commit-identity-policy.md](infrastructure/commit-identity-policy.md): approved author and committer identities and the identity gate
- [script-performance.md](infrastructure/script-performance.md): Bash performance rules: fork avoidance, the subshell trap, the version floor, byte-diff and shellcheck verification
- [shell-authoring.md](infrastructure/shell-authoring.md): Tool prerequisites and shell-authoring checks
- [shipping.md](infrastructure/shipping.md): Shipping-script branch guards, verification order, and unpushed commits
- [performance-gate.md](infrastructure/performance-gate.md): Analyzer package baseline gate, weekly workflow, and thresholds
- [tdd-regression-tracking.md](infrastructure/tdd-regression-tracking.md): Test provenance registry, TRX failure attribution, and the regression ledger
- [tdd-regression-commands.md](infrastructure/tdd-regression-commands.md): tdd-track.sh commands (register, analyze, close, report) and the LLM workflow
- [tooling-home.md](infrastructure/tooling-home.md): A C# file-based app first, a shell script for a shim or a text pipeline, native AOT on publish, never Rust or Go
- [wait-loop.md](infrastructure/wait-loop.md): Wait modes in loop.sh, process self-exclusion, and the sleep-poll hook
- [package-version-alignment.md](infrastructure/package-version-alignment.md): Directory.Packages.props version drift, family and band rules, the fix contract, and the audit evidence
