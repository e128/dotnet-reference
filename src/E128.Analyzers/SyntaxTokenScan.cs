using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace E128.Analyzers;

internal static class SyntaxTokenScan
{
    internal static bool ContainsAny(
        Compilation compilation,
        ImmutableArray<string> identifiers,
        CancellationToken cancellationToken)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            foreach (var token in tree.GetRoot(cancellationToken).DescendantTokens())
            {
                if (IsMatch(token, identifiers))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool ContainsPrefix(
        Compilation compilation,
        string prefix,
        CancellationToken cancellationToken)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            foreach (var token in tree.GetRoot(cancellationToken).DescendantTokens())
            {
                if (IsMatchPrefix(token, prefix))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool ContainsSuffix(
        Compilation compilation,
        string suffix,
        CancellationToken cancellationToken)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            foreach (var token in tree.GetRoot(cancellationToken).DescendantTokens())
            {
                if (IsMatchSuffix(token, suffix))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsMatchPrefix(SyntaxToken token, string prefix)
    {
        return token.IsKind(SyntaxKind.IdentifierToken)
               && token.ValueText.StartsWith(prefix, StringComparison.Ordinal);
    }

    private static bool IsMatchSuffix(SyntaxToken token, string suffix)
    {
        return token.IsKind(SyntaxKind.IdentifierToken)
               && token.ValueText.EndsWith(suffix, StringComparison.Ordinal);
    }

    private static bool IsMatch(SyntaxToken token, ImmutableArray<string> identifiers)
    {
        if (!token.IsKind(SyntaxKind.IdentifierToken))
        {
            return false;
        }

        var text = token.ValueText;
        foreach (var identifier in identifiers)
        {
            if (string.Equals(text, identifier, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
