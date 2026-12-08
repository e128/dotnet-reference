using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128321: replaces the null expression with <c lang="csharp">Task.CompletedTask</c>
///     or <c lang="csharp">Task.FromResult&lt;T&gt;</c>. The fix declines a result type that a
///     nullable-enabled context forbids from holding null, because no value of that type exists
///     to put into the task.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(NullTaskReturnCodeFixProvider))]
[Shared]
public sealed class NullTaskReturnCodeFixProvider : E128CodeFixProviderBase
{
    private const string TaskMetadataName = "System.Threading.Tasks.Task";

    public override ImmutableArray<string> FixableDiagnosticIds => [NullTaskReturnAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not ExpressionSyntax expression)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || BuildReplacement(semanticModel, expression, context.CancellationToken) is not { } replacement)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Return a completed task instead of null",
            nameof(NullTaskReturnCodeFixProvider),
            cancellationToken => ReplaceAsync(context.Document, expression, replacement, cancellationToken));
    }

    private static string? BuildReplacement(
        SemanticModel semanticModel,
        ExpressionSyntax expression,
        CancellationToken cancellationToken)
    {
        var typeInfo = semanticModel.GetTypeInfo(expression, cancellationToken);
        if ((typeInfo.ConvertedType ?? typeInfo.Type) is not INamedTypeSymbol taskType
            || semanticModel.Compilation.GetTypeByMetadataName(TaskMetadataName) is not { } task)
        {
            return null;
        }

        var position = expression.SpanStart;
        var taskName = task.ToMinimalDisplayString(semanticModel, position);
        if (TaskTypes.IsNonGenericTask(taskType))
        {
            return taskName + ".CompletedTask";
        }

        if (!TaskTypes.IsGenericTask(taskType))
        {
            return null;
        }

        var result = taskType.TypeArguments[0];
        if (result is { IsValueType: false, NullableAnnotation: NullableAnnotation.NotAnnotated })
        {
            return null;
        }

        var value = result.IsReferenceType ? "null" : "default";
        return taskName + ".FromResult<" + result.ToMinimalDisplayString(semanticModel, position) + ">(" + value + ")";
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        ExpressionSyntax expression,
        string replacementText,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory.ParseExpression(replacementText).WithTriviaFrom(expression);
        return document.WithSyntaxRoot(root.ReplaceNode(expression, replacement));
    }
}
