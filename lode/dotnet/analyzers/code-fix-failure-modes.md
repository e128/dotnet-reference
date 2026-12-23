# Code Fix Failure Modes
*Updated: 2026-12-23T00:28:21Z*

Each failure mode below came from a real fixer defect in this repository.
Read this page before you write or change a code fix provider. Every rule
carries a test obligation.

## Registered No-Op Actions

An action that registers must change the document. A gate that runs inside the
action and returns the same document registers a visible fix that does nothing.
A developer selects the fix, sees no change, and loses trust in every fix in
the package.

The linear lookup fixer checked the receiver and the loop inside its apply
method. A qualified receiver such as `this.items.Contains(item)` passed
registration and then returned the unchanged document.

Rule: run every precondition before `RegisterCodeFix`. Pass the resolved nodes
into the action. Inside the action, return the document unchanged only when the
syntax root is null.

Test: one no-fix test per precondition, including a qualified receiver and a
braceless loop.

## All-or-Nothing Declines

A fix that guards a collection must decline the whole diagnostic when one
member fails a guard. Returning the members collected so far applies a partial
fix. The partial fix compiles, so a compile check does not catch it.

The decompression bound fixer collects MemoryStream writes and returns the
writes collected so far when one count is not a nameable expression. The fix
bounded one write and left another unbounded.

Rule: a decline inside a collection loop returns no action for the whole
diagnostic, never a prefix of the collection.

Test: pair a usable member with an unusable member and assert no fix.

## Statement List Positions

`InsertNodesBefore`, `InsertNodesAfter`, `ReplaceNode`, and `RemoveNode` on a
statement need a parent that holds a statement list. `BlockSyntax` and
`SwitchSectionSyntax` are lists. A braceless `if`, `for`, `while`, `using`, or
lock body is not a list, and the insert throws.

The HTTP body bound fixer inserted a statement before the innermost statement.
A read in a braceless `if` body made the insert target a non-list parent.
`RemoveNode` on the same shape throws `ArgumentNullException`. The weak TLS,
chain verification, and certificate bypass fixers each removed a statement
without a list check. The comparer set fixer removed a braceless fill loop and
threw the same exception. The decompression bound fixer inserted two statements
after a write that was the body of a braceless `if`, and the insert threw.

A fix that removes the only catch of a try must also check the result. The
swallowed assertion fixer removed the only `catch` from a braceless try and
left a `try` block with no handler, which does not compile. A multi-statement
try under a braceless body cannot be unwrapped either.

Rule: test the target with `FixSyntax.IsInStatementList`, or insert into the
enclosing list, or add braces as part of the fix.

`FixerStatementEditTests` enforces the rule. A fixer file that calls a raw
remove or insert needs a `FixSyntax` guard or a reviewed allowlist row with a
reason. A call to `FixSyntax.RemoveStatementAsync` needs
`FixSyntax.CanRemoveStatement`, and a private `RemoveStatementAsync` copy fails.
`StatementListMetamorphicTests` places each removal fixer's accept case in a
braceless `if`, `else`, `while`, and `foreach` body and in an `#if` region, and
expects no fix.

Test: one braceless body shape asserts no fix, or asserts the braced rewrite. A
loop under a braceless body counts as one of these shapes.

A `SyntaxList` edit creates new node instances. When a fix edits the same list
twice, an original node might no longer identify an item in the new list.
`StringBuilderMoveChunksCodeFixProvider` replaces the declaration in the original
list, then removes the clear statement at its saved index.

A statement inside a conditional directive carries the directive in its trivia.
The weak TLS, chain verification, and certificate bypass fixers removed such a
statement with `KeepNoTrivia`, which dropped the `#if` line and left the
`#endif`, and the result reported CS1028.

Rule: decline a removed statement that carries directive trivia, or remove with
`KeepUnbalancedDirectives`.

Test: one no-fix test where the statement sits between `#if` and `#endif`.

## Await Insertion Sites

An inserted `await` is legal only where the language allows one. A `lock` body,
a query expression, a `catch` filter, and an unsafe context each reject it.

The sync-call-in-async-context fixer checked only that the enclosing function
was async, so a call inside `lock` became `await` inside the lock (CS1996).

Rule: gate every await-inserting fixer with `FixSyntax.CanAwaitAt`, or
`FixSyntax.IsAwaitBlockedAt` when the fix promotes a sync method to async.
`CanAwaitAt` holds the async-function check and the blocked-site check.

`scripts/internal/fixer-await-guard.sh` enforces the rule. It fails a fixer
that calls `FixSyntax.Await` with no guard reference. The shared wrapper
`AsyncSiblingCodeFixHelper.HasFixableEnclosingMethod` counts as a guard, and the
check verifies that it still reaches `IsAwaitBlockedAt`. The architecture test
`AwaitExpressionConstructionTests` owns the single construction point, so no
fixer builds an await outside `FixSyntax.Await`.

Test: one no-fix test per rejected site: lock, query, catch filter, unsafe. A
statement-only invocation cannot sit in a query or a catch filter, so those
sites need no test there.

## Lifted Locals

Unwrapping a `try` moves its locals into the parent scope. Two lifted
declarations of one name, or a lift that shadows a sibling, do not compile.

The swallowed assertion fixer lifted `var r` from each of two sibling tries and
emitted a duplicate (CS0128). Pattern, `out var`, and deconstruction variables
lift the same way.

Rule: check every lifted name against the target scope and the sibling
statements, then decline on a collision.

Test: two sibling tries that declare the same local, plus a `out var` variant.

## Generated Type Display

A symbol displayed with `ToMinimalDisplayString` keeps its nullable annotation,
so an annotated parameter prints as `SynchronizationContext?`. A `?.` member
access on that text does not compile.

The joinable task context fixer emitted `SynchronizationContext?.Current`.

Rule: print with `NullableAnnotation.NotAnnotated` before building member
access text.

Test: a `#nullable enable` stub whose parameter is annotated.

## Instance and Static State

Generated code must match the member that receives it. A statement that reads
an instance field does not compile in a static method. A statement that reads a
static field is legal in an instance method, so the reverse case is silent but
still wrong when the instance and static values differ.

The event unsubscribe fixer appended `_publisher.Event -= Handler;` to every
method named `Dispose`, including a static overload.

Rule: filter candidate members by static-ness and by the receiver that the
generated statement reads.

Test: a type with both an instance overload and a static overload.

## Helper Direction

An unwrap helper states its direction. Parentheses wrap an expression, so an
unwrap reads `ParenthesizedExpressionSyntax.Expression`. A walk that reads
`.Parent` leaves the expression and climbs the tree.

The sort hoist fixer unwrapped by reading `.Parent`, so the helper never
returned the inner expression.

Rule: name the direction and keep it. A helper that climbs the tree says
`WalkToParent`, not `Unwrap`.

Test: call the helper with a doubly parenthesized expression, or cover the
fixer branch that calls it.

## Dropped Source Text

A replacement node replaces the whole reported node, so any child the fix does not
re-emit is lost. An object initializer hangs off the creation it initializes. A
factory call is an invocation and cannot carry an initializer.

The crypto factory fixer replaced `new RSACng { KeySize = 3072 }` with
`RSA.Create()` and dropped the key size.

Rule: when the replacement changes the node kind, check every child of the
reported node against the replacement text. Decline when a child has no place in
the new shape.

Test: one case per child kind the rewrite cannot carry.

## Report and Repair Parity

An analyzer remark and a fixer remark must agree on the reported set. Either
the analyzer reports only the shapes the fix repairs, or both remarks state
which shapes stay unrepairable. Drift between the two is a documentation
defect that later hides a real one.

Rule: after a fixer change, read the analyzer remarks, the fixer remarks, and
the decision page. Change all three in one edit.

Test: one test per accepted shape and one per declined shape.

## Removed Exhaustiveness

A fix that changes the pattern set of a switch can remove the arm that made the
switch exhaustive. The compiler then reports a missing case, and the fixer's
own output fails the build gate that prompted the fix.

The union discard arm fixer replaced `_ => body` with `null => body` and
stopped. A switch that relied on the discard to cover an unhandled case type
reported CS8509 after the fix.

Rule: when a fix alters the arm or case list of a switch over a union, a closed
hierarchy, or an enum, add the cases the switch does not handle before you
apply the new terminator. Decline when the case list is unavailable.

Test: one fix case where the switch omits a case type, and one no-fix case
where the case list cannot be resolved.

The defect escaped the test suite because `CSharpCodeFixTest` fails on
compiler errors and allows compiler warnings. `CS8509` is a warning, so the
test passed while the fixed code failed a consumer build that sets
`TreatWarningsAsErrors`. A fix whose output can warn needs one assertion over
the fixed text or a compile check with warnings promoted.

## Pre-Registration Checklist

Before you register a fix action, answer these questions:

- Does every accept branch have a fix test, and every decline branch a no-fix
  test?
- Does a mixed collection shape assert no fix?
- Does every insertion target sit in a statement list?
- Does the replacement re-emit every child of the reported node?
- Does the generated statement match the instance or static context of every
  method that receives it?
- Does every helper navigate in the direction its name states?
- Do the analyzer remarks, the fixer remarks, and the decision page name the
  same accepted and declined set?
- Does `scripts/check.sh` pass after the final edit?

## Related

- [code-fix-patterns.md](code-fix-patterns.md): edit patterns and fix-all rules
- [code-fix-output.md](code-fix-output.md): emitted text rules
- [code-fix-techniques.md](code-fix-techniques.md): DocumentEditor and speculative bind
- [../../decisions/summary.md](../../decisions/summary.md): where the per-fixer rationale lives
