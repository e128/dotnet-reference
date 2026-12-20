using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(StringBuilderMoveChunksCodeFixProvider))]
[Shared]
public sealed class StringBuilderMoveChunksCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [StringBuilderMoveChunksAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan) is not LocalDeclarationStatementSyntax declaration
            || declaration.Parent is not BlockSyntax)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        var types = MetadataTypes.Find(semanticModel.Compilation, StringBuilderMoveChunksAnalyzer.StringBuilderMetadataName);
        if (StringBuilderMoveChunksAnalyzer.TryMatch(declaration, semanticModel, types, context.CancellationToken) is not { } match
            || !StringBuilderMoveChunksAnalyzer.HasRemedy(semanticModel.Compilation))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use StringBuilder.MoveChunks",
            nameof(StringBuilderMoveChunksCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, match, semanticModel, context.CancellationToken)));
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        StringBuilderMoveChunksAnalyzer.MoveChunksMatch match,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (match.Declaration.Parent is not BlockSyntax block
            || match.Declaration.Declaration.Variables.Count is not 1
            || match.Declaration.Declaration.Variables[0].Initializer is not { Value: { } originalValue })
        {
            return document;
        }

        var declarator = match.Declaration.Declaration.Variables[0];
        if (semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local)
        {
            return document;
        }

        var typeName = local.Type
            .WithNullableAnnotation(NullableAnnotation.None)
            .ToMinimalDisplayString(semanticModel, declarator.SpanStart);
        if (typeName.Length is 0)
        {
            return document;
        }

        var source = match.Source.ToString();
        var moveCall = SyntaxFactory.ParseExpression(typeName + ".MoveChunks(" + source + ")");
        var newDeclarator = declarator.ReplaceNode(originalValue, moveCall.WithTriviaFrom(originalValue));
        var newDeclaration = match.Declaration.WithDeclaration(
            match.Declaration.Declaration.ReplaceNode(declarator, newDeclarator));
        var clearIndex = block.Statements.IndexOf(match.ClearStatement);
        var statements = block.Statements.Replace(match.Declaration, newDeclaration).RemoveAt(clearIndex);
        return document.WithSyntaxRoot(root.ReplaceNode(block, block.WithStatements(statements)));
    }
}
