using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ThrowHelperDoesNotReturnCodeFixProvider))]
[Shared]
public sealed class ThrowHelperDoesNotReturnCodeFixProvider : E128CodeFixProviderBase
{
    private const string AttributeSuffix = "Attribute";

    public override ImmutableArray<string> FixableDiagnosticIds => [ThrowHelperWithoutDoesNotReturnAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                .FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { } method
            || method.Modifiers.Any(SyntaxKind.PartialKeyword)
            || method.Modifiers.Any(SyntaxKind.OverrideKeyword)
            || method.ExplicitInterfaceSpecifier is not null)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null
            || model.GetDeclaredSymbol(method, context.CancellationToken) is not IMethodSymbol symbol
            || InterfaceMembers.ImplementsMember(symbol)
            || FrameworkTypes.ResolveUnique(model.Compilation, ThrowHelperWithoutDoesNotReturnAnalyzer.DoesNotReturnMetadataName) is not { } attributeType)
        {
            return;
        }

        var attributeName = TrimAttributeSuffix(attributeType.ToMinimalDisplayString(model, method.Identifier.SpanStart));
        var updatedMethod = AddAttribute(method, attributeName);
        var newRoot = root.ReplaceNode(method, updatedMethod);
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Add [DoesNotReturn]",
            nameof(ThrowHelperDoesNotReturnCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static string TrimAttributeSuffix(string name)
    {
        return name.EndsWith(AttributeSuffix, System.StringComparison.Ordinal)
            ? name.Substring(0, name.Length - AttributeSuffix.Length)
            : name;
    }

    private static MethodDeclarationSyntax AddAttribute(MethodDeclarationSyntax method, string attributeName)
    {
        var attribute = SyntaxFactory.AttributeList(
                SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Attribute(SyntaxFactory.ParseName(attributeName))))
            .WithLeadingTrivia(method.GetLeadingTrivia())
            .WithTrailingTrivia(
                SyntaxFactory.LineFeed,
                SyntaxFactory.Whitespace(FixSyntax.MemberIndentation(method)));

        if (method.AttributeLists.Count is 0)
        {
            return method
                .WithLeadingTrivia(SyntaxFactory.TriviaList())
                .WithAttributeLists(SyntaxFactory.SingletonList(attribute));
        }

        var first = method.AttributeLists[0].WithLeadingTrivia(SyntaxFactory.TriviaList());
        return method.WithAttributeLists(
            method.AttributeLists.Replace(method.AttributeLists[0], first).Insert(0, attribute));
    }
}
