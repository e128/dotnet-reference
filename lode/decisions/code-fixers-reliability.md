# Code Fixer Decisions: Reliability
*Updated: 2026-12-04T19:38:14Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## ArrayPoolSqliteParameterSizeCodeFixProvider
- Keeps a second copy of the call only when the statement reads the parameter elsewhere. A statement that only performs the call moves it into the declaration.
- Declines an ambiguous name. Two declarators of one name can sit in different scopes, and a reassigned buffer can hold a different length at the call.
- Registers only when the reported call sits in a statement inside a block. The fix turns one statement into two, and a braceless `if`, loop, or `using` body holds no statement list, so the gate runs before registration.

## AsyncSiblingCodeFixHelper
- Accepts only an ordinary enclosing method. PromoteContainingMethod understands MethodDeclarationSyntax alone, and promoting a local function, constructor, or lambda would put an await outside an async body.

## CollectionMutationInEnumerationCodeFixProvider
- Adds System.Linq only when the collection lacks an instance ToArray. List<T> and the other mutable collections declare their own.

## ConcreteTypeDiDependencyCodeFixProvider
- Rewrites only a bare registration statement. A fluent chain carries more registrations after the matched call.

## ConcurrencyLimitCodeFixProvider
- Searches the reported span for the literal zero. The diagnostic can cover a whole creation or invocation, or a literal on the right of an assignment.

## CrossTreeSemanticModelCodeFixProvider
- Registers a fix only for the foreach shape with exactly one model expression in scope. The analyzer decides this and passes the model expression and loop variable as diagnostic properties.
- An index, First, or FirstOrDefault reference has no loop to continue. The right early exit differs by method, so no fix is offered.
- The guard turns a throw into a skipped reference. No path that already ran changes behavior.

## DiskRoundtripCodeFixProvider
- Converts only a matching kind, or a text and bytes pair. Any other pair would put a value of the wrong type at the read site.
- Declines an unknown kind pair instead of falling back to a direct replacement.
- Declines a replacement equal to the read expression, so the fix never offers a no-op.

## DisposableSingletonFactoryCodeFixProvider
- Keeps a two-type-argument registration that passes a factory argument. A factory that builds from an argument produces something the container cannot reproduce.

## FileInfoToctouCodeFixProvider
- Rewrites a statement whose rewrite returns default. In a value-returning method any other statement would leave the try block, lose the local, and leave the catch with nothing to return.

## FinallyBlockCleanupCodeFixProvider
- Declines a local declaration and a yield statement. A declared local would leave the try block, and a yield inside a try with a catch clause does not compile.

## GeneratedRegexCompiledCodeFixProvider
- Drops the parentheses around a lone remaining option. A remaining OR-chain keeps them.

## GeneratedRegexNestedCodeFixProvider
- Removes the outer quantifier when the body is a single atom. When removal would lose the empty match, as in `(a+)*`, it makes the group non-capturing instead so the language stays the same.
- Keeps the outer quantifier when the body needs at least one character and the outer quantifier is a star. `(a+)*` loses the empty match, while `(a*)*` and `(a+)+` lose nothing.
- Steps back over a lazy marker when it looks for the inner quantifier. The marker belongs to the inner atom.
- Turns `(a+)*` into `(?:a+)*`. The language keeps the empty match and the group stops capturing per iteration, and an already non-capturing group returns unchanged.

## GeneratedRegexOverlappingCodeFixProvider
- Repeats the analyzer scan so the rewrite targets the element that the diagnostic reports. A required `\s+` collapses to `\s`, and an optional `\s*` goes away with its whole token.

## GeneratedRegexTimeoutCodeFixProvider
- Declines an attribute that already uses a named argument. A positional argument cannot follow a named one.

## ImmutableArrayDefaultCodeFixProvider
- Skips a struct instance field. Older language versions do not allow an initializer on a struct instance field.

## No-op reliability fix providers
- `ConstructorNewDiRegisteredCodeFixProvider`, `JsonDocumentLifetimeCodeFixProvider`, and `UnboundedTaskWhenAllCodeFixProvider` register no action on purpose.
- Each remedy changes control flow or a method signature, so no mechanical rewrite is safe.
- The registration keeps the diagnostic ID available for suppression.

## OptionsBindInitCodeFixProvider
- Falls back to the token parent when FindNode returns a child. FindNode returns the accessor directly only when the diagnostic span covers the whole accessor.

## PooledBufferZeroingCodeFixProvider
- Declines a Return outside a finally block. The zeroing call clears the buffer on every exit path only when it shares the finally that holds the Return.

## RegexLiteralFix
- Passes quoted text to the one-argument SyntaxFactory.Literal overload. That overload builds a token from text. As a result, it needs the quotes and the escapes.

## TaskCompletionSourceOptionsCodeFixProvider
- Declines a call with a named argument. A named argument moves the options value out of the position the fix expects.
- Replaces the enum in the first argument. That argument binds to the object state parameter, and appending would leave the enum as the state.

## TaskFromResultSyncIoCodeFixProvider
- Compares the bound type against the per-compilation symbol. A user type that shares the metadata name is then not a match.
- Binds the wrapper semantically, so a user `Task.FromResult` is left alone.
- Unwraps only a call that is the returned value. Any other call may feed a Task-typed variable or a continuation, where the bare value does not compile.
- Builds an intermediate document after the unwrap, because a rewritten tree needs its own semantic model for the sync-call scan.

## TaskWhenAllCancellationPropagationCodeFixProvider
- Appends the token only to an overload that ends with a CancellationToken. The Playwright calls accept only an options object. As a result, they get no fix.

## TextContentGuardCodeFixProvider
- Extends the outermost enclosing && chain. The guard must sit to the left of the match in the same expression.
- Parenthesizes the guard under a negated match. Without the parentheses the rewrite would negate the guard alone.

## UntimedProcessExitCodeFixProvider
- Fixes only the no-argument WaitForExit call. That form returns void and is always an ExpressionStatement. As a result, the result has one use.
- Fixes only WaitForExitAsync with no argument or CancellationToken.None. Neither carries a caller token, and replacing a parameter-sourced token would be a behavior regression.

## PooledBufferReturnCodeFixProvider

- Wraps every statement after the `Rent` through the end of the block in a
  `try`, and zeroes and returns the buffer in `finally`.
- Gates the `CryptographicOperations.ZeroMemory` call on the consumer
  compilation. The type is absent before netstandard2.1.
- Declines a `goto` that crosses the wrapped region. The jump would skip the
  `finally` or land inside the `try`.

## SemaphoreReleaseCodeFixProvider

- Wraps the statements after the `Wait` or `WaitAsync` call in a `try`, and
  releases the semaphore in `finally`.
- Reads the plain overloads only. A timeout overload holds no permit on the
  false path.
- Declines a `goto` that crosses the wrapped region.

## GcHandleFreeCodeFixProvider

- Wraps the statements after `GCHandle.Alloc` in a `try`, and frees the handle
  in `finally`.
- Declines a `goto` that crosses the wrapped region.

## LazyFieldThreadSafetyCodeFixProvider

- Removes the argument that selects the unsynchronized mode, so the constructor
  uses its thread-safe default. The reported argument is the
  `LazyThreadSafetyMode.None` value or the `isThreadSafe: false` flag.
- Binds the argument by constructor parameter, so a positional and a named
  form both match. The analyzer reports only a constant mode or flag value,
  and the fix removes exactly that argument.
- Supports fix all through the batch provider. Each removed argument is an
  independent edit inside one initializer.

## EventUnsubscribeCodeFixProvider

- Appends the unsubscribe statement to each `Dispose`, `DisposeAsync`, and
  `DisposeAsyncCore` method the subscriber type declares, in one edit. The
  removal is idempotent, so appending to every dispose method is safe even
  when one dispose method calls another.
- Inserts the statement before a trailing `return`, or after the last
  statement otherwise. A statement after the `return` would be unreachable.
- Declines a static dispose method. The unsubscribe reads an instance field,
  so the statement would not compile in a static method.
- Declines a lambda handler. The fix can name only an identifier or a
  `this.` qualified member access.
- Declines a publisher receiver that is not a non-static field of the
  subscriber. The receiver expression must repeat legally inside the dispose
  method.
- Declines a type whose declared dispose methods carry no body. An
  expression-bodied dispose method has no statement list to append to.
- Returns a null fix-all provider. Two subscriptions in one type each replace
  the same dispose method body, and the batch merge cannot combine two
  insertions at one position.

## DeadFieldStoreCodeFixProvider

- Deletes the reported first assignment, and takes its trailing newline
  trivia, so no blank line remains.
- Offers a fix when the right side reads only a literal, a local, a
  parameter, or a field. A getter, an indexer, or a call can carry a side
  effect, so the fix declines any other shape.
- The analyzer clears the tracked writes when the overwriting write reads a
  property or an indexer outside the tracked field. A getter can read the
  field, so the earlier store is not provably dead. A property or element
  access on the tracked field itself is a read of the field, and the read
  handling already removes that tracked write.
- Supports fix all through the batch provider. Each overwrite step reports
  its own diagnostic, and each deletion is an independent statement edit.

## Declined fixes

Each rule below needs a failure branch, a lifetime proof, a control-flow
restructure, or a concurrency contract. E128069 is recorded on the performance
page, because `SortInLoopAnalyzer` owns it under Performance.

- E128078: The replacement selector depends on the page structure.
- E128079: The detector markup is application policy.
- E128089: The fallback behavior on invalid input belongs to the caller.
- E128090: The replacement public API depends on the test intent.
- E128103: The registration target is a composition decision.
- E128111: The remedy moves the use before `Return`, which changes control flow.
- E128154: The service lifetime change is a composition decision.
- E128162: Reordering a read before Dispose is a semantic judgment. The
  analyzer flags members that are legal after dispose, so the fixer cannot
  tell broken code from working code.
- E128170: The response to a short split result is a caller choice.
- E128177: The immutable replacement type is an API decision.
- E128178: The resolved JSON property name is a serialization contract decision.
- E128181: The timeout value is deployment policy.
- E128182: The buffering strategy is a caller choice.
- E128183: Whether to await or otherwise observe the task changes control flow.
- E128186: Moving the await restructures control flow.
- E128188: The exception filter condition is application policy.
- E128192: The remedy copies the buffer, which changes the return contract.
- E128193: The alias-escape proof needs whole-member dataflow. The inserted
  Dispose call is side-effectful, and an IAsyncDisposable field needs an
  awaited form the loop may not allow.
- E128195: The value and the file are deployment data.
- E128196: The freeze point and the option values are caller choices.
- E128197: The calendar arithmetic depends on the intended date rules.
- E128198: The corrected bound depends on the intended length rule.
- E128199: Converting the recursion to iteration changes control flow.
- E128201: Which conditional directives to remove is a caller decision.
- E128221: The rewrite introduces a pattern match, which restructures the
  switch. Near miss: the is-pattern one-token deletion (`result.Value is T x`
  becomes `result is T x`) looks mechanical. Nullable unions block it,
  because the null path changes from a throw to a false branch, and the
  analyzer reports every Value read, so a fixer would fix a subset.
- E128223: The replacement depends on the `Process.RunAndCaptureText` contract.
- E128234: The stream partitioning scheme is a caller choice.
- E128239: The remedy uses the returned count, which changes the read loop.
- E128240: The async restructure changes the signature and the caller contract.
- E128243: The remedy copies or reorders, which changes behavior.
- E128244: Moving the zero guard changes control flow.
- E128245: The guard or throw choice is a caller decision.
- E128246: The corrected flags value is a domain decision.
- E128248: The integer loop bound is a caller choice.
- E128251: The exit condition is application logic.
- E128258: The exception type and the key are caller choices.
- E128260: The lifetime proof needs the ownership model of the caller.
- E128264: The pattern rewrite depends on the intended language.

## Conditional candidates

A later session can promote one of these rules after its gate lands.

- E128190: Needs an async-consumption signal in the analyzer.

Related: [Decision Records](summary.md) explains how to use this page.
