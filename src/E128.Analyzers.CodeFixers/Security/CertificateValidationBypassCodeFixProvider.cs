using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128156: removes an accepting certificate validation callback. The assignment
///     form drops the initializer entry or the statement, and the <c lang="csharp">SslStream</c> form
///     drops the callback argument.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CertificateValidationBypassCodeFixProvider))]
[Shared]
public sealed class CertificateValidationBypassCodeFixProvider : E128CodeFixProviderBase
{
    private const string CallbackParameterName = "userCertificateValidationCallback";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [HttpClientCertificateBypassAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan);

        if (node is AssignmentExpressionSyntax assignment && IsRemovableAssignment(assignment))
        {
            CodeFixRegistration.Register(
                context,
                diagnostic,
                "Remove the accepting callback",
                nameof(CertificateValidationBypassCodeFixProvider),
                ct => RemoveAssignmentAsync(context.Document, assignment, ct));
            return;
        }

        if (node is BaseObjectCreationExpressionSyntax creation &&
            await FindCallbackArgumentAsync(context.Document, creation, context.CancellationToken).ConfigureAwait(false) is { } argument)
        {
            CodeFixRegistration.Register(
                context,
                diagnostic,
                "Remove the accepting callback",
                nameof(CertificateValidationBypassCodeFixProvider),
                ct => RemoveArgumentAsync(context.Document, creation, argument, ct));
        }
    }

    internal static bool CanRemoveStatement(StatementSyntax statement)
    {
        return FixSyntax.IsInStatementList(statement)
               && !HasDirectiveTrivia(statement.GetLeadingTrivia())
               && !HasDirectiveTrivia(statement.GetTrailingTrivia());
    }

    private static bool HasDirectiveTrivia(SyntaxTriviaList trivia)
    {
        foreach (var item in trivia)
        {
            if (item.IsDirective)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsRemovableAssignment(AssignmentExpressionSyntax assignment)
    {
        return assignment.Parent switch
        {
            ExpressionStatementSyntax statement => CanRemoveStatement(statement),
            InitializerExpressionSyntax => true,
            _ => false
        };
    }

    private static async Task<ArgumentSyntax?> FindCallbackArgumentAsync(
        Document document,
        BaseObjectCreationExpressionSyntax creation,
        CancellationToken cancellationToken)
    {
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (semanticModel?.GetOperation(creation, cancellationToken) is not IObjectCreationOperation operation)
        {
            return null;
        }

        foreach (var argument in operation.Arguments)
        {
            if (argument.Parameter is { } parameter
                && string.Equals(parameter.Name, CallbackParameterName, System.StringComparison.Ordinal)
                && argument.Syntax is ArgumentSyntax syntax)
            {
                return syntax;
            }
        }

        return null;
    }

    private static async Task<Document> RemoveAssignmentAsync(
        Document document,
        AssignmentExpressionSyntax assignment,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        if (assignment.Parent is ExpressionStatementSyntax statement)
        {
            var newRoot = root.RemoveNode(statement, SyntaxRemoveOptions.KeepNoTrivia);
            return newRoot is null ? document : document.WithSyntaxRoot(newRoot);
        }

        if (assignment.Parent is not InitializerExpressionSyntax initializer)
        {
            return document;
        }

        var remaining = initializer.Expressions.Remove(assignment);

        if (remaining.Count is 0 && initializer.Parent is BaseObjectCreationExpressionSyntax creation)
        {
            var replacement = RemoveEmptyInitializer(creation);
            return document.WithSyntaxRoot(root.ReplaceNode(creation, replacement));
        }

        var newInitializer = initializer.WithExpressions(remaining).WithAdditionalAnnotations(Formatter.Annotation);
        return document.WithSyntaxRoot(root.ReplaceNode(initializer, newInitializer));
    }

    private static BaseObjectCreationExpressionSyntax RemoveEmptyInitializer(
        BaseObjectCreationExpressionSyntax creation)
    {
        var lastBeforeArguments = creation switch
        {
            ObjectCreationExpressionSyntax explicitCreation => explicitCreation.Type.GetLastToken(),
            ImplicitObjectCreationExpressionSyntax implicitCreation => implicitCreation.NewKeyword,
            _ => default
        };

        var stripped = creation.ReplaceToken(
            lastBeforeArguments,
            lastBeforeArguments.WithTrailingTrivia(SyntaxFactory.TriviaList()));
        var withArguments = stripped.WithInitializer(null);

        var argumentList = withArguments.ArgumentList ?? SyntaxFactory.ArgumentList();
        withArguments = withArguments.WithArgumentList(
            argumentList.WithOpenParenToken(
                argumentList.OpenParenToken.WithLeadingTrivia(SyntaxFactory.TriviaList())));

        return withArguments
            .WithTrailingTrivia(SyntaxFactory.TriviaList())
            .WithAdditionalAnnotations(Formatter.Annotation);
    }

    private static async Task<Document> RemoveArgumentAsync(
        Document document,
        BaseObjectCreationExpressionSyntax creation,
        ArgumentSyntax argument,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || creation.ArgumentList is null)
        {
            return document;
        }

        var newArguments = creation.ArgumentList.Arguments.Remove(argument);
        var newCreation = creation
            .WithArgumentList(creation.ArgumentList.WithArguments(newArguments))
            .WithAdditionalAnnotations(Formatter.Annotation);

        return document.WithSyntaxRoot(root.ReplaceNode(creation, newCreation));
    }
}
