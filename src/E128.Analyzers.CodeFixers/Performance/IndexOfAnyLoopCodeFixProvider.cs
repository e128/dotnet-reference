using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(IndexOfAnyLoopCodeFixProvider))]
[Shared]
public sealed class IndexOfAnyLoopCodeFixProvider : E128CodeFixProviderBase
{
    private const int MaxCharCode = char.MaxValue;

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [IndexOfAnyLoopAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan) is not ForStatementSyntax forStatement)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        if (IndexOfAnyLoopAnalyzer.TryMatch(forStatement, semanticModel, context.CancellationToken) is not { } match
            || match.Block is null
            || !IndexOfAnyLoopAnalyzer.HasRemedy(semanticModel.Compilation, match.RemedyName))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use MemoryExtensions." + match.RemedyName,
            nameof(IndexOfAnyLoopCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, forStatement, match, semanticModel)));
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        ForStatementSyntax forStatement,
        IndexOfAnyLoopAnalyzer.SearchMatch match,
        SemanticModel semanticModel)
    {
        if (match.Block is not { } block)
        {
            return document;
        }

        var receiver = BuildReceiver(match.Receiver, semanticModel);
        string call;
        if (match.Kind is IndexOfAnyLoopAnalyzer.SearchKind.WhiteSpace)
        {
            call = receiver + ".IndexOfAnyExceptWhiteSpace()";
        }
        else if (match.Low is { } low && match.High is { } high
                 && FormatBound(low, semanticModel) is { } lowText
                 && FormatBound(high, semanticModel) is { } highText)
        {
            call = receiver + ".IndexOfAnyInRange(" + lowText + ", " + highText + ")";
        }
        else
        {
            return document;
        }

        var replacement = SyntaxFactory.ParseStatement("return " + call + ";").WithTriviaFrom(forStatement);
        var statements = block.Statements.RemoveAt(match.StatementIndex + 1);
        statements = statements.Replace(statements[match.StatementIndex], replacement);
        var newRoot = root.ReplaceNode(block, block.WithStatements(statements));
        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, "System"));
    }

    private static string? FormatBound(ExpressionSyntax bound, SemanticModel semanticModel)
    {
        var type = semanticModel.GetTypeInfo(bound, default).Type;
        var text = bound.WithoutTrivia().ToString();
        if (type?.SpecialType is SpecialType.System_Char)
        {
            return text;
        }

        return semanticModel.GetConstantValue(bound, default) is { HasValue: true, Value: int value }
               && value is >= 0 and <= MaxCharCode
            ? "(char)(" + text + ")"
            : null;
    }

    private static string BuildReceiver(ExpressionSyntax receiver, SemanticModel semanticModel)
    {
        var type = semanticModel.GetTypeInfo(receiver, default).Type;
        var text = receiver.ToString();
        return type is null || type.SpecialType is SpecialType.System_String || type is IArrayTypeSymbol
            ? text + ".AsSpan()"
            : text;
    }
}
