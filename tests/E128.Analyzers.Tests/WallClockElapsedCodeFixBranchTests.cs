using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Style;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class WallClockElapsedCodeFixBranchTests
{
    private const string SubtractionSource = """
        using System;

        class C
        {
            TimeSpan M()
            {
                var start = DateTimeOffset.UtcNow;
                var other = DateTimeOffset.UtcNow;
                var mixed = DateTimeOffset.Now - start;
                var sum = 1 + 2;
                var good = DateTimeOffset.UtcNow - start;
                var paren = DateTimeOffset.UtcNow - (start);
                var wrong = DateTimeOffset.UtcNow - other;
                return good + mixed + paren + wrong + TimeSpan.FromSeconds(sum);
            }
        }
        """;

    private const string StopwatchHostTemplate = """
        using System;

        namespace System.Diagnostics
        {
            internal class Stopwatch
            {
                $TIMESTAMP
                $ELAPSED
            }
        }

        class C
        {
            TimeSpan M()
            {
                var start = {|E128398:DateTimeOffset.UtcNow|};
                return DateTimeOffset.UtcNow - start;
            }
        }
        """;

    private static BinaryExpressionSyntax[] Binaries(SyntaxNode root)
    {
        return [.. root.DescendantNodes().OfType<BinaryExpressionSyntax>()];
    }

    private static async Task<int> CountActionsAsync(Func<SyntaxNode, SyntaxTree, Location[]> additional)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references);
        var document = project.AddDocument("Test.cs", SourceText.From(SubtractionSource));
        var other = document.Project.AddDocument("Other.cs", SourceText.From("class Other { }"));
        document = other.Project.GetDocument(document.Id)!;

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        var otherTree = await other.GetSyntaxTreeAsync(cancellationToken);
        Assert.NotNull(root);
        Assert.NotNull(otherTree);

        var initializer = root.DescendantNodes().OfType<VariableDeclaratorSyntax>().First().Initializer;
        Assert.NotNull(initializer);
        List<Location> locations = [.. additional(root, otherTree)];
        var diagnostic = Diagnostic.Create(
            new WallClockElapsedAnalyzer().SupportedDiagnostics[0],
            initializer.Value.GetLocation(),
            locations);

        var actions = new List<CodeAction>();
        await new WallClockElapsedCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        return actions.Count;
    }

    private static Task VerifyNoFixAsync(string timestamp, string elapsed)
    {
        var source = new System.Text.StringBuilder(StopwatchHostTemplate)
            .Replace("$TIMESTAMP", timestamp)
            .Replace("$ELAPSED", elapsed).ToString();

        return CodeFixTestRunner.NoFixAsync<WallClockElapsedAnalyzer, WallClockElapsedCodeFixProvider>(
            source,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsOffered_WhenEverySubtractionMatchesTheClockAndTheLocal()
    {
        var count = await CountActionsAsync(static (root, _) => [Binaries(root)[2].GetLocation()]);

        Assert.Equal(1, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenASubtractionReadsADifferentClockProperty()
    {
        var count = await CountActionsAsync(static (root, _) => [Binaries(root)[0].GetLocation()]);

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheLocationIsNotASubtraction()
    {
        var count = await CountActionsAsync(static (root, _) => [Binaries(root)[1].GetLocation()]);

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheLocationIsNotABinaryExpression()
    {
        var count = await CountActionsAsync(static (root, _) => [Binaries(root)[2].Right.GetLocation()]);

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheLocationSpanIsShorterThanTheSubtraction()
    {
        var count = await CountActionsAsync(static (root, _) =>
        {
            var binary = Binaries(root)[2];
            var span = TextSpan.FromBounds(binary.SpanStart, binary.Span.End - 1);
            return [Location.Create(root.SyntaxTree, span)];
        });

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheRightOperandIsNotAPlainName()
    {
        var count = await CountActionsAsync(static (root, _) => [Binaries(root)[3].GetLocation()]);

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheRightOperandIsAnotherLocal()
    {
        var count = await CountActionsAsync(static (root, _) => [Binaries(root)[4].GetLocation()]);

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenASubtractionLiesInAnotherSyntaxTree()
    {
        var count = await CountActionsAsync(static (_, otherTree) => [Location.Create(otherTree, new TextSpan(0, 5))]);

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclinedForEverySubtraction_WhenOneOfThemDoesNotMatch()
    {
        var count = await CountActionsAsync(static (root, _) =>
            [Binaries(root)[2].GetLocation(), Binaries(root)[0].GetLocation()]);

        Assert.Equal(0, count);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("public static int GetTimestamp() => 0;", "public static TimeSpan GetElapsedTime(long start) => default;")]
    [InlineData("public static long GetTimestamp(int unit) => 0;", "public static TimeSpan GetElapsedTime(long start) => default;")]
    [InlineData("public long GetTimestamp() => 0;", "public static TimeSpan GetElapsedTime(long start) => default;")]
    [InlineData("public static long GetTimestamp() => 0;", "public static int GetElapsedTime(long start) => 0;")]
    [InlineData("public static long GetTimestamp() => 0;", "public static TimeSpan GetElapsedTime(int start) => default;")]
    [InlineData("public static long GetTimestamp() => 0;", "public static TimeSpan GetElapsedTime<T>(long start) => default;")]
    public Task Fix_IsDeclined_WhenTheStopwatchLacksTheMonotonicOverloads(string timestamp, string elapsed)
    {
        return VerifyNoFixAsync(timestamp, elapsed);
    }
}
