using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     A coverage floor rewards a test that executes a branch, not one that checks it. A bulk
///     branch coverage test must reach an assertion: an <c lang="csharp">Assert</c> call or a runner call
///     that verifies diagnostics (<c lang="csharp">VerifyAsync</c>, <c lang="csharp">RunAsync</c>,
///     <c lang="csharp">NoFixAsync</c>). The check follows calls into helpers that the test class declares,
///     in any partial file.
/// </summary>
public sealed class BranchCoverageAssertionGuardTests
{
    private static readonly ImmutableArray<string> AssertingNames =
        ["Assert", "Verify", "RunAsync", "NoFixAsync", "RunKeepDiagnosticAsync"];

    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryBranchCoverageTest_ReachesAnAssertion()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var files = TestFiles();
        var declared = new List<(string File, string Class, MethodDeclarationSyntax Method)>(files.Length);

        foreach (var path in files)
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken);
            var root = await CSharpSyntaxTree.ParseText(text, cancellationToken: cancellationToken).GetRootAsync(cancellationToken);
            declared.AddRange(Methods(Path.GetFileName(path), root));
        }

        var methodsByClass = declared
            .GroupBy(static method => method.Class, StringComparer.Ordinal)
            .ToDictionary(
                static group => group.Key,
                static group => group
                    .GroupBy(static method => method.Method.Identifier.ValueText, StringComparer.Ordinal)
                    .ToDictionary(static overloads => overloads.Key, static overloads => overloads.First().Method, StringComparer.Ordinal),
                StringComparer.Ordinal);

        var coverageTests = declared
            .Where(static method => method.File.Contains("BranchCoverage", StringComparison.Ordinal) && IsTest(method.Method))
            .ToArray();
        Assert.NotEmpty(coverageTests);

        var silent = coverageTests
            .Where(test => !ReachesAssertion(test.Method, methodsByClass[test.Class]))
            .Select(static test => test.File + ": " + test.Method.Identifier.ValueText)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(silent is [], "Branch coverage tests without an assertion:" + Environment.NewLine + string.Join(Environment.NewLine, silent));
    }

    private static string[] TestFiles()
    {
        return Directory.GetFiles(Path.Combine(RepositoryRoot.Path, "tests", "E128.Analyzers.Tests"), "*.cs");
    }

    private static IEnumerable<(string File, string Class, MethodDeclarationSyntax Method)> Methods(string file, SyntaxNode root)
    {
        return root.DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .SelectMany(type => type.Members
                .OfType<MethodDeclarationSyntax>()
                .Select(method => (file, type.Identifier.ValueText, method)));
    }

    private static bool IsTest(MethodDeclarationSyntax method)
    {
        return method.AttributeLists
            .SelectMany(static list => list.Attributes)
            .Any(static attribute => string.Equals(attribute.Name.ToString(), "Fact", StringComparison.Ordinal)
                || string.Equals(attribute.Name.ToString(), "Theory", StringComparison.Ordinal));
    }

    private static bool ReachesAssertion(MethodDeclarationSyntax test, Dictionary<string, MethodDeclarationSyntax> methods)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<MethodDeclarationSyntax>([test]);
        while (pending.TryPop(out var method))
        {
            if (!visited.Add(method.Identifier.ValueText))
            {
                continue;
            }

            var called = CalledNames(method);
            if (ContainsAssertion(called))
            {
                return true;
            }

            PushHelpers(pending, called, methods);
        }

        return false;
    }

    private static void PushHelpers(
        Stack<MethodDeclarationSyntax> pending,
        HashSet<string> called,
        Dictionary<string, MethodDeclarationSyntax> methods)
    {
        foreach (var name in called)
        {
            if (methods.TryGetValue(name, out var helper))
            {
                pending.Push(helper);
            }
        }
    }

    private static bool ContainsAssertion(HashSet<string> called)
    {
        return called.Any(IsAssertingName);
    }

    private static bool IsAssertingName(string name)
    {
        foreach (var prefix in AssertingNames)
        {
            if (name.Contains(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<string> CalledNames(MethodDeclarationSyntax method)
    {
        return method.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(static invocation => invocation.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Expression.ToString().EndsWith("Assert", StringComparison.Ordinal)
                    ? "Assert"
                    : access.Name.Identifier.ValueText,
                GenericNameSyntax generic => generic.Identifier.ValueText,
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                _ => string.Empty,
            })
            .ToHashSet(StringComparer.Ordinal);
    }
}
