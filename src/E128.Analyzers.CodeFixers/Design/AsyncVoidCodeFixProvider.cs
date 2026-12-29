using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Design;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AsyncVoidCodeFixProvider))]
[Shared]
public sealed class AsyncVoidCodeFixProvider : E128CodeFixProviderBase
{
    private const string TaskTypeName = "Task";
    private const string TaskNamespace = "System.Threading.Tasks";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [AsyncVoidAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan);

        var method = node.FirstAncestorOrSelf<MethodDeclarationSyntax>();
        if (method is null)
        {
            return;
        }

        if (method.Modifiers.Any(SyntaxKind.OverrideKeyword) || method.ExplicitInterfaceSpecifier is not null)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (!CanRetype(semanticModel, method, context.CancellationToken))
        {
            return;
        }

        CodeFixRegistration.Register(context, diagnostic, "Change return type to Task", nameof(AsyncVoidCodeFixProvider), _ => Task.FromResult(ApplyFix(context.Document, root, method)));
    }

    internal static bool CanRetype(SemanticModel? semanticModel, MethodDeclarationSyntax method, CancellationToken cancellationToken)
    {
        return semanticModel?.GetDeclaredSymbol(method, cancellationToken) is IMethodSymbol symbol
            && !InterfaceMembers.Implements(symbol);
    }

    private static Document ApplyFix(Document document, SyntaxNode root, MethodDeclarationSyntax method)
    {
        var taskType = SyntaxFactory.IdentifierName(TaskTypeName)
            .WithTriviaFrom(method.ReturnType);

        var newMethod = method.WithReturnType(taskType);
        var newRoot = root.ReplaceNode(method, newMethod);

        newRoot = UsingDirectives.AddIfMissing(newRoot, TaskNamespace);

        return document.WithSyntaxRoot(newRoot);
    }
}
