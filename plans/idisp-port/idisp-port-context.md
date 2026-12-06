# IDisposableAnalyzers Port Context

*Created: 2026-12-06T15:56:11Z*

## Package Facts

- Package: IDisposableAnalyzers 4.0.8, MIT.
- Repository: https://github.com/DotNetAnalyzers/IDisposableAnalyzers
- 26 rules. Every rule is enabled by default. IDISP014 is `Info`; the rest are
  `Warning`.
- Pugworks references the package in `src/Directory.Build.props`, so production
  projects load it. Test and benchmark projects do not.
- Pugworks sets `TreatWarningsAsErrors=true`. Its build is green, so every
  finding is suppressed.

## Pugworks Suppressions

| Rule | Sites | Meaning in pugworks |
| ---- | ----: | ------------------- |
| IDISP001 | 10 | The created value is passed to a call that takes ownership. |
| IDISP007 | 7 | The type owns an injected resource and disposes it later. |
| IDISP011 | 4 | A local function captures a using-scoped provider. |
| IDISP004 | 3 | A builder takes ownership of the created processor, or a library owns a process-global instance. |
| IDISP005 | 1 | A bound control owns the returned bitmap. |
| IDISP014 | 1 | One client per cookie jar, cached for its lifetime. |
| IDISP016 | 1 | The use-after-dispose is guarded by the cached-instance check. |
| IDISP017 | 1 | `using` conflicts with IDISP013 and CA2025 around an awaited gate. |

The source stack description lives in the pugworks repository at
`lode/dotnet/analyzers/active-stack.md`. It states that the package owns
disposal-ownership rules that CA2000 and CA2213 do not model.

## Disposition

| Rule | Title | Disposition | Owner or reason |
| ---- | ----- | ----------- | --------------- |
| IDISP001 | Dispose created | Port E128286 | No owner for the local-creation shape. |
| IDISP002 | Dispose member | Skip | CA2213, S3869, S2952. |
| IDISP003 | Dispose previous before re-assigning | Skip | E128193. |
| IDISP004 | Don't ignore created IDisposable | Port E128287 | No owner for a discarded expression-statement creation. |
| IDISP005 | Return type should indicate disposal | Skip | Design heuristic. |
| IDISP006 | Implement IDisposable | Skip | CA1001. |
| IDISP007 | Don't dispose injected | Port E128288 | No owner for a direct parameter dispose. |
| IDISP008 | Don't assign member with injected and created disposables | Skip | Design heuristic with no local evidence. |
| IDISP009 | Add IDisposable interface | Skip | CA1063, S3881. |
| IDISP010 | Call base.Dispose(disposing) | Skip | CA2215, S3881. |
| IDISP011 | Don't return disposed instance | Port E128289 | No owner for a direct return of a using-scoped local. |
| IDISP012 | Property should not return created disposable | Skip | Design heuristic. |
| IDISP013 | Await in using | Port E128290 | No owner for a task returned from a using scope. |
| IDISP014 | Use a single instance of HttpClient | Skip | E128004 covers the creation shape. Info severity. |
| IDISP015 | Member should not return created and cached instance | Skip | Design heuristic. |
| IDISP016 | Don't use disposed instance | Skip | E128162. |
| IDISP017 | Prefer using | Skip | Style preference. |
| IDISP018 | Call SuppressFinalize | Skip | CA1816, S3881. |
| IDISP019 | Call SuppressFinalize | Skip | CA1816, S3881. |
| IDISP020 | Call SuppressFinalize(this) | Skip | CA1816, S3881. |
| IDISP021 | Call this.Dispose(true) | Skip | CA1063, S3881. |
| IDISP022 | Call this.Dispose(false) | Skip | CA1063, S3881. |
| IDISP023 | Don't use reference types in finalizer context | Port E128291 | No owner. |
| IDISP024 | Don't call SuppressFinalize on a sealed type with no finalizer | Skip | CA1816. |
| IDISP025 | Class with no virtual dispose method should be sealed | Skip | E128005, CA1063. |
| IDISP026 | Class with no virtual async dispose method should be sealed | Skip | E128005, CA1063. |

## Narrow Shapes

### E128286: Created disposable is never disposed

Report a local created in the method that is never disposed, never returned,
never passed as an argument, never assigned to a field or property, and never
captured by a lambda or local function. A `using` statement or declaration
clears the report. A dispose call on the local anywhere in the method clears the
report.

### E128287: Created disposable is discarded

Report an expression statement whose top-level expression creates an
`IDisposable`. A creation nested in an argument of another call is excluded,
because the callee may take ownership.

### E128288: Injected disposable is disposed

Report a `Dispose` or `DisposeAsync` call or a `using` statement on a method or
constructor parameter. A field assigned from a parameter is excluded, because
the type may own it.

### E128289: Disposed instance is returned

Report a direct `return` of a local that a `using` statement, a `using`
declaration, or an explicit `Dispose` call disposes before the return. A return
inside a nested lambda or local function is excluded.

### E128290: Task is returned from a using scope

Report a direct `return` of a `Task`, `Task<T>`, `ValueTask`, or
`ValueTask<T>` call from inside a `using` or `await using` scope when the call
receiver is the using-scoped local. An awaited return is excluded.

### E128291: Reference type used in finalizer context

Report a reference-type field, property, or method access in a finalizer, or in
the non-disposing path of `Dispose(bool)`. Value types and P/Invoke methods are
excluded.

## Existing Evidence

- `lode/dotnet/analyzers/redundant-rules.md` records the E128162 and E128193
  probes against IDISP016 and IDISP003.
- `lode/dotnet/analyzer-candidates/skipped-decisions.md` records IDISP001 as the
  owner of the disposable-local-from-a-factory shape. That decision changes
  when the package leaves, so E128286 takes the shape.
- `lode/dotnet/analyzer-candidates/capture-ledger.md` records the IDISP004 false
  positive on a process-global library singleton.
