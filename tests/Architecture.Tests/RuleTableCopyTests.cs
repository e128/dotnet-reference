using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     A rule and its fixer read one name table. A private table invites a copy: the fixer or a
///     sibling analyzer copies it, one copy changes, and the analyzer reports a call its fixer
///     declines. Make the table <see langword="internal" /> and reference it instead of copying it.
/// </summary>
public sealed class RuleTableCopyTests
{
    private const int MinimumEntries = 3;

    [Fact]
    [Trait("Category", "CI")]
    public void NoTwoStaticReadonlyStringTablesHoldTheSameSet()
    {
        var tables = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var source in SourceSyntax.Parse("E128.Analyzers", TestContext.Current.CancellationToken))
        {
            foreach (var (name, key) in StringTables(source.Root))
            {
                ref var owners = ref CollectionsMarshal.GetValueRefOrAddDefault(tables, key, out _);
                owners ??= [];
                owners.Add(source.DisplayName + ": " + name);
            }
        }

        var copies = tables.Values
            .Where(static owners => owners.Count > 1)
            .Select(static owners => string.Join(" = ", owners))
            .ToArray();

        Assert.True(copies.Length is 0, "Copied rule tables:" + Environment.NewLine + string.Join(Environment.NewLine, copies));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void StringTables_KeysASeededCopyTheSameWay()
    {
        var root = CSharpSyntaxTree.ParseText(
            """
            class A { private static readonly string[] Names = ["b", "a", "c"]; }
            class B { internal static readonly HashSet<string> Copy = new(StringComparer.Ordinal) { "a", "c", "b" }; }
            class C { private static readonly string[] Short = ["a", "b"]; }
            class D { private readonly string[] Instance = ["a", "b", "c"]; }
            """,
            cancellationToken: TestContext.Current.CancellationToken).GetRoot(TestContext.Current.CancellationToken);

        var keys = StringTables(root).ToArray();

        Assert.Equal(2, keys.Length);
        Assert.Equal(keys[0].Key, keys[1].Key);
    }

    private static IEnumerable<(string Name, string Key)> StringTables(SyntaxNode root)
    {
        foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
        {
            if (!IsStaticReadonly(field.Modifiers))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                if (TableKey(variable.Initializer?.Value) is { } key)
                {
                    yield return (variable.Identifier.ValueText, key);
                }
            }
        }
    }

    private static bool IsStaticReadonly(SyntaxTokenList modifiers)
    {
        var isStatic = false;
        var isReadonly = false;
        foreach (var modifier in modifiers)
        {
            isStatic |= modifier.IsKind(SyntaxKind.StaticKeyword);
            isReadonly |= modifier.IsKind(SyntaxKind.ReadOnlyKeyword);
        }

        return isStatic && isReadonly;
    }

    private static string? TableKey(ExpressionSyntax? value)
    {
        if (value is null)
        {
            return null;
        }

        var entries = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var node in value.DescendantNodesAndSelf())
        {
            if (IsKeyedEntry(node))
            {
                return null;
            }

            if (node is not LiteralExpressionSyntax literal)
            {
                continue;
            }

            if (!literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                return null;
            }

            _ = entries.Add(literal.Token.ValueText);
        }

        return entries.Count >= MinimumEntries ? string.Join('\u001f', entries) : null;
    }

    private static bool IsKeyedEntry(SyntaxNode node)
    {
        return node.IsKind(SyntaxKind.ComplexElementInitializerExpression)
               || node.IsKind(SyntaxKind.SimpleAssignmentExpression)
               || (node is GenericNameSyntax generic && string.Equals(generic.Identifier.ValueText, "KeyValuePair", StringComparison.Ordinal));
    }
}
