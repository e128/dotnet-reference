# Code Review

State-machine refactoring, invariant analysis, and a read-only unsafe-code review. Run
these after Integrated Guidance.

## State-Machine Refactoring

Apply the developer request across the repository production code:

> Turn all implicit state machines into explicit state machines so I can understand what
> the code is doing and prevent classes of bugs.

1. **Find candidates.** Inventory production projects and inspect code that manages
   lifecycle state or coordinates transitions. Search state fields, status flags,
   transition methods, and related control flow. Use tests and documentation as evidence. A
   candidate needs evidence of states, transitions, and state-dependent behavior without an
   explicit model. Flags alone do not establish a state machine. Record examined projects,
   excluded generated code, and unexamined areas.
2. **Establish behavior.** For each candidate, trace its states, events, transitions,
   initial and terminal states, side effects, errors, and invariants. Inspect callers,
   persistence, serialization, retries, concurrency, and cancellation when applicable.
   Distinguish documented contracts from observed behavior and unknowns. Do not infer an
   invalid transition or change behavior merely to make the model cleaner.
3. **Refactor safely.** Turn each evidenced implicit machine into an explicit, readable
   state and transition model in its owning module. Keep transition rules together where
   practical. Use the smallest suitable native representation or an existing repository
   mechanism. Do not add a dependency or framework. Create a production source file only
   when the model needs one. Preserve public contracts, persisted formats, observable
   behavior, side effects, ordering, concurrency, and error handling. Do not rewrite
   generated code. Ask before changing a contract or behavior, introducing a dependency, or
   making an ambiguous design decision. When equivalence cannot be established, leave that
   candidate unchanged, record the blocker, and continue independent work.
4. **Test each change.** Before refactoring, add or reuse focused characterization tests for
   observed behavior with the existing test framework. Cover the initial state, relevant
   transitions, invalid or repeated events, and applicable failure and concurrency
   behavior. Run the focused tests before and after the change. When the repository has no
   test framework, defer candidates that need one. Do not install a framework. Preserve
   existing assertions and fixtures. Add a test file only when needed. When the tests or
   required environment cannot establish the relevant behavior, defer that candidate
   instead of claiming equivalence. Follow the Repository Command Contract and ask before
   external services, containers, or credentials. Run the recorded build and test scope
   after the refactors, plus affected tests excluded by the baseline filter. Required check
   failures and timeouts follow the existing stop rules.
5. **Record outcomes.** Keep the `state-machine-review` manifest key. For each candidate,
   record locations, state and transition evidence, refactored or deferred outcome, changed
   files, commands, test results, uncertainties, and follow-up. Mark deferred candidates for
   human review, link them from the report, and record unexamined scope. Mark the step
   `deferred` when candidates or production areas remain unverified. A `passed` result
   describes only the examined scope and verified changes. Do not claim that all machines
   were found or that the refactor prevents bugs. Open no work items. Leave changes
   uncommitted.

## Invariant Analysis

Run this after State-Machine Refactoring. Apply this prompt across production code:

> find all implicit invariants, formally prove them or find counterexamples

1. **Identify candidates.** Inspect production projects, including stateful code, public
   boundaries, data transformations, persistence, and concurrency. Use source, callers,
   tests, and documentation as evidence. State each candidate as a precise predicate with
   its scope, initial conditions, and the operations where it must hold. Record source
   locations and whether the requirement is documented or inferred. Do not present an
   assumption as a contract.
2. **Attempt proof or refutation.** For each candidate, specify the input domain,
   preconditions, environment, and relevant exceptional and concurrent behavior. Attempt a
   formal proof or a counterexample with existing local tools and evidence. A formal proof
   needs explicit assumptions and a checkable derivation. Check the derivation with an
   existing proof checker or a qualified independent reviewer. Do not count your own
   recheck as independent. Record the proof artifact, verification method, and result.
   Otherwise mark the proof unverified. When proving a model, identify its abstraction and
   establish its correspondence with the implementation before claiming an implementation
   proof. Label an unverified correspondence as a model-only result. Passing tests, bounded
   searches, and informal reasoning are evidence, not an unbounded proof. Record bounds and
   unsupported language or runtime features.
3. **Validate counterexamples.** Record a concrete reachable input or event sequence,
   initial state, expected predicate, actual result, and conditions. Reproduce it with a
   safe local test or executable example when the documented test scope permits. Run an
   experimental reproduction separately from required build and test checks. An expected
   counterexample is not a failed setup check. Separate a model-only trace from a
   reproduced implementation counterexample. A counterexample to an inferred predicate is
   not necessarily a product bug. Identify independent contract evidence before classifying
   it as one.
4. **Respect boundaries.** Keep proofs, models, and reproduction artifacts in the results
   scratchpad. Do not change repository code or tests in this step. Run any reproduction
   that writes files in a disposable copy under the scratchpad. Use installed tools only.
   Ask before installing a verifier or accessing external services, containers, credentials,
   or other resources outside the command contract. Do not send source or private data to a
   remote verifier without explicit approval. When a proof, counterexample, verification, or
   necessary tool is unavailable, mark that candidate unresolved and record why. Do not
   weaken assumptions merely to claim a proof.
5. **Report evidence.** Record `invariant-analysis` in the manifest. For each candidate,
   include the predicate, source, contract evidence, assumptions, examined domain, result,
   evidence paths, tool and version, and limitations. Distinguish checked proofs, model-only
   proofs, reproduced implementation counterexamples, model-only counterexamples, and
   unresolved candidates. Include known product bugs in the Product Bug Summary under its
   evidence rules. Link unresolved candidates and counterexamples from human-review
   actions. Record examined and unexamined scope. Do not claim that all invariants were
   found. Mark the step `deferred` when candidates or production areas remain unverified. A
   `passed` status applies only to the examined scope and supported conclusions. When later
   setup edits affect evidence or assumptions, revalidate the affected findings against the
   final tree or mark them `deferred`. Continue unrelated setup when analysis is deferred.
   Required check failures and timeouts follow the existing stop rules.

## Unsafe Code Review

Run this review after Invariant Analysis. This is a read-only, targeted review of the
current codebase against Microsoft unsafe-code best practices. Do not edit code, run tests,
or attempt minimal reproductions or fixes. This review does not authorize a broader product
audit.

Invoke the following prompt:

```text
Inspect the current codebase for issues listed in https://raw.githubusercontent.com/dotnet/docs/refs/heads/main/docs/standard/unsafe-code/best-practices.md

Do not attempt to make minimal reproductions or fixes. Focus on identifying potential safety and code quality issues.
Report two groups: 1) correctness issues, 2) anti-patterns
```

Review source files for applicable unsafe-code practices. Record the inspected scope,
unexamined areas, and any unavailable reference content. Do not treat absence of findings as
proof that code is safe. Record each potential finding in
`steps.unsafe-code-review.findings` with its category (`correctness` or `anti-pattern`),
`file:line`, concise concern, applicable guidance, and rationale. Mark every finding
`human_review_required: true` and `human_review_status: "pending"`. Do not resolve findings
or wait for human review before continuing. Keep these advisory findings separate from the
Product Bug Summary unless they independently meet its evidence requirements. When the
reference cannot be read, mark the step `deferred`, record why, and continue.
