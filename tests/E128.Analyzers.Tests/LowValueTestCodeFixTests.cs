using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LowValueTestCodeFixTests
{
    private static readonly ReferenceAssemblies Net100WithXunit = ReferenceAssemblies.Net.Net100
        .AddPackages([
            new PackageIdentity("xunit.v3.core", "3.2.2"),
            new PackageIdentity("xunit.v3.assert", "3.2.2")
        ]);

    private static Task VerifyAsync(string source, string fixedCode)
    {
        // The analyzer defers every report to the compilation end action, so no diagnostic exists at
        // the local stage. The framework check for a local diagnostic is skipped for that reason.
        return CodeFixTestRunner.RunAsync<LowValueTestAnalyzer, LowValueTestCodeFixProvider>(
            source,
            fixedCode,
            references: Net100WithXunit,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            options: new CodeFixTestOptions { FixAllIterations = 1 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesMethod_WhenDiagnosticIsReported()
    {
        return VerifyAsync(
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;

                [Fact]
                public void {|E128107:Should_SumTwoValues|}()
                {
                    Assert.Equal(1, Calculator.Echo(1));
                }
            }
            """,
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesMethod_WhenAttributeIsQualified()
    {
        return VerifyAsync(
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;

                [Xunit.Fact]
                public void {|E128107:Should_SumTwoValues|}()
                {
                    Assert.Equal(1, Calculator.Echo(1));
                }
            }
            """,
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesMethod_WhenMultipleConditionsReportE128108()
    {
        return VerifyAsync(
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;

                [Fact]
                public void {|E128108:Should_Echo|}()
                {
                    Assert.Equal(1, Calculator.Echo(1));
                }
            }
            """,
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesMethod_WhenAnotherMemberFollows()
    {
        return VerifyAsync(
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                [Fact]
                public void {|E128107:Should_SumTwoValues|}()
                {
                    Assert.Equal(1, Calculator.Echo(1));
                }

                public static int Zero() => 0;
            }
            """,
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesBothMethods_WhenTwoAreReported()
    {
        return VerifyAsync(
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;

                [Fact]
                public void {|E128108:Should_Echo|}()
                {
                    Assert.Equal(1, Calculator.Echo(1));
                }

                [Fact]
                public void {|E128107:Should_EchoAgain|}()
                {
                    Assert.Equal(2, Calculator.Echo(2));
                }
            }
            """,
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Subject
            {
                public static int Zero() => 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_KeepsClosingBraceIndentation_WhenTypeIsNested()
    {
        return VerifyAsync(
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Outer
            {
                public sealed class Subject
                {
                    public static int Zero() => 0;

                    [Fact]
                    public void {|E128107:Should_SumTwoValues|}()
                    {
                        Assert.Equal(1, Calculator.Echo(1));
                    }
                }
            }
            """,
            """
            using Xunit;

            public static class Calculator
            {
                public static int Echo(int value) => value;
            }

            public sealed class Outer
            {
                public sealed class Subject
                {
                    public static int Zero() => 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CodeFix_RegistersNoAction_WhenNodeIsNotATestMethod()
    {
        const string code = """
                            public sealed class Subject
                            {
                                public static int Zero() => 0;
                            }
                            """;

        Assert.Empty(await RegisterFixesAsync(code, "Zero"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void CodeFix_KeepsConditionalDirectivesBalanced_WhenMethodSitsInsideAnIfBlock()
    {
        const string code = """
                            using Xunit;

                            public sealed class Subject
                            {
                                public static int Zero() => 0;

                            #if DEBUG
                                [Fact]
                                public void Should_SumTwoValues()
                                {
                                    Assert.Equal(1, 1);
                                }
                            #endif
                            }
                            """;
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = Microsoft.CodeAnalysis.CSharp.CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");
        var root = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code, options, cancellationToken: cancellationToken)
            .GetRoot(cancellationToken);
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(static m => string.Equals(m.Identifier.ValueText, "Should_SumTwoValues", StringComparison.Ordinal));

        var fixedText = LowValueTestCodeFixProvider.RemoveMethod(root, method).ToFullString();

        var reparsed = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(fixedText, cancellationToken: cancellationToken);
        Assert.Empty(reparsed.GetDiagnostics(cancellationToken));
        Assert.DoesNotContain("Should_SumTwoValues", fixedText, StringComparison.Ordinal);
        Assert.Contains("#if DEBUG", fixedText, StringComparison.Ordinal);
        Assert.Contains("#endif", fixedText, StringComparison.Ordinal);
    }

    private static async Task<List<CodeAction>> RegisterFixesAsync(string code, string methodName)
    {
        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp);
        var document = workspace.AddDocument(project.Id, "Test.cs", SourceText.From(code));

        var root = await document.GetSyntaxRootAsync(TestContext.Current.CancellationToken);
        var method = root!.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .First(m => string.Equals(m.Identifier.ValueText, methodName, StringComparison.Ordinal));

        var descriptor = new DiagnosticDescriptor(
            LowValueTestAnalyzer.SuggestionDiagnosticId,
            "title",
            "message",
            "Testing",
            DiagnosticSeverity.Info,
            true);
        var diagnostic = Diagnostic.Create(descriptor, method.Identifier.GetLocation());

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostic,
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await new LowValueTestCodeFixProvider().RegisterCodeFixesAsync(context);
        return actions;
    }
}
