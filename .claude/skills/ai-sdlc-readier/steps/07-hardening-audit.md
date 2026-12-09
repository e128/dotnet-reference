# Hardening Audit

Run this after Code Review and before Environment. The audit studies the whole codebase
and ranks the gaps that let an agent introduce mistakes. It is read-only by default. It
writes recommendations, plans, and a roadmap, never production source.

When the target defines a hardening auditor agent, such as
`.claude/agents/hardening-auditor.md`, invoke that agent with the prompt below. Otherwise
apply the prompt directly yourself. In both cases verify each recommendation against the
code before you record it.

Apply this prompt:

> Study this entire codebase and determine how we can make it harder for AI agents to
> introduce mistakes.
>
> 1. Codebase architecture
>
> Look for unclear module boundaries, weak type systems, duplicate implementations and
> legacy code that agents could mistake for the correct way to implement something.
>
> 2. Static analysis
>
> Find opportunities to enforce architectural rules, dependency boundaries and coding
> conventions through automated checks.
>
> 3. Testing
>
> Identify behaviors that lack coverage, tests that give false confidence and areas that
> would benefit from integration, property-based, differential or mutation testing.
>
> 4. Formal verification
>
> Identify critical logic that could benefit from model checking, mathematical proofs or
> explicit contracts. Research tools like TLA+, Lean and Z3 where applicable.
>
> 5. Runtime correctness
>
> Find assumptions we could enforce through assertions, invariants, deterministic
> simulation and runtime verification. Review how we detect failures in production.
>
> 6. Feedback loops
>
> Audit CI, build reproducibility, sandboxing and test execution times. Find ways to
> shorten the time between an agent making a mistake and discovering it.
>
> 7. Agent instructions
>
> Review our rules, skills and prompts. Determine which instructions could be enforced
> programmatically and which genuinely require model judgment. Design evals for the
> latter.
>
> 8. Historical failures
>
> Study previous bugs, regressions and failed implementations. Determine which of the
> above techniques could have prevented them.
>
> For every recommendation:
>
> > Reference the relevant files
> > Explain the problem it solves
> > Recommend specific tools or techniques
> > Estimate implementation effort
> > Define how to verify the improvement
>
> Finish with a prioritized implementation roadmap based on reliability, token efficiency
> and engineering effort.

## Rules

- Read source, history, rules, skills, prompts, CI configuration, and tests. Do not edit
  production source, tests, rules, or pipeline files in this step.
- Write the audit and any plans to the results scratchpad. Put a plan the developer will
  keep under `plans/` only when the developer asks for one.
- Use installed tools only. Research a tool, such as TLA+, Lean, or Z3, from its public
  documentation. Ask before you install a tool, run a model checker, or access an external
  service.
- Cite `file:line` for every recommendation. Reject a recommendation you cannot tie to
  code or history evidence.
- Estimate effort in relative size and named work, not in hours or days.
- Define a verification step for each recommendation that a later run can run or inspect.
- Rank the roadmap by reliability first, then token efficiency, then engineering effort.

## Record

Record this step as `hardening` under `steps.hardening`. Include the examined and
unexamined areas of each of the eight areas, each recommendation with its evidence,
problem, technique, effort, and verification, and the prioritized roadmap.

Use status `passed` only when the audit covered the stated scope. Use `deferred` when one
or more areas remain unexamined, and name them. Add the roadmap and each high-impact
recommendation to the report Human Review Actions. Open no work items. Do not change source
to satisfy a recommendation in this step.
