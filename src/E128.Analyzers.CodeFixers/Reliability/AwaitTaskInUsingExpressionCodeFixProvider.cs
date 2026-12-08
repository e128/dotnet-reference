using System;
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
///     Code fix for E128299: adds <c lang="csharp">await</c> to the using expression or to the
///     variable initializer. The fix never changes a method signature, so it offers no action unless
///     the enclosing method, local function, or lambda is already async and an await is legal at the
///     position. It also declines an expression that is already awaited, a declaration that names a
///     task type, and an implicitly typed local that the code reads as a task.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AwaitTaskInUsingExpressionCodeFixProvider))]
[Shared]
public sealed class AwaitTaskInUsingExpressionCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Await the task";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [AwaitTaskInUsingExpressionAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not ExpressionSyntax expression
            || expression is AwaitExpressionSyntax
            || !CanAwaitAt(expression))
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null || !IsSafeToAwait(expression, semanticModel, context.CancellationToken))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(AwaitTaskInUsingExpressionCodeFixProvider),
            ct => ApplyFixAsync(context.Document, expression, ct));
    }

    private static bool CanAwaitAt(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is LockStatementSyntax or QueryExpressionSyntax)
            {
                return false;
            }

            if (TryReadFunction(ancestor, out var isAsync))
            {
                return isAsync && !IsInsideUnsafeScope(node);
            }
        }

        return false;
    }

    private static bool TryReadFunction(SyntaxNode node, out bool isAsync)
    {
        switch (node)
        {
            case MethodDeclarationSyntax method:
                isAsync = method.Modifiers.Any(SyntaxKind.AsyncKeyword);
                return true;
            case LocalFunctionStatementSyntax local:
                isAsync = local.Modifiers.Any(SyntaxKind.AsyncKeyword);
                return true;
            case AnonymousFunctionExpressionSyntax lambda:
                isAsync = lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword);
                return true;
            case BaseMethodDeclarationSyntax or AccessorDeclarationSyntax:
                isAsync = false;
                return true;
            default:
                isAsync = false;
                return false;
        }
    }

    private static bool IsInsideUnsafeScope(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (IsUnsafeScope(ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUnsafeScope(SyntaxNode node)
    {
        return node switch
        {
            UnsafeStatementSyntax => true,
            BaseTypeDeclarationSyntax type => type.Modifiers.Any(SyntaxKind.UnsafeKeyword),
            BaseMethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.UnsafeKeyword),
            LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.UnsafeKeyword),
            BasePropertyDeclarationSyntax property => property.Modifiers.Any(SyntaxKind.UnsafeKeyword),
            BaseFieldDeclarationSyntax field => field.Modifiers.Any(SyntaxKind.UnsafeKeyword),
            _ => false
        };
    }

    private static bool IsSafeToAwait(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (expression.Parent is UsingStatementSyntax)
        {
            return true;
        }

        if (expression.Parent?.Parent is not VariableDeclaratorSyntax declarator
            || declarator.Parent is not VariableDeclarationSyntax declaration)
        {
            return false;
        }

        return declaration.Type.IsVar
            ? !IsReadAfterDeclaration(declarator, declaration, semanticModel, cancellationToken)
            : IsResultAssignable(expression, declaration, semanticModel, cancellationToken);
    }

    private static bool IsResultAssignable(
        ExpressionSyntax expression,
        VariableDeclarationSyntax declaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var declared = semanticModel.GetTypeInfo(declaration.Type, cancellationToken).Type;
        var taskType = semanticModel.GetTypeInfo(expression, cancellationToken).Type;
        if (declared is null
            || declared.TypeKind is TypeKind.Error
            || !AwaitTaskInUsingExpressionAnalyzer.TryGetDisposableResult(taskType, out var result))
        {
            return false;
        }

        return semanticModel.Compilation.ClassifyConversion(result, declared).IsImplicit;
    }

    private static bool IsReadAfterDeclaration(
        VariableDeclaratorSyntax declarator,
        VariableDeclarationSyntax declaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var scope = declaration.Parent switch
        {
            UsingStatementSyntax usingStatement => (SyntaxNode?)usingStatement.Statement,
            LocalDeclarationStatementSyntax statement => statement.Parent,
            _ => null
        };

        if (scope is null
            || semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local)
        {
            return true;
        }

        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (string.Equals(identifier.Identifier.ValueText, local.Name, StringComparison.Ordinal)
                && SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    local))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        ExpressionSyntax expression,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var bare = expression.WithoutTrivia();
        var operand = NeedsParentheses(expression)
            ? SyntaxFactory.ParenthesizedExpression(bare)
            : bare;

        var awaited = FixSyntax.Await(operand).WithTriviaFrom(expression);

        return document.WithSyntaxRoot(root.ReplaceNode(expression, awaited));
    }

    private static bool NeedsParentheses(ExpressionSyntax expression)
    {
        var isPrimary = expression is IdentifierNameSyntax
            or InvocationExpressionSyntax
            or ElementAccessExpressionSyntax
            or ParenthesizedExpressionSyntax
            or ThisExpressionSyntax
            || expression.IsKind(SyntaxKind.SimpleMemberAccessExpression);

        return !isPrimary;
    }
}
