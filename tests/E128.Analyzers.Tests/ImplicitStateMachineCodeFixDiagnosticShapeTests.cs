using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ImplicitStateMachineCodeFixDiagnosticShapeTests
{
    private const string PlayerSource = """
        class Player
        {
            private bool _isReady;
            private bool _isRunning;
            private bool _isPaused;
            private bool Flag => true;
            private int Count;
            public int Level { get; set; }

            public void Start()
            {
                _isReady = true;
                _isRunning = false;
            }

            public void M() { }

            public void M(int value) { }
        }
        """;

    private const string KeywordMembersSource = """
        class {|E128218:Player|}
        {
            public bool @checked { get; set; }
            public bool @lock { get; set; }

            public void Start()
            {
                @checked = true;
                @lock = false;
            }

            public void Stop()
            {
                @checked = false;
                @lock = true;
            }
        }
        """;

    private const string KeywordMembersFixed = """
        class Player
        {
            private enum PlayerState
            {
                None,
                Checked,
                Lock
            }

            private void TransitionTo(PlayerState state)
            {
                @checked = state == PlayerState.Checked;
                @lock = state == PlayerState.Lock;
            }

            public bool @checked { get; set; }
            public bool @lock { get; set; }

            public void Start()
            {
                TransitionTo(PlayerState.Checked);
            }

            public void Stop()
            {
                TransitionTo(PlayerState.Lock);
            }
        }
        """;

    private const string RunsInOneBlockSource = """
        class {|E128218:Player|}
        {
            public bool IsReady { get; set; }
            public bool IsRunning { get; set; }

            public void Cycle()
            {
                IsReady = true;
                IsRunning = false;
                Pause();
                IsReady = false;
                IsRunning = true;
            }

            public void Reset()
            {
                IsReady = false;
                IsRunning = false;
            }

            public void Pause() { }
        }
        """;

    private const string RunsInOneBlockFixed = """
        class Player
        {
            private enum PlayerState
            {
                None,
                Ready,
                Running
            }

            private void TransitionTo(PlayerState state)
            {
                IsReady = state == PlayerState.Ready;
                IsRunning = state == PlayerState.Running;
            }

            public bool IsReady { get; set; }
            public bool IsRunning { get; set; }

            public void Cycle()
            {
                TransitionTo(PlayerState.Ready);
                Pause();
                TransitionTo(PlayerState.Running);
            }

            public void Reset()
            {
                TransitionTo(PlayerState.None);
            }

            public void Pause() { }
        }
        """;

    private const string LambdaRunSource = """
        using System;

        class {|E128218:Player|}
        {
            public bool IsReady { get; set; }
            public bool IsRunning { get; set; }

            public void Start()
            {
                IsReady = true;
                IsRunning = false;
            }

            public void Stop()
            {
                IsReady = false;
                IsRunning = true;
            }

            public Action Hook()
            {
                return () =>
                {
                    IsReady = true;
                    IsRunning = false;
                };
            }
        }
        """;

    private const string LambdaRunFixed = """
        using System;

        class Player
        {
            private enum PlayerState
            {
                None,
                Ready,
                Running
            }

            private void TransitionTo(PlayerState state)
            {
                IsReady = state == PlayerState.Ready;
                IsRunning = state == PlayerState.Running;
            }

            public bool IsReady { get; set; }
            public bool IsRunning { get; set; }

            public void Start()
            {
                TransitionTo(PlayerState.Ready);
            }

            public void Stop()
            {
                TransitionTo(PlayerState.Running);
            }

            public Action Hook()
            {
                return () =>
                {
                    IsReady = true;
                    IsRunning = false;
                };
            }
        }
        """;

    private const string NestedStaticWriterSource = """
        class Player
        {
            public static bool IsReady { get; set; }
            public static bool IsRunning { get; set; }

            public sealed class Helper
            {
                public void Start()
                {
                    IsReady = true;
                    IsRunning = false;
                }
            }
        }
        """;

    private static ImmutableDictionary<string, string?> Properties(string kind, string? members)
    {
        return ImmutableDictionary<string, string?>.Empty
            .Add("kind", kind)
            .Add("members", members);
    }

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            source,
            fixedCode,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static async Task<(int Count, string? Text)> RegisterAsync(
        string source,
        ImmutableDictionary<string, string?> properties,
        string typeName = "Player",
        int writeIndex = 0,
        bool withWrite = true)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var document = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references)
            .AddDocument("Test.cs", SourceText.From(source));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);
        var type = root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .First(candidate => string.Equals(candidate.Identifier.ValueText, typeName, StringComparison.Ordinal));
        var write = root.DescendantNodes().OfType<ExpressionStatementSyntax>().ElementAt(writeIndex);
        Location[] additional = withWrite ? [write.GetLocation()] : [];
        var diagnostic = Diagnostic.Create(
            new ImplicitStateMachineAnalyzer().SupportedDiagnostics[0],
            type.Identifier.GetLocation(),
            additional,
            properties,
            typeName,
            2,
            "members");

        var actions = new List<CodeAction>();
        await new ImplicitStateMachineCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        if (actions.Count is 0)
        {
            return (0, null);
        }

        var operations = await actions[0].GetOperationsAsync(cancellationToken);
        var changed = Assert.Single(operations.OfType<ApplyChangesOperation>())
            .ChangedSolution.GetDocument(document.Id);
        Assert.NotNull(changed);
        return (actions.Count, (await changed.GetTextAsync(cancellationToken)).ToString());
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("other-kind", "_isReady,_isRunning")]
    [InlineData("bool-cluster", "")]
    [InlineData("bool-cluster", "_isReady")]
    [InlineData("bool-cluster", "_isReady,Missing")]
    [InlineData("bool-cluster", "_isReady,Count")]
    [InlineData("bool-cluster", "_isReady,Level")]
    [InlineData("bool-cluster", "_isReady,Flag")]
    [InlineData("bool-cluster", "_isReady,M")]
    [InlineData("bool-cluster", "_isReady,_isPaused")]
    public async Task NoFix_WhenTheDiagnosticDescribesAnUnfixableCluster(string kind, string members)
    {
        var (count, _) = await RegisterAsync(PlayerSource, Properties(kind, members));

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheDiagnosticCarriesNoMemberList()
    {
        var kindOnly = ImmutableDictionary<string, string?>.Empty.Add("kind", "bool-cluster");
        var nullMembers = Properties("bool-cluster", null);

        Assert.Equal(0, (await RegisterAsync(PlayerSource, [])).Count);
        Assert.Equal(0, (await RegisterAsync(PlayerSource, kindOnly)).Count);
        Assert.Equal(0, (await RegisterAsync(PlayerSource, nullMembers)).Count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheDiagnosticHasNoCoWriteLocation()
    {
        var properties = Properties("bool-cluster", "_isReady,_isRunning");

        var (withoutWrite, _) = await RegisterAsync(PlayerSource, properties, withWrite: false);
        var (withWrite, _) = await RegisterAsync(PlayerSource, properties);

        Assert.Equal(0, withoutWrite);
        Assert.Equal(1, withWrite);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("class Outer { public class Player { private bool _isReady; private bool _isRunning; public void Start() { _isReady = true; _isRunning = false; } } }")]
    [InlineData("class Player<T> { private bool _isReady; private bool _isRunning; public void Start() { _isReady = true; _isRunning = false; } }")]
    [InlineData("record Player { private bool _isReady; private bool _isRunning; public void Start() { _isReady = true; _isRunning = false; } }")]
    public async Task NoFix_ForANestedGenericOrRecordType(string source)
    {
        var (count, _) = await RegisterAsync(source, Properties("bool-cluster", "_isReady,_isRunning"));

        Assert.Equal(0, count);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("namespace Game { class Player { private bool _isReady; private bool _isRunning; public void Start() { _isReady = true; _isRunning = false; } } }")]
    [InlineData("namespace Game;\nclass Player { private bool _isReady; private bool _isRunning; public void Start() { _isReady = true; _isRunning = false; } }")]
    public async Task OffersAFix_ForATypeInsideANamespace(string source)
    {
        var (count, text) = await RegisterAsync(source, Properties("bool-cluster", "_isReady,_isRunning"));

        Assert.Equal(1, count);
        Assert.Contains("TransitionTo(PlayerState.Ready);", text, StringComparison.Ordinal);
        Assert.Contains("private enum PlayerState", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_EscapesAKeywordMemberNameInTheTransitionMethod()
    {
        return VerifyFixAsync(KeywordMembersSource, KeywordMembersFixed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesEveryRunInOneBlockAndMapsAnAllFalseRunToNone()
    {
        return VerifyFixAsync(RunsInOneBlockSource, RunsInOneBlockFixed);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_LeavesARunInsideALambdaUntouched()
    {
        return CodeFixTestRunner.RunAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            LambdaRunSource,
            LambdaRunFixed,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            options: CodeFixTestRunner.StrictWarnings with
            {
                FixedExpected =
                [
                    new DiagnosticResult("E128218", DiagnosticSeverity.Info)
                        .WithSpan(3, 7, 3, 13)
                        .WithSpan(35, 13, 35, 27)
                        .WithArguments("Player", "2", "IsReady, IsRunning")
                ]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheCoWriteSitsInANestedTypeOfTheCluster()
    {
        var properties = Properties("bool-cluster", "IsReady,IsRunning");

        var (count, _) = await RegisterAsync(NestedStaticWriterSource, properties);

        Assert.Equal(0, count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenAMemberNameLeavesNoStateName()
    {
        const string source = """
            class Player
            {
                public bool _ { get; set; }
                public bool IsReady { get; set; }

                public void Start()
                {
                    _ = true;
                    IsReady = false;
                }
            }
            """;

        var (count, _) = await RegisterAsync(source, Properties("bool-cluster", "_,IsReady"));

        Assert.Equal(0, count);
    }
}
