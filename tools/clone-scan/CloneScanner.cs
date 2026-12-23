using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CloneScan;

/// <summary>
///     Finds method bodies that repeat under a rename. A body keeps its token stream, except that a
///     name the body declares (a parameter, a local, a lambda parameter, a pattern variable) becomes
///     a numbered placeholder. A copied helper with new names, a new method name, or a new access
///     modifier keeps its hash. A body that calls different members or holds different literals
///     does not.
/// </summary>
internal static class CloneScanner
{
    /// <summary>
    ///     A body below this token count is too small to call a clone. A one-line forwarder repeats
    ///     on purpose.
    /// </summary>
    internal const int MinimumTokens = 40;

    internal static IEnumerable<CloneMember> Scan(string displayPath, string text, CancellationToken cancellationToken)
    {
        var root = CSharpSyntaxTree.ParseText(text, cancellationToken: cancellationToken).GetRoot(cancellationToken);
        foreach (var node in root.DescendantNodes())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Body(node) is not { } body
                || Name(node) is not { } name
                || Normalize(node, body) is not { } normalized)
            {
                continue;
            }

            var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            yield return new CloneMember(
                Hash(normalized),
                displayPath + ":" + line.ToString(CultureInfo.InvariantCulture) + " " + name);
        }
    }

    private static SyntaxNode? Body(SyntaxNode node)
    {
        return node switch
        {
            BaseMethodDeclarationSyntax method => (SyntaxNode?)method.Body ?? method.ExpressionBody,
            LocalFunctionStatementSyntax local => (SyntaxNode?)local.Body ?? local.ExpressionBody,
            AccessorDeclarationSyntax accessor => (SyntaxNode?)accessor.Body ?? accessor.ExpressionBody,
            _ => null
        };
    }

    private static string? Name(SyntaxNode node)
    {
        return node switch
        {
            MethodDeclarationSyntax method => method.Identifier.ValueText,
            ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
            LocalFunctionStatementSyntax local => local.Identifier.ValueText,
            AccessorDeclarationSyntax accessor => accessor.Keyword.ValueText,
            BaseMethodDeclarationSyntax => "operator",
            _ => null
        };
    }

    /// <summary>
    ///     Returns the normalized token stream of the body, or null when the body is below
    ///     <see cref="MinimumTokens" />.
    /// </summary>
    private static string? Normalize(SyntaxNode member, SyntaxNode body)
    {
        var placeholders = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var declared in DeclaredNames(member))
        {
            _ = placeholders.TryAdd(declared, "$" + placeholders.Count.ToString(CultureInfo.InvariantCulture));
        }

        var builder = new StringBuilder(body.Span.Length);
        var count = 0;
        foreach (var token in body.DescendantTokens())
        {
            count++;
            var text = token.IsKind(SyntaxKind.IdentifierToken)
                       && placeholders.TryGetValue(token.ValueText, out var placeholder)
                ? placeholder
                : token.Text;
            _ = builder.Append(text).Append(' ');
        }

        return count >= MinimumTokens ? builder.ToString() : null;
    }

    private static IEnumerable<string> DeclaredNames(SyntaxNode member)
    {
        foreach (var node in member.DescendantNodes())
        {
            var identifier = node switch
            {
                ParameterSyntax parameter => parameter.Identifier,
                VariableDeclaratorSyntax variable => variable.Identifier,
                SingleVariableDesignationSyntax designation => designation.Identifier,
                ForEachStatementSyntax forEach => forEach.Identifier,
                CatchDeclarationSyntax catchDeclaration => catchDeclaration.Identifier,
                LocalFunctionStatementSyntax local => local.Identifier,
                _ => default
            };

            if (identifier.IsKind(SyntaxKind.IdentifierToken))
            {
                yield return identifier.ValueText;
            }
        }
    }

    private static string Hash(string normalized)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexStringLower(bytes);
    }
}
