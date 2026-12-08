using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128319: adds <c lang="csharp">System.IAsyncDisposable</c> to the base list and
///     an explicit <c lang="csharp">System.IAsyncDisposable.DisposeAsync</c> that forwards to the
///     existing <c lang="csharp">Task DisposeAsync()</c>. The fix declines an interface, a type with
///     no members, and a type whose obsolete implementation is explicit or inherited. Each of those
///     needs a design decision.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ObsoleteVsThreadingAsyncDisposableCodeFixProvider))]
[Shared]
public sealed class ObsoleteVsThreadingAsyncDisposableCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Also implement System.IAsyncDisposable";

    private const string ValueTaskMetadataName = "System.Threading.Tasks.ValueTask";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ObsoleteVsThreadingAsyncDisposableAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<SimpleBaseTypeSyntax>() is not { Parent: BaseListSyntax { Parent: TypeDeclarationSyntax declaration } }
            || !IsClassOrStruct(declaration)
            || declaration.Members.Count is 0)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return;
        }

        var names = ResolveNames(semanticModel, declaration, context.CancellationToken);
        if (names is not { } resolved)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(ObsoleteVsThreadingAsyncDisposableCodeFixProvider),
            cancellationToken => FixAsync(context.Document, declaration, resolved.Bcl, resolved.ValueTask, cancellationToken));
    }

    private static bool IsClassOrStruct(TypeDeclarationSyntax declaration)
    {
        return declaration.Kind() is SyntaxKind.ClassDeclaration
            or SyntaxKind.StructDeclaration
            or SyntaxKind.RecordDeclaration
            or SyntaxKind.RecordStructDeclaration;
    }

    private static (string Bcl, string ValueTask)? ResolveNames(
        SemanticModel semanticModel,
        TypeDeclarationSyntax declaration,
        CancellationToken cancellationToken)
    {
        var compilation = semanticModel.Compilation;
        var vsThreading = compilation.GetTypeByMetadataName(ObsoleteVsThreadingAsyncDisposableAnalyzer.VsThreadingMetadataName);
        var bcl = compilation.GetTypeByMetadataName(ObsoleteVsThreadingAsyncDisposableAnalyzer.BclMetadataName);
        var valueTask = compilation.GetTypeByMetadataName(ValueTaskMetadataName);
        if (vsThreading is null || bcl is null || valueTask is null)
        {
            return null;
        }

        if (semanticModel.GetDeclaredSymbol(declaration, cancellationToken) is not INamedTypeSymbol declared)
        {
            return null;
        }

        var interfaceMethod = vsThreading.GetMembers("DisposeAsync")
            .OfType<IMethodSymbol>()
            .FirstOrDefault(static method => method.Parameters.IsEmpty);
        if (interfaceMethod is null
            || declared.FindImplementationForInterfaceMember(interfaceMethod) is not IMethodSymbol implementation
            || !implementation.ExplicitInterfaceImplementations.IsEmpty
            || !SymbolEqualityComparer.Default.Equals(implementation.ContainingType.OriginalDefinition, declared.OriginalDefinition))
        {
            return null;
        }

        var position = declaration.SpanStart;
        return (bcl.ToMinimalDisplayString(semanticModel, position), valueTask.ToMinimalDisplayString(semanticModel, position));
    }

    private static async Task<Document> FixAsync(
        Document document,
        TypeDeclarationSyntax declaration,
        string bclName,
        string valueTaskName,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || declaration.BaseList is not { } baseList)
        {
            return document;
        }

        var nodesAndTokens = baseList.Types.GetWithSeparators();
        var lastIndex = nodesAndTokens.Count - 1;
        if (nodesAndTokens[lastIndex].AsNode() is not BaseTypeSyntax last)
        {
            return document;
        }

        var trimmedLast = last.WithoutTrailingTrivia();
        var added = SyntaxFactory.SimpleBaseType(SyntaxFactory.ParseTypeName(bclName))
            .WithTrailingTrivia(last.GetTrailingTrivia());
        var comma = SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space);
        var updated = nodesAndTokens.Replace(nodesAndTokens[lastIndex], trimmedLast).Add(comma).Add(added);
        var newBaseList = baseList.WithTypes(SyntaxFactory.SeparatedList<BaseTypeSyntax>(updated));

        var lastMember = declaration.Members.Last();
        var indent = FixSyntax.MemberIndentation(lastMember);
        var lineBreak = FixSyntax.LineBreak(lastMember);
        var memberText = lineBreak
                         + indent + valueTaskName + " " + bclName + ".DisposeAsync()" + lineBreak
                         + indent + "{" + lineBreak
                         + indent + "    return new " + valueTaskName + "(DisposeAsync());" + lineBreak
                         + indent + "}" + lineBreak;
        var member = SyntaxFactory.ParseMemberDeclaration(memberText);
        if (member is null)
        {
            return document;
        }

        var newDeclaration = declaration
            .WithBaseList(newBaseList)
            .WithMembers(declaration.Members.Add(member));
        return document.WithSyntaxRoot(root.ReplaceNode(declaration, newDeclaration));
    }
}
