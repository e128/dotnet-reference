# Rule Detail Notes: Union and Hierarchy Rules
*Updated: 2026-12-07T19:56:30Z*

Detection shape for the union rule family E128219 to E128221. The complete
rule table lives in `src/E128.Analyzers/README.md`. The union language surface
and its compiler behavior live in [net11-upgrade.md](../net11-upgrade.md).

The rules read the typed `UnionDeclarationSyntax` node. That node sits behind
`RSEXPERIMENTAL006` at the pinned Roslyn band. Both component projects take the
suppression through `<NoWarn>` in their csproj files, and the maintainer
approved it for this family.

### Shared union detection

`UnionTypes.IsUnion` accepts a type that either declares itself through
`UnionDeclarationSyntax`, or carries the compiler-synthesized interface. The
interface check matches the name `IUnion` and the namespace chain
`System.Runtime.CompilerServices` by string. `GetTypeByMetadataName` returns
null for the synthesized interface, so no metadata lookup exists. The interface
check covers a binary union and a hand-written type that marks itself the same
way.

### E128219: Memberless abstract base is a closed hierarchy

Two-pass compilation-start and compilation-end analysis, the same shape as the
sealed-by-default rule E128005.

- Candidates: abstract classes, internal accessibility, every declaring
  syntax reference is a `TypeDeclarationSyntax` with no members, and no
  positional record parameter list. A positional record synthesizes members
  from its parameter list.
- Derivations: the base type of every named type, collected at symbol level.
- Report: compilation end, when at least one source type derives from the base.
- Gate: an assembly that carries `InternalsVisibleTo` registers nothing. A
  friend assembly can derive from an internal base, so the hierarchy is open.
- The rule skips a base that already carries the `closed` modifier. The
  `closed` modifier alone implies abstract (`CS0144` on `new`), so a closed
  base is already the target shape.
- Code fix: replaces the `abstract` modifier token with the `closed` keyword
  token and keeps both trivia. The diagnostic carries
  `WellKnownDiagnosticTags.CompilationEnd`. The code fix test therefore sets
  `CodeFixTestBehaviors.SkipLocalDiagnosticCheck` and
  `NumberOfFixAllIterations = 1`.

### E128220: Union switch ends in a discard arm

Registers on `SwitchExpression` and `SwitchStatement`. The governing type is
the unwrapped receiver type, confirmed by `UnionTypes.IsUnion`.

- Catch-all shapes: `DiscardPatternSyntax` and `VarPatternSyntax`. Only an
  unguarded arm closes the switch: a `when`-guarded discard or `var` arm
  proves nothing, so the rule reports it and the switch stays open. The rule
  reports the last catch-all arm, unless a `null` constant pattern arm exists
  anywhere in the switch. A `null` arm names the empty case, so the switch
  keeps the missing-case warning.
- Under the union case-name syntax, `_` in a statement `case` label parses as
  a case-type identifier, not a discard. The statement catch-all that
  compiles is `case var _:`. The expression arm `_` is a discard.
- Code fix: adds one arm per case type the switch does not handle, then
  replaces the discard pattern with a `null` constant pattern. Each added arm
  copies the discard arm's expression. A union
  case list comes from `ITypeSymbol.UnionCaseTypes` through reflection, because
  the fixer assembly compiles against 5.9 and the rule runs only on 5.12. A
  closed hierarchy lists the direct descendants declared in the compilation. A
  descendant that is not closed is a case type, and only a closed descendant
  gives way to its own descendants. The fix declines when the case list is
  unavailable, when a closed base or a descendant is generic, or when the list
  is empty.
- Coverage: an unguarded type pattern, declaration pattern, or constant type
  name covers its case type and every derived type. A guarded arm and a
  constant value such as `Greeting.Hello` cover nothing, so the fix adds the
  case type after them. The fixer reads `or` and parenthesized patterns. It
  declines for `and`, `not`, property, recursive, relational, list, and `var`
  patterns in any arm. A nested switch uses only the arms of the switch that
  holds the discard. An added arm copies only the whitespace before the
  discard arm, so comments and directives stay on the `null` arm. A
  `var` arm binds a value, so the fixer skips it. A guarded arm also gets no
  fix, because `null when cond =>` is not exhaustive. The fixed state still
  carries the diagnostic, and the fix test passes it through
  `FixedState.ExpectedDiagnostics`.
- The fix title names the SS019 conflict, because a union switch must not carry
  the default label that SS019 asks for.

### E128221: Union value read outside a pattern match

Registers on `SimpleMemberAccessExpression` and `CastExpression`.

- A member access named `Value` whose receiver is a union. The accessed
  member resolves to an `IPropertySymbol` on the containing type of the
  union, because a dictionary or a task carries a `Value`-shaped member too.
- A cast whose operand is a union and whose target type differs from the
  operand type.
- No code fix. Converting a read or a cast into a pattern changes control flow.
- A compiler-declared union exposes no `TryGetValue` member and no `HasValue`
  property. Probed on net11.0 at `LangVersion` `latest` and `preview`, with
  Roslyn 5.12.0. `Value` and a case pattern are the whole member surface, so
  the rule text names the pattern only.

### Test fixtures

The union source needs three settings in the test harness, because the
net10.0 reference assemblies predate the union runtime:

1. `LanguageVersion.Preview` on the parse options
2. A suppression for `RSEXPERIMENTAL006` on the compilation options
3. The `UnionTestRuntime.StubSource` file, which declares the
   `UnionAttribute`, the `IsClosedTypeAttribute`, and the `IUnion` interface
   that the compiler binds the synthesized shapes to

`case _` on a union governing type in a switch statement does not compile
(`CS0103`). Use `case var _:` for a statement fixture.
