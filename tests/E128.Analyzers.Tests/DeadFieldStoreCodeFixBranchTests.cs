using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DeadFieldStoreCodeFixBranchTests
{
    private const string ShapesSource = """
        using System;

        class C
        {
            private int _value;
            private int Prop { get; set; }

            void Control()
            {
                _value = 1;
                _value = 2;
            }

            void Last()
            {
                _value = 1;
            }

            void Compound()
            {
                _value = 1;
                _value += 2;
            }

            void Local()
            {
                var x = 0;
                x = 1;
                x = 2;
                Console.WriteLine(x);
            }

            void Property()
            {
                Prop = 1;
                Prop = 2;
            }

            void Embedded(bool flag)
            {
                if (flag) _value = 1;
            }

            void Foreign(C that)
            {
                that._value = 1;
                that._value = 2;
            }

            void Lambda()
            {
                Action a = () => _value = 1;
            }
        }
        """;

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<DeadFieldStoreAnalyzer, DeadFieldStoreCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static async Task<int> CountActionsAsync(string methodName, bool reportLeftOperand = false)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var document = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references)
            .AddDocument("Test.cs", SourceText.From(ShapesSource));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .First(candidate => string.Equals(candidate.Identifier.ValueText, methodName, System.StringComparison.Ordinal));
        var assignment = method.DescendantNodes().OfType<AssignmentExpressionSyntax>().First();
        var location = reportLeftOperand ? assignment.Left.GetLocation() : assignment.GetLocation();
        var diagnostic = Diagnostic.Create(new DeadFieldStoreAnalyzer().SupportedDiagnostics[0], location, "_value");

        var actions = new List<CodeAction>();
        await new DeadFieldStoreCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        return actions.Count;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeletesTheDeadStoreAcrossAStoreToAnotherField()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private int _value;
                private int _other;

                void M()
                {
                    {|E128250:_value = 1|};
                    _other = 2;
                    _value = 3;
                    Use(_value + _other);
                }

                static void Use(int value)
                {
                }
            }
            """,
            """
            class C
            {
                private int _value;
                private int _other;

                void M()
                {
                    _other = 2;
                    _value = 3;
                    Use(_value + _other);
                }

                static void Use(int value)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeletesTheDeadStoreAcrossALocalDeclaration()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private int _value;
                private int _other = 7;

                void M()
                {
                    {|E128250:_value = 1|};
                    var copy = _other;
                    _value = 2;
                    Use(copy + _value);
                }

                static void Use(int value)
                {
                }
            }
            """,
            """
            class C
            {
                private int _value;
                private int _other = 7;

                void M()
                {
                    var copy = _other;
                    _value = 2;
                    Use(copy + _value);
                }

                static void Use(int value)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsOffered_WhenALaterStatementOverwritesTheField()
    {
        Assert.Equal(1, await CountActionsAsync("Control"));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("Last")]
    [InlineData("Compound")]
    [InlineData("Local")]
    [InlineData("Property")]
    [InlineData("Embedded")]
    [InlineData("Foreign")]
    [InlineData("Lambda")]
    public async Task Fix_IsDeclined_WhenTheReportedStoreIsNotAnOverwrittenOwnField(string methodName)
    {
        Assert.Equal(0, await CountActionsAsync(methodName));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsDeclined_WhenTheLocationIsNotAnAssignment()
    {
        Assert.Equal(0, await CountActionsAsync("Control", reportLeftOperand: true));
    }
}
