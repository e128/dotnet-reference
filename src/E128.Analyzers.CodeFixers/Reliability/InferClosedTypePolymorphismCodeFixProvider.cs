using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(InferClosedTypePolymorphismCodeFixProvider))]
[Shared]
public sealed class InferClosedTypePolymorphismCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [InferClosedTypePolymorphismAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        var serializerTypes = MetadataTypes.Find(
            semanticModel.Compilation,
            InferClosedTypePolymorphismAnalyzer.JsonSerializerMetadataName);
        if (InferClosedTypePolymorphismAnalyzer.TryMatch(invocation, semanticModel, serializerTypes, context.CancellationToken) is not { } match
            || match.FixKind is InferClosedTypePolymorphismAnalyzer.OptionsFixKind.ReportOnly
            || !InferClosedTypePolymorphismAnalyzer.HasRemedy(semanticModel.Compilation))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Set InferClosedTypePolymorphism",
            nameof(InferClosedTypePolymorphismCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, match)));
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        InferClosedTypePolymorphismAnalyzer.ClosedMatch match)
    {
        var newRoot = root;
        if (match.FixKind is InferClosedTypePolymorphismAnalyzer.OptionsFixKind.InsertOptions)
        {
            newRoot = root.ReplaceNode(match.Invocation, InsertOptions(match.Invocation));
        }
        else if (match.FixKind is InferClosedTypePolymorphismAnalyzer.OptionsFixKind.FlipToTrue
                 && match.ExistingAssignment is { } assignment)
        {
            newRoot = root.ReplaceNode(
                assignment,
                assignment.WithRight(SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression)));
        }
        else if (match.FixKind is InferClosedTypePolymorphismAnalyzer.OptionsFixKind.AddAssignment)
        {
            newRoot = AddAssignment(root, match);
        }

        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, "System.Text.Json"));
    }

    private static InvocationExpressionSyntax InsertOptions(InvocationExpressionSyntax invocation)
    {
        var options = SyntaxFactory.ParseExpression(
            "new JsonSerializerOptions { InferClosedTypePolymorphism = true }");
        var argument = SyntaxFactory.Argument(
            SyntaxFactory.NameColon(SyntaxFactory.IdentifierName("options")),
            default,
            options);
        return invocation.WithArgumentList(
            invocation.ArgumentList.WithArguments(
                invocation.ArgumentList.Arguments.Add(argument)));
    }

    private static SyntaxNode AddAssignment(
        SyntaxNode root,
        InferClosedTypePolymorphismAnalyzer.ClosedMatch match)
    {
        var assignment = SyntaxFactory.AssignmentExpression(
            SyntaxKind.SimpleAssignmentExpression,
            SyntaxFactory.IdentifierName(InferClosedTypePolymorphismAnalyzer.PropertyName),
            SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression));
        if (match.OptionsCreation is not { } optionsCreation)
        {
            return root;
        }

        var expressions = new List<ExpressionSyntax>((optionsCreation.Initializer?.Expressions.Count ?? 0) + 1);
        if (optionsCreation.Initializer is not null)
        {
            expressions.AddRange(optionsCreation.Initializer.Expressions);
        }

        expressions.Add(assignment);
        var newInitializer = SyntaxFactory.InitializerExpression(
            SyntaxKind.ObjectInitializerExpression,
            SyntaxFactory.SeparatedList(expressions));
        BaseObjectCreationExpressionSyntax newCreation = optionsCreation is ObjectCreationExpressionSyntax objectCreation
            ? objectCreation.WithInitializer(newInitializer)
            : ((ImplicitObjectCreationExpressionSyntax)optionsCreation).WithInitializer(newInitializer);
        return root.ReplaceNode(optionsCreation, newCreation);
    }
}
