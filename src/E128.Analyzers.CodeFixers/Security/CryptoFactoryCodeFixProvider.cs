using System;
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
///     Code fix for E128142: replaces a direct Managed or CNG creation with the abstract factory
///     call, keeping a key size or curve argument. A concretely typed declarator, a pass-through
///     to a concretely typed parameter, and a field or property target register no action,
///     because the factory returns the base type.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CryptoFactoryCodeFixProvider))]
[Shared]
public sealed class CryptoFactoryCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FipsDirectInstantiationAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not ObjectCreationExpressionSyntax creation)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel?.GetOperation(creation, context.CancellationToken) is not IObjectCreationOperation operation
            || operation.Type is not { } createdType
            || ResolveRepairableRewrite(creation, operation, createdType, semanticModel, context.CancellationToken)
                is not { } rewrite)
        {
            return;
        }

        var argumentText = rewrite.IsParameterless
            ? string.Empty
            : creation.ArgumentList?.Arguments.Count is 1
                ? creation.ArgumentList.Arguments[0].Expression.ToFullString()
                : string.Empty;

        CodeFixRegistration.Register(
            context,
            diagnostic,
            $"Use {rewrite.BaseTypeName}.{rewrite.FactoryMember}({argumentText})",
            nameof(CryptoFactoryCodeFixProvider),
            ct => ReplaceAsync(context.Document, creation, rewrite, argumentText, ct));
    }

    /// <summary>
    ///     True when the creation flows into a parameter whose type is the concrete type. The
    ///     factory returns the base type, so the call would stop compiling.
    /// </summary>
    private static CryptoFactoryRewrite? ResolveRepairableRewrite(
        ObjectCreationExpressionSyntax creation,
        IObjectCreationOperation operation,
        ITypeSymbol createdType,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (CryptoFactorySuggestion.ForCreation(createdType.Name, operation) is not { } rewrite
            || !rewrite.IsRepairable
            || creation.Initializer is not null
            || PassesThroughConcreteParameter(operation, createdType)
            || TargetsConcreteDeclarator(creation, createdType, semanticModel, cancellationToken)
            || TargetsFieldOrProperty(creation, semanticModel, cancellationToken))
        {
            return null;
        }

        return rewrite;
    }

    private static bool PassesThroughConcreteParameter(IObjectCreationOperation operation, ITypeSymbol createdType)
    {
        return operation.Parent is IArgumentOperation { Parameter.Type: { } parameterType }
               && SymbolEqualityComparer.Default.Equals(parameterType, createdType);
    }

    /// <summary>
    ///     True when a local declaration holds the creation with the concrete type. A var
    ///     declarator and a base-typed declarator accept the factory.
    /// </summary>
    private static bool TargetsConcreteDeclarator(
        ObjectCreationExpressionSyntax creation,
        ITypeSymbol createdType,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (creation.Parent is not EqualsValueClauseSyntax
            {
                Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration }
            })
        {
            return false;
        }

        if (declaration.Type is IdentifierNameSyntax identifier
            && string.Equals(identifier.Identifier.ValueText, "var", StringComparison.Ordinal))
        {
            return false;
        }

        return SymbolEqualityComparer.Default.Equals(
            semanticModel.GetTypeInfo(declaration.Type, cancellationToken).Type, createdType);
    }

    /// <summary>
    ///     True when the creation initializes a field or a property, or lands in an assignment to
    ///     one. The declared member keeps the concrete type after the rewrite.
    /// </summary>
    private static bool TargetsFieldOrProperty(
        ObjectCreationExpressionSyntax creation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        switch (creation.Parent)
        {
            case EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax }:
            case EqualsValueClauseSyntax
            {
                Parent: VariableDeclaratorSyntax
                {
                    Parent: VariableDeclarationSyntax { Parent: BaseFieldDeclarationSyntax }
                }
            }:
                return true;

            case AssignmentExpressionSyntax assignment:
                return semanticModel.GetSymbolInfo(assignment.Left, cancellationToken).Symbol
                    is IFieldSymbol or IPropertySymbol;

            default:
                return false;
        }
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        ObjectCreationExpressionSyntax creation,
        CryptoFactoryRewrite rewrite,
        string argumentText,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory
            .ParseExpression($"{rewrite.BaseTypeName}.{rewrite.FactoryMember}({argumentText})")
            .WithTriviaFrom(creation)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var replaced = root.ReplaceNode(creation, replacement);
        if (replaced is null)
        {
            return document;
        }

        var newRoot = UsingDirectives.AddIfMissing(replaced, FipsSymbolHelpers.Cryptography);

        return document.WithSyntaxRoot(newRoot);
    }
}
