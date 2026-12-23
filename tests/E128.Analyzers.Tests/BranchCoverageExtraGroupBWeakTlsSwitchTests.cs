using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraGroupBWeakTlsSwitchTests
{
    private static readonly DiagnosticDescriptor Rule = new(
        "E128146",
        "Weak TLS switch",
        "Weak TLS switch",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true);

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_ForAnInvocationWithAnotherName()
    {
        var actions = await CountActionsAsync(
            """
            using System.IO;
            class C
            {
                void M()
                {
                    File.ReadAllText("value");
                }
            }
            """,
            "File.ReadAllText");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_ForSetSwitchOnAnotherType()
    {
        var actions = await CountActionsAsync(
            """
            class C
            {
                void SetSwitch(string name, bool enabled)
                {
                }

                void M()
                {
                    SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", true);
                }
            }
            """,
            "SetSwitch(\"Switch.System.Net");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheSwitchNameIsNotAWeakSwitch()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    AppContext.SetSwitch("Switch.System.Net.Other", true);
                }
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheSwitchIsDisabled()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", false);
                }
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheSwitchNameIsNotConstant()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M(string name)
                {
                    AppContext.SetSwitch(name, true);
                }
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheSwitchValueIsNotConstant()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", GetFlag());
                }

                static bool GetFlag() => true;
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheInvocationHasNoArguments()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    AppContext.SetSwitch();
                }
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheSwitchIsTheWholeBracelessIfBody()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M(bool enabled)
                {
                    if (enabled)
                        AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", true);
                }
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheInvocationHasOneArgument()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto");
                }
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_WhenTheWeakSwitchIsEnabled()
    {
        var actions = await CountActionsAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", true);
                }
            }
            """,
            "AppContext.SetSwitch");

        Assert.Equal(1, actions);
    }

    private static async Task<int> CountActionsAsync(string source, string anchor)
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

        var invocation = root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .First(candidate => candidate.ToString().Contains(anchor, System.StringComparison.Ordinal));
        var diagnostic = Diagnostic.Create(Rule, invocation.GetLocation());
        var actions = new List<CodeAction>();
        await new WeakTlsSwitchCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        return actions.Count;
    }
}
