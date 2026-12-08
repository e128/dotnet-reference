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
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ImplicitStateMachineCodeFixTests
{
    private const string PlainPlayerSource = """
        class Player
        {
            private bool _isReady;
            private bool _isRunning;

            public void Start()
            {
                _isReady = true;
                _isRunning = false;
            }

            public void Stop()
            {
                _isReady = false;
                _isRunning = true;
            }
        }
        """;

    private const string RunThroughOtherInstanceSource = """
        class {|E128218:Player|}
        {
            private bool _isReady;
            private bool _isRunning;

            public void Start()
            {
                _isReady = true;
                _isRunning = false;
            }

            public void Stop()
            {
                _isReady = false;
                _isRunning = true;
            }

            public void Copy(Player other)
            {
                other._isReady = true;
                other._isRunning = false;
            }
        }
        """;

    private const string RunThroughOtherInstanceFixed = """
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
                _isReady = state == PlayerState.Ready;
                _isRunning = state == PlayerState.Running;
            }

            private bool _isReady;
            private bool _isRunning;

            public void Start()
            {
                TransitionTo(PlayerState.Ready);
            }

            public void Stop()
            {
                TransitionTo(PlayerState.Running);
            }

            public void Copy(Player other)
            {
                other._isReady = true;
                other._isRunning = false;
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesTheCoWriteWithATransition()
    {
        return CodeFixTestRunner.RunAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            """
            class {|E128218:Player|}
            {
                private bool _isReady;
                private bool _isRunning;

                public void Start()
                {
                    _isReady = true;
                    _isRunning = false;
                }

                public void Stop()
                {
                    _isReady = false;
                    _isRunning = true;
                }
            }
            """,
            """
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
                    _isReady = state == PlayerState.Ready;
                    _isRunning = state == PlayerState.Running;
                }

                private bool _isReady;
                private bool _isRunning;

                public void Start()
                {
                    TransitionTo(PlayerState.Ready);
                }

                public void Stop()
                {
                    TransitionTo(PlayerState.Running);
                }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAPartialType()
    {
        return CodeFixTestRunner.NoFixAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            """
            partial class {|E128218:Player|}
            {
                private bool _isReady;
                private bool _isRunning;

                public void Start()
                {
                    _isReady = true;
                    _isRunning = false;
                }

                public void Stop()
                {
                    _isReady = false;
                    _isRunning = true;
                }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenARunWritesFewerThanEveryMemberOfTheCluster()
    {
        return CodeFixTestRunner.NoFixAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            """
            class {|E128218:Player|}
            {
                private bool _isReady;
                private bool _isRunning;
                private bool _isDone;

                public void Start()
                {
                    _isReady = true;
                    _isRunning = false;
                    _isDone = false;
                }

                public void Stop()
                {
                    _isReady = false;
                    _isRunning = true;
                    _isDone = false;
                }

                public void Finish()
                {
                    _isReady = false;
                    _isRunning = false;
                    _isDone = true;
                }

                public void Pause()
                {
                    _isReady = false;
                    _isRunning = false;
                }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheOnlyRunsWriteThroughAnotherInstance()
    {
        const string source = """
            class Player
            {
                private bool _isReady;
                private bool _isRunning;

                public void Start(Player other)
                {
                    other._isReady = true;
                    other._isRunning = false;
                }

                public void Stop(Player other)
                {
                    other._isReady = false;
                    other._isRunning = true;
                }
            }
            """;

        Assert.Empty(await RegisterSyntheticAsync(source));
        _ = Assert.Single(await RegisterSyntheticAsync(source.Replace("other.", string.Empty, StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LeavesARunThroughAnotherInstanceUntouched()
    {
        return CodeFixTestRunner.RunAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            RunThroughOtherInstanceSource,
            RunThroughOtherInstanceFixed,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheCoWriteSitsInAStaticMember()
    {
        const string source = """
            class Player
            {
                private static bool _isReady;
                private static bool _isRunning;

                public static void Start()
                {
                    _isReady = true;
                    _isRunning = false;
                }

                public static void Stop()
                {
                    _isReady = false;
                    _isRunning = true;
                }
            }
            """;

        Assert.Empty(await RegisterSyntheticAsync(source));
        _ = Assert.Single(await RegisterSyntheticAsync(source.Replace("static ", string.Empty, StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_ForAStaticType()
    {
        const string source = """
            static class Player
            {
                private static bool _isReady;
                private static bool _isRunning;

                public static void Start()
                {
                    _isReady = true;
                    _isRunning = false;
                }

                public static void Stop()
                {
                    _isReady = false;
                    _isRunning = true;
                }
            }
            """;

        Assert.Empty(await RegisterSyntheticAsync(source));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTypeAlreadyDeclaresTheStateType()
    {
        return CodeFixTestRunner.NoFixAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            """
            class {|E128218:Player|}
            {
                private enum PlayerState
                {
                    Idle
                }

                private bool _isReady;
                private bool _isRunning;

                public void Start()
                {
                    _isReady = true;
                    _isRunning = false;
                }

                public void Stop()
                {
                    _isReady = false;
                    _isRunning = true;
                }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTypeAlreadyDeclaresTransitionTo()
    {
        return CodeFixTestRunner.NoFixAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            """
            class {|E128218:Player|}
            {
                private bool _isReady;
                private bool _isRunning;

                public void Start()
                {
                    _isReady = true;
                    _isRunning = false;
                }

                public void Stop()
                {
                    _isReady = false;
                    _isRunning = true;
                }

                private void TransitionTo(int code)
                {
                }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PascalCasesALowercaseStateName()
    {
        return CodeFixTestRunner.RunAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            """
            class {|E128218:Player|}
            {
                private bool _checked;
                private bool _running;

                public void Start()
                {
                    _checked = true;
                    _running = false;
                }

                public void Stop()
                {
                    _checked = false;
                    _running = true;
                }
            }
            """,
            """
            class Player
            {
                private enum PlayerState
                {
                    None,
                    Checked,
                    Running
                }

                private void TransitionTo(PlayerState state)
                {
                    _checked = state == PlayerState.Checked;
                    _running = state == PlayerState.Running;
                }

                private bool _checked;
                private bool _running;

                public void Start()
                {
                    TransitionTo(PlayerState.Checked);
                }

                public void Stop()
                {
                    TransitionTo(PlayerState.Running);
                }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }


    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheCoWriteLocationLiesInAnotherSyntaxTree()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references);
        var document = project.AddDocument("Test.cs", SourceText.From(PlainPlayerSource));
        var otherDocument = document.Project.AddDocument("Other.cs", SourceText.From("class Other { }"));
        document = otherDocument.Project.GetDocument(document.Id)!;

        var compilation = await document.Project.GetCompilationAsync(cancellationToken);
        Assert.NotNull(compilation);
        var diagnostics = await compilation
            .WithAnalyzers([new ImplicitStateMachineAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(cancellationToken);
        var diagnostic = Assert.Single(diagnostics);
        var foreignTree = await otherDocument.GetSyntaxTreeAsync(cancellationToken);
        Assert.NotNull(foreignTree);
        var foreign = Diagnostic.Create(
            diagnostic.Descriptor,
            diagnostic.Location,
            [Location.Create(foreignTree, TextSpan.FromBounds(0, 5))],
            diagnostic.Properties,
            "Player",
            2,
            "_isReady, _isRunning");

        _ = Assert.Single(await RegisterActionsAsync(document, diagnostic, cancellationToken));
        Assert.Empty(await RegisterActionsAsync(document, foreign, cancellationToken));
    }

    private static async Task<List<CodeAction>> RegisterSyntheticAsync(string source)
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
        var type = root.DescendantNodes().OfType<TypeDeclarationSyntax>().First();
        var firstWrite = root.DescendantNodes().OfType<ExpressionStatementSyntax>().First();
        var properties = ImmutableDictionary<string, string?>.Empty
            .Add("kind", "bool-cluster")
            .Add("members", "_isReady,_isRunning");
        var diagnostic = Diagnostic.Create(
            new ImplicitStateMachineAnalyzer().SupportedDiagnostics[0],
            type.Identifier.GetLocation(),
            [firstWrite.GetLocation()],
            properties,
            "Player",
            2,
            "_isReady, _isRunning");

        return await RegisterActionsAsync(document, diagnostic, cancellationToken);
    }

    private static async Task<List<CodeAction>> RegisterActionsAsync(
        Document document,
        Diagnostic diagnostic,
        System.Threading.CancellationToken cancellationToken)
    {
        var actions = new List<CodeAction>();
        await new ImplicitStateMachineCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        return actions;
    }


    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTwoMembersMapToTheSameStateName()
    {
        return CodeFixTestRunner.NoFixAsync<ImplicitStateMachineAnalyzer, ImplicitStateMachineCodeFixProvider>(
            """
            class {|E128218:Player|}
            {
                public bool IsReady { get; set; }
                public bool _isReady { get; set; }

                public void Start()
                {
                    IsReady = true;
                    _isReady = false;
                }

                public void Stop()
                {
                    IsReady = false;
                    _isReady = true;
                }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }
}
