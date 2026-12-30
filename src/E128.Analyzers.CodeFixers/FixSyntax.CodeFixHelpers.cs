using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

internal static partial class FixSyntax
{
    /// <summary>
    ///     True when the statement sits in a statement list and carries no directive trivia. A
    ///     removal with no trivia would drop an opening directive and leave its closing partner.
    /// </summary>
    internal static bool CanRemoveStatement(StatementSyntax statement)
    {
        return IsInStatementList(statement)
               && !HasDirectiveTrivia(statement.GetLeadingTrivia())
               && !HasDirectiveTrivia(statement.GetTrailingTrivia());
    }

    /// <summary>
    ///     Removes the statement and its trivia. Returns the document unchanged when the root is missing.
    /// </summary>
    internal static async Task<Document> RemoveStatementAsync(
        Document document,
        StatementSyntax statement,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var newRoot = root.RemoveNode(statement, SyntaxRemoveOptions.KeepUnbalancedDirectives);

        return newRoot is null ? document : document.WithSyntaxRoot(newRoot);
    }

    /// <summary>
    ///     True for a receiver that a fix can repeat without a side effect: a name, a member access,
    ///     <c lang="csharp">this</c>, or <c lang="csharp">base</c>.
    /// </summary>
    internal static bool IsSimpleReceiver(ExpressionSyntax receiver)
    {
        return receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax or ThisExpressionSyntax or BaseExpressionSyntax;
    }

    /// <summary>
    ///     Removes a trailing <c lang="csharp">Attribute</c> from an attribute type name.
    /// </summary>
    internal static string TrimAttributeSuffix(string name)
    {
        const string attributeSuffix = "Attribute";
        return name.EndsWith(attributeSuffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - attributeSuffix.Length)
            : name;
    }

    /// <summary>
    ///     Returns the node in which a new local name must be unique: the enclosing member, or the
    ///     compilation unit for a top-level statement. A local in a nested block conflicts with a
    ///     parameter or a local of any enclosing scope, even one declared later.
    /// </summary>
    internal static SyntaxNode LocalNameScope(SyntaxNode node)
    {
        var scope = node;
        foreach (var ancestor in node.AncestorsAndSelf())
        {
            if (ancestor is MemberDeclarationSyntax and not GlobalStatementSyntax)
            {
                return ancestor;
            }

            scope = ancestor;
        }

        return scope;
    }

    /// <summary>
    ///     Returns the base name when no identifier token under the scope uses it, otherwise the base
    ///     name with the first free numeric suffix from 2. The check reads only the scope node. For a
    ///     new local, pass <see cref="LocalNameScope" /> so that a parameter or an enclosing local
    ///     cannot collide with it.
    /// </summary>
    internal static string UniqueName(SyntaxNode scope, string baseName)
    {
        var taken = new HashSet<string>(
            scope.DescendantTokens()
                .Where(static token => token.IsKind(SyntaxKind.IdentifierToken))
                .Select(static token => token.ValueText),
            StringComparer.Ordinal);

        var name = baseName;
        if (!taken.Contains(name))
        {
            return name;
        }

        var suffix = 2;
        do
        {
            name = baseName + suffix.ToString(CultureInfo.InvariantCulture);
            suffix++;
        }
        while (taken.Contains(name));

        return name;
    }

    /// <summary>
    ///     Formats a numeric cap as a C# literal with underscore digit separators, for example 1_048_576.
    /// </summary>
    internal static string FormatCap(int capacity)
    {
        return capacity.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '_');
    }

    private static bool HasDirectiveTrivia(SyntaxTriviaList trivia)
    {
        foreach (var item in trivia)
        {
            if (item.IsDirective)
            {
                return true;
            }
        }

        return false;
    }
}
