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

public sealed class BranchCoverageExtraGroupBChainVerificationFlagsTests
{
    private static readonly DiagnosticDescriptor Rule = new(
        "E128266",
        "Certificate chain bypasses verification",
        "Certificate chain bypasses verification",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true);

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheAssignmentRightIsNotConstant()
    {
        var actions = await CountActionsAsync(
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M(X509VerificationFlags flags)
                {
                    var policy = new X509ChainPolicy();
                    policy.VerificationFlags = flags;
                }
            }
            """,
            "policy.VerificationFlags = flags");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheAssignmentRightIsNoFlag()
    {
        var actions = await CountActionsAsync(
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M()
                {
                    var policy = new X509ChainPolicy();
                    policy.VerificationFlags = X509VerificationFlags.NoFlag;
                }
            }
            """,
            "policy.VerificationFlags = X509VerificationFlags.NoFlag");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheAssignmentRightHasANonIntegerConstant()
    {
        var actions = await CountActionsAsync(
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M()
                {
                    var policy = new X509ChainPolicy();
                    policy.VerificationFlags = "bad";
                }
            }
            """,
            "policy.VerificationFlags = \"bad\"");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheCompoundAssignmentIsAnExpressionValue()
    {
        var actions = await CountActionsAsync(
            """
            using System.Security.Cryptography.X509Certificates;
            class C
            {
                void M()
                {
                    var policy = new X509ChainPolicy();
                    _ = policy.VerificationFlags |= X509VerificationFlags.AllowUnknownCertificateAuthority;
                }
            }
            """,
            "policy.VerificationFlags |= X509VerificationFlags.AllowUnknownCertificateAuthority");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheAssignedMemberIsAField()
    {
        var actions = await CountActionsAsync(
            """
            class C
            {
                private int VerificationFlags;

                void M()
                {
                    VerificationFlags = 42;
                }
            }
            """,
            "VerificationFlags = 42");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheAssignedPropertyBelongsToAnotherType()
    {
        var actions = await CountActionsAsync(
            """
            class Other
            {
                public int VerificationFlags { get; set; }
            }

            class C
            {
                void M(Other other)
                {
                    other.VerificationFlags = 42;
                }
            }
            """,
            "other.VerificationFlags = 42");

        Assert.Equal(0, actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task NoFix_WhenTheAssignedPropertyHasAnotherName()
    {
        var actions = await CountActionsAsync(
            """
            class Other
            {
                public int Flags { get; set; }
            }

            class C
            {
                void M(Other other)
                {
                    other.Flags = 42;
                }
            }
            """,
            "other.Flags = 42");

        Assert.Equal(0, actions);
    }

    private static async Task<int> CountActionsAsync(string source, string assignmentText)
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

        var assignment = root.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .First(candidate => candidate.ToString().Contains(assignmentText, System.StringComparison.Ordinal));
        var diagnostic = Diagnostic.Create(Rule, assignment.GetLocation());
        var actions = new List<CodeAction>();
        await new ChainVerificationFlagsCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        return actions.Count;
    }
}
