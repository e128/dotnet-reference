using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     The braceless-body defect is the most repeated fixer failure. A raw remove or insert on a
///     statement throws or emits broken code when the parent is not a statement list, and a removal
///     with no trivia drops an opening <c lang="csharp">#if</c>. FixSyntax owns the guard. This gate
///     fails a fixer file that edits a node list without a FixSyntax guard, unless the reviewed
///     allowlist names the file and the reason the edit is safe.
/// </summary>
public sealed class FixerStatementEditTests
{
    private const string FixerProject = "E128.Analyzers.CodeFixers";

    private static readonly FrozenSet<string> RawEdits = new[]
    {
        "RemoveNode", "RemoveNodes", "InsertNodesBefore", "InsertNodesAfter"
    }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> Guards = new[]
    {
        "IsInStatementList", "CanRemoveStatement"
    }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, string> ReviewedEdits = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["FixSyntax.CodeFixHelpers.cs"] = "owns RemoveStatementAsync, which callers guard with CanRemoveStatement",
        ["AggressiveOptimizationCodeFixProvider.cs"] = "removes an attribute list, not a statement",
        ["DynamicallyAccessedMembersGuardCodeFixProvider.cs"] = "removes an attribute or an attribute list, not a statement",
        ["LowValueTestCodeFixProvider.cs"] = "removes a method declaration from its type",
        ["PrimaryConstructorBackingFieldCodeFixProvider.cs"] = "removes a field declaration or a variable from it",
        ["LoopHoistHelper.cs"] = "removes a local declaration, which C# never allows as an embedded statement",
        ["PooledBufferZeroingCodeFixProvider.cs"] = "requires a BlockSyntax parent before it inserts",
        ["ProcessOutputValidatorCodeFixProvider.cs"] = "inserts after a statement taken from block.Statements"
    }.ToFrozenDictionary(StringComparer.Ordinal);

    [Fact]
    [Trait("Category", "CI")]
    public void EveryRawNodeListEditIsGuardedOrReviewed()
    {
        var offenders = new List<string>(ReviewedEdits.Count);
        var reviewedFiles = new List<string>(ReviewedEdits.Count);
        foreach (var source in SourceSyntax.Parse(FixerProject, TestContext.Current.CancellationToken))
        {
            var fileName = Path.GetFileName(source.DisplayName);
            var calls = CalledNames(source.Root);
            if (!calls.Overlaps(RawEdits))
            {
                continue;
            }

            if (ReviewedEdits.ContainsKey(fileName))
            {
                reviewedFiles.Add(fileName);
            }
            else if (!calls.Overlaps(Guards))
            {
                offenders.Add(source.DisplayName + ": raw node-list edit without FixSyntax.IsInStatementList or CanRemoveStatement");
            }
        }

        offenders.AddRange(ReviewedEdits.Keys
            .Except(reviewedFiles, StringComparer.Ordinal)
            .Select(static name => name + ": stale allowlist entry"));

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void EveryStatementRemovalCallsCanRemoveStatement()
    {
        var offenders = SourceSyntax.Parse(FixerProject, TestContext.Current.CancellationToken)
            .SelectMany(RemovalViolations)
            .ToArray();

        Assert.True(offenders.Length is 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void RemovalViolations_FlagsASeededFixer()
    {
        var unguarded = Parse("""
            class F { Task<Document> Fix(Document d, StatementSyntax s, CancellationToken ct) => FixSyntax.RemoveStatementAsync(d, s, ct); }
            """);
        var guarded = Parse("""
            class F { Task<Document>? Fix(Document d, StatementSyntax s, CancellationToken ct) => FixSyntax.CanRemoveStatement(s) ? FixSyntax.RemoveStatementAsync(d, s, ct) : null; }
            """);
        var copy = Parse("""
            class F { static Task<Document> RemoveStatementAsync(Document d, StatementSyntax s) => null; }
            """);

        _ = Assert.Single(RemovalViolations(unguarded));
        Assert.Empty(RemovalViolations(guarded));
        _ = Assert.Single(RemovalViolations(copy));
    }

    private static List<string> RemovalViolations(ParsedSource source)
    {
        var violations = new List<string>(2);
        if (source.DisplayName.EndsWith("FixSyntax.CodeFixHelpers.cs", StringComparison.Ordinal))
        {
            return violations;
        }

        var calls = CalledNames(source.Root);
        if (calls.Contains("RemoveStatementAsync") && !calls.Contains("CanRemoveStatement"))
        {
            violations.Add(source.DisplayName + ": FixSyntax.RemoveStatementAsync without FixSyntax.CanRemoveStatement");
        }

        foreach (var method in source.Root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (string.Equals(method.Identifier.ValueText, "RemoveStatementAsync", StringComparison.Ordinal))
            {
                violations.Add(source.DisplayName + ": a private RemoveStatementAsync copy; call FixSyntax.RemoveStatementAsync");
            }
        }

        return violations;
    }

    private static HashSet<string> CalledNames(SyntaxNode root)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var name = invocation.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
                MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
                SimpleNameSyntax simple => simple.Identifier.ValueText,
                _ => null
            };
            if (name is not null)
            {
                _ = names.Add(name);
            }
        }

        return names;
    }

    private static ParsedSource Parse(string text)
    {
        var root = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken);
        return new ParsedSource("Seeded.cs", root);
    }
}
