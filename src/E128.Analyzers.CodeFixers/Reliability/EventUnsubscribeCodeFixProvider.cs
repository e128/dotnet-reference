using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128176: appends the unsubscribe statement for the reported subscription to
///     each dispose method that the subscriber type declares.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(EventUnsubscribeCodeFixProvider))]
[Shared]
public sealed class EventUnsubscribeCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [EventSubscriptionLeakAnalyzer.DiagnosticId];

    /// <summary>
    ///     Returns null. Two subscriptions in one type each replace the same dispose method body,
    ///     and the batch fix-all merge cannot combine two insertions at the same position.
    /// </summary>
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not AssignmentExpressionSyntax subscription
            || !subscription.IsKind(SyntaxKind.AddAssignmentExpression)
            || ResolveSubscriptionShape(subscription) is not { } shape)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || !TryResolveSymbols(shape.EventAccess, shape.SubscriberType, semanticModel, context.CancellationToken))
        {
            return;
        }

        var unsubscribeText = ParseUnsubscribeText(shape.EventAccess, subscription.Right);

        if (root.ReplaceNodes(
                shape.DisposeMethods,
                (original, _) => original.Body is not { } body
                    ? original
                    : original.WithBody(AppendUnsubscribe(body, unsubscribeText)))
            is not { } newRoot)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Unsubscribe in the dispose methods",
            nameof(EventUnsubscribeCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static (MemberAccessExpressionSyntax EventAccess, TypeDeclarationSyntax SubscriberType, List<MethodDeclarationSyntax> DisposeMethods)? ResolveSubscriptionShape(
        AssignmentExpressionSyntax subscription)
    {
        if (subscription.Left is not MemberAccessExpressionSyntax eventAccess
            || !IsSimpleHandler(subscription.Right)
            || subscription.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } subscriberType
            || CollectDisposeMethods(subscriberType) is not { Count: > 0 } disposeMethods)
        {
            return null;
        }

        return (eventAccess, subscriberType, disposeMethods);
    }

    private static bool TryResolveSymbols(
        MemberAccessExpressionSyntax eventAccess,
        TypeDeclarationSyntax subscriberType,
        SemanticModel semanticModel,
        CancellationToken token)
    {
        return semanticModel.GetSymbolInfo(eventAccess, token).Symbol is IEventSymbol
               && semanticModel.GetSymbolInfo(eventAccess.Expression, token).Symbol is IFieldSymbol { IsStatic: false } publisherField
               && semanticModel.GetDeclaredSymbol(subscriberType, token) is INamedTypeSymbol subscriber
               && SymbolEqualityComparer.Default.Equals(publisherField.ContainingType, subscriber);
    }

    private static string ParseUnsubscribeText(MemberAccessExpressionSyntax eventAccess, ExpressionSyntax handler)
    {
        return eventAccess.WithoutTrivia().ToFullString() + " -= " + handler.WithoutTrivia().ToFullString() + ";";
    }

    /// <summary>
    ///     True when the handler is an identifier or a member access on this. A lambda body is not
    ///     an expression the fix can name, so the fix offers nothing for it.
    /// </summary>
    private static bool IsSimpleHandler(ExpressionSyntax handler)
    {
        return handler is IdentifierNameSyntax
            or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax };
    }

    private static List<MethodDeclarationSyntax> CollectDisposeMethods(TypeDeclarationSyntax subscriberType)
    {
        var methods = new List<MethodDeclarationSyntax>();

        foreach (var member in subscriberType.Members)
        {
            if (member is MethodDeclarationSyntax method
                && method.Body is not null
                && !method.Modifiers.Any(SyntaxKind.StaticKeyword)
                && IsDisposeName(method.Identifier.ValueText))
            {
                methods.Add(method);
            }
        }

        return methods;
    }

    private static bool IsDisposeName(string name)
    {
        return string.Equals(name, "Dispose", StringComparison.Ordinal)
            || string.Equals(name, "DisposeAsync", StringComparison.Ordinal)
            || string.Equals(name, "DisposeAsyncCore", StringComparison.Ordinal);
    }

    /// <summary>
    ///     Inserts the unsubscribe statement before a trailing return statement, or after the last
    ///     statement otherwise. The statement takes the indentation of its neighbor and a trailing
    ///     line feed.
    /// </summary>
    private static BlockSyntax AppendUnsubscribe(BlockSyntax body, string unsubscribeText)
    {
        var statements = body.Statements;
        var index = statements.Count;

        if (index > 0 && statements[index - 1] is ReturnStatementSyntax)
        {
            index--;
        }

        var unsubscribe = SyntaxFactory
            .ParseStatement(unsubscribeText)
            .WithLeadingTrivia(InsertionIndent(statements, index, body))
            .WithTrailingTrivia(SyntaxFactory.TriviaList(SyntaxFactory.ElasticLineFeed))
            .WithAdditionalAnnotations(Formatter.Annotation);

        return body.WithStatements(statements.Insert(index, unsubscribe));
    }

    private static SyntaxTriviaList InsertionIndent(
        SyntaxList<StatementSyntax> statements,
        int index,
        BlockSyntax body)
    {
        var source = index < statements.Count
            ? statements[index].GetLeadingTrivia()
            : body.CloseBraceToken.LeadingTrivia;

        return FixSyntax.TrailingWhitespace(source);
    }
}
