using System;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

internal static class CacheFileAtomicWriteSupport
{
    private const int MoveParameterCount = 3;

    private const int MoveOverwriteParameterIndex = 2;

    internal static bool HasAtomicMoveApi(Compilation compilation)
    {
        if (compilation.GetTypeByMetadataName("System.IO.File") is not { } file
            || compilation.GetTypeByMetadataName("System.IO.FileInfo") is null
            || compilation.GetTypeByMetadataName("System.IO.Path") is null)
        {
            return false;
        }

        foreach (var move in file.GetMembers("Move").OfType<IMethodSymbol>())
        {
            if (move.Parameters.Length is MoveParameterCount
                && move.Parameters[MoveOverwriteParameterIndex].Type.SpecialType is SpecialType.System_Boolean)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsSimplePathExpression(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case IdentifierNameSyntax or ThisExpressionSyntax:
                    return true;
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    break;
                case MemberAccessExpressionSyntax memberAccess:
                    current = memberAccess.Expression;
                    break;
                default:
                    return false;
            }
        }
    }

    internal static SyntaxNode? FindContainingMember(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return ancestor;
            }

            if (ancestor is TypeDeclarationSyntax)
            {
                return null;
            }
        }

        return null;
    }

    internal static bool HasReadOrCatch(
        SyntaxNode member,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (member.DescendantNodes().OfType<CatchClauseSyntax>().Any())
        {
            return true;
        }

        foreach (var invocation in member.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
                && TypeSymbols.IsNamed(method.ContainingType, "File", "System.IO")
                && (FileReadMethods.Contains(method.Name)
                    || string.Equals(method.Name, "Exists", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    internal static SyntaxList<StatementSyntax> GetStatements(SyntaxNode? parent)
    {
        return parent switch
        {
            BlockSyntax block => block.Statements,
            SwitchSectionSyntax section => section.Statements,
            _ => default
        };
    }

    internal static bool IsOnlySerializeUse(
        SyntaxNode scope,
        VariableDeclaratorSyntax declarator,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol stream
               && ContainsSerializationUsing(scope, stream, semanticModel, cancellationToken);
    }

    internal static bool HasLaterReference(
        SyntaxList<StatementSyntax> statements,
        int startIndex,
        ILocalSymbol? stream,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (stream is null)
        {
            return true;
        }

        for (var index = startIndex; index < statements.Count; index++)
        {
            if (ReferencesSymbol(statements[index], stream, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasDirectiveOrComment(SyntaxNode node)
    {
        if (node.ContainsDirectives)
        {
            return true;
        }

        foreach (var trivia in node.DescendantTrivia(descendIntoTrivia: true))
        {
            if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsSerializationUsing(
        SyntaxNode scope,
        ILocalSymbol stream,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
                && CacheFileWrittenInPlaceAnalyzer.IsSerializationCall(method)
                && ReferencesSymbol(invocation, stream, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ReferencesSymbol(
        SyntaxNode node,
        ISymbol symbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in node.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    symbol))
            {
                return true;
            }
        }

        return false;
    }
}
