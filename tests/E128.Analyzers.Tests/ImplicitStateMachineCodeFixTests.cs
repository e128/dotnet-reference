using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ImplicitStateMachineCodeFixTests
{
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
