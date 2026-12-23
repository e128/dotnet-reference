# Code Fixer Decisions: Shared Helpers
*Updated: 2026-12-01T00:45:42Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## DiRegistrationFix
- Builds type names with ToMinimalDisplayString. That form qualifies a name only when it is out of scope, escapes keyword identifiers, and matches the text in the action title.

## FixSyntax
- FixSyntax.InsertFieldAsFirstMember leaves the first member's leading trivia on that member, so a doc comment stays attached to it. It drops the line breaks at the start of that trivia and writes exactly one blank line. It reuses the line break of the member, so a CRLF file stays CRLF.
- FixSyntax.InsertFieldAsFirstMember clears the trailing trivia of the new field. A field built from `SyntaxFactory` tokens carries elastic trivia, and the formatter would rewrite the blank line around it.
- FixSyntax.GetRootAndSemanticModelAsync returns null when the root or the model is missing. A fixer that needs only one of them, or treats the model as optional, keeps its own fetch.
- FixSyntax.CanRemoveStatement declines a statement with directive trivia. FixSyntax.RemoveStatementAsync removes the statement with all its trivia, so it would drop an opening `#if` and keep the closing `#endif`.
- FileStreamUseAsyncCodeFixProvider.NeedsParentheses stays separate from FixSyntax.ParenthesizeIfNeeded. It is a precedence test for the left operand of `|`. ParenthesizeIfNeeded is a primary-expression list for a receiver.

## UsingDirectives
- Moves a file header onto the new directive. A licence comment is leading trivia of the first node. As a result, it stays at the top whether it sat on a using or on the first member.

Related: [Decision Records](summary.md) explains how to use this page.
