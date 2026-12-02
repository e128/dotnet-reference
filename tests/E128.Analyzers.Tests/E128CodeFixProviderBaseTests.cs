using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class E128CodeFixProviderBaseTests
{
    private const string ProbeId = "PROBE001";

    private static readonly DiagnosticDescriptor ProbeRule = new(
        ProbeId,
        "Probe",
        "Probe",
        "Probe",
        DiagnosticSeverity.Warning,
        true);

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task RegisterNodeFix_UsesTheTieFlagToSelectTheInnermostNode(bool innermost, int expectedActions)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        using var workspace = new AdhocWorkspace();
        var document = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .AddDocument("Test.cs", SourceText.From("class C { void M(int x) { M(x); } }"));
        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);

        var argument = root.DescendantNodes().OfType<ArgumentSyntax>().Single();
        var diagnostic = Diagnostic.Create(ProbeRule, argument.Expression.GetLocation());
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);

        new TieProbe(innermost).Register(context, root);

        Assert.Equal(expectedActions, actions.Count);
    }

    private sealed class TieProbe : E128CodeFixProviderBase
    {
        private readonly bool _innermost;

        internal TieProbe(bool innermost)
        {
            _innermost = innermost;
        }

        public override ImmutableArray<string> FixableDiagnosticIds => [ProbeId];

        internal void Register(CodeFixContext context, SyntaxNode root)
        {
            RegisterNodeFix<IdentifierNameSyntax>(
                context,
                root,
                "Probe",
                "Probe",
                (_, _) => Task.FromResult(context.Document),
                _innermost);
        }
    }
}
