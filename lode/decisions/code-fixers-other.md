# Code Fixer Decisions: Testing and Security
*Updated: 2026-12-14T03:39:01Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## FileSystemPathCodeFixProvider
- Offers a parameter fix only for an ambiguous name-pattern diagnostic. A use-site parameter diagnostic depends on the parameter being a string, and changing the type would break the method body.

## InsecureRandomInCryptoContextCodeFixProvider
- Binds the replacement before registering it. A shadowing RandomNumberGenerator type, or a missing GetInt32 overload, then means no fix instead of code that does not compile.
- Checks that the plain name does not bind to a shadowing source type. The emitted replacement resolves only after the using directive lands.
- Probes the global-qualified form for API verification. That binding ignores the missing using directive.
- Binds the type name alone. Binding the whole invocation yields the method symbol, never the type.
- Requires a non-empty range. Next(max) accepts 0, and GetInt32(0) throws.

## ProcessStartInfoArgumentCodeFixProvider
- Rewrites only an assignment inside an object initializer. The statement form `psi.Arguments = value;` has no equivalent member-initializer rewrite.

## LowValueTestCodeFixProvider
- Anchors on the test method. The rule reports the method name. As a result, a diagnostic on any other node, or on a method without an xUnit attribute, registers no action.
- Cleans the blank line left by a deletion. A non-trailing deletion trims the next member's leading trivia. A trailing deletion trims the closing brace trivia. Both keep indentation and leave the trivia alone when it holds a comment or a directive.
- Removes the method with `SyntaxRemoveOptions.KeepUnbalancedDirectives`. A method inside an `#if` block keeps the opening and closing directive paired. The fix test parses with `DEBUG` defined, so the guarded method exists in the syntax tree.
- Uses LowValueTestFixAllProvider instead of the batch fixer. The batch fixer computes each deletion from the original document and merges the results. Two adjacent deletions edit the same blank line, so the merge drops one deletion.
- Applies fix-all deletions one at a time in descending span order. Each deletion sees the document the previous one produced, so every span stays valid.

## LowValueTestFixAllProvider
- Deletes every method that carries a reported diagnostic and an xUnit attribute.
- Falls back to the closing brace trim when the removed method was the last member, because no next member exists.
- Checks the method name before it deletes. A stale span then registers no deletion instead of removing an unrelated member.

## MissingTraitCategoryCodeFixProvider
- Copies only the indentation from the method's leading trivia. That trivia also holds the doc comment, and copying all of it would duplicate the comment.

## SwallowedAssertionCodeFixProvider
- Offers the unwrap only when the catch body holds no statements and no comment trivia. A body or a comment records a policy choice, and the fix must not delete it.
- Unwraps the whole try when the reported clause is the only catch clause and no finally clause follows. With another catch clause or a finally, the fix drops only the reported clause and keeps the rest.
- Unwraps a multi-statement try only inside a block or a switch section. A try in an embedded statement position can hold one hoisted statement, so the fix unwraps a single-statement try anywhere and declines the rest.
- Skips the alternative remedy of a `throw;` catch body. The unwrap and the rethrow answer the same policy question, and a second equivalence key would double the fix-all surface for one decision.
- Merges two unwraps through the batch fixer. Two reported empty clauses on one try are a known limit. Each single fix drops its own clause, and a merged fix-all can leave a try with no catch.

## TempDirCleanupCodeFixProvider
- Adds an interface member only when the type does not declare it. A second method with the same signature is CS0111.
- Keeps the formatter annotation on the inserted members. A fix must not reformat members the caller already wrote.

## TestCodeCommentCodeFixProvider
- Looks for the comment in the leading and then the trailing trivia list. A comment on its own line sits in the leading list, and one after code on the same line sits in the trailing list.

## FixedBufferFieldCodeFixProvider
- Offers the fix only for a field that nothing reads or writes. A fixed buffer is pointer-like, and any use of it may stop compiling.
- Nests the buffer struct in the containing type. The name only has to be unique there, and the struct takes the field's accessibility.

## SkipInitCodeFixProvider
- Spells out the type argument for a `var` declaration. `var x = default;` does not compile, which is CS0815.

## UnsafeUnalignedNonBlittableCodeFixProvider
- Requires a ref, in, or out argument. ReadUnaligned takes a byref.

## Declined fixes: unsafe rules

Each rule below needs author intent, a native-lifetime proof, or a public
signature change. A mechanical rewrite would be unsafe or wrong.

- E128125: The replacement needs the caller's pinned scope, which the fix cannot place.
- E128126: The remedy removes the write, which changes behavior.
- E128127: The safe replacement needs a null check or a different type.
- E128128: The delegate lifetime depends on the native call scope.
- E128129: The safe copy depends on the type layout and the ownership rules.
- E128136: The fix changes a public signature from a pointer and length to a span.
- E128137: The replacement API depends on the supported public surface.
- E128138: The replacement source depends on the intent of the emitted IL.
- E128200: A field, a parameter, or a return type carries a public signature, so the replacement delegate type changes that signature. The fix therefore covers a local only. It accepts a local when every reference is a direct invocation, because that local never escapes to native code. The escape check is what separates the safe case from the E128128 unrooted-delegate hazard.
- E128254: The remedy needs an explicit setter or a different initialization path.
- E128261: The safe access needs the field order and the layout contract.

## Declined fixes: testing rules

Each rule below needs the test author's intent. A mechanical rewrite would
remove a signal without adding the missing one.

- E128104: The replacement operand comes from the test intent.
- E128105: The skip guard depends on whether the resolver is available.
- E128168: The work-item reference is caller text that the fix cannot invent.
- E128171: The real assertions are the test author's work.

Related: [Decision Records](summary.md) explains how to use this page.
