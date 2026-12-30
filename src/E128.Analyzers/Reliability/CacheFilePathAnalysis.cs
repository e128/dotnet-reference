using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

internal static class CacheFilePathAnalysis
{
    private static readonly ImmutableHashSet<string> TempPathMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetTempPath",
        "GetTempFileName",
        "GetRandomFileName");

    internal static ExpressionSyntax? GetPathExpression(IInvocationOperation invocation)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (!argument.IsImplicit
                && argument.Parameter is { } parameter
                && string.Equals(parameter.Name, "path", StringComparison.Ordinal)
                && argument.Value.Syntax is ExpressionSyntax syntax)
            {
                return syntax;
            }
        }

        return null;
    }

    internal static CacheFilePathState Analyze(
        ExpressionSyntax path,
        SemanticModel model,
        INamedTypeSymbol enclosingType,
        CancellationToken cancellationToken)
    {
        var state = new CacheFilePathState(model, enclosingType, cancellationToken);
        VisitExpression(path, state);
        ClassifyExpressions(state);
        return state;
    }

    internal static bool TypeReadsPathBack(
        HashSet<ISymbol> roots,
        INamedTypeSymbol fileType,
        INamedTypeSymbol type,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not TypeDeclarationSyntax declaration
                || declaration.SyntaxTree != model.SyntaxTree)
            {
                continue;
            }

            if (DeclarationReadsRoot(declaration, roots, fileType, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static void VisitExpression(ExpressionSyntax expression, CacheFilePathState state)
    {
        if (expression.SyntaxTree != state.Model.SyntaxTree)
        {
            return;
        }

        state.Expressions.Add(expression);
        foreach (var identifier in expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            var symbol = state.Model.GetSymbolInfo(identifier, state.CancellationToken).Symbol;
            VisitSymbol(symbol, state);
        }
    }

    private static void VisitSymbol(ISymbol? symbol, CacheFilePathState state)
    {
        if (symbol is not (ILocalSymbol or IFieldSymbol or IPropertySymbol)
            || !state.VisitedSymbols.Add(symbol))
        {
            return;
        }

        if (symbol is IFieldSymbol or IPropertySymbol
            && SymbolEqualityComparer.Default.Equals(symbol.ContainingType, state.EnclosingType))
        {
            state.RootSymbols.Add(symbol);
        }

        foreach (var initializer in GetInitializerExpressions(symbol, state.CancellationToken))
        {
            VisitExpression(initializer, state);
        }
    }

    private static ImmutableArray<ExpressionSyntax> GetInitializerExpressions(
        ISymbol symbol,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<ExpressionSyntax>();
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax(cancellationToken);
            if (syntax is VariableDeclaratorSyntax { Initializer.Value: { } value })
            {
                builder.Add(value);
            }
            else if (syntax is PropertyDeclarationSyntax property)
            {
                if (property.Initializer?.Value is { } initializer)
                {
                    builder.Add(initializer);
                }

                if (property.ExpressionBody?.Expression is { } expression)
                {
                    builder.Add(expression);
                }
            }
        }

        return builder.ToImmutable();
    }

    private static void ClassifyExpressions(CacheFilePathState state)
    {
        foreach (var expression in state.Expressions)
        {
            state.IsTempOrRandom |= ContainsTempOrRandomInvocation(expression, state.Model, state.CancellationToken);
            state.IsLocalApplicationData |= ContainsLocalApplicationData(expression, state.Model, state.CancellationToken);
        }
    }

    private static bool ContainsTempOrRandomInvocation(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in expression.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
        {
            if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
                && IsTempOrRandomMethod(method))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTempOrRandomMethod(IMethodSymbol method)
    {
        if (TypeSymbols.IsNamed(method.ContainingType, "Path", "System.IO"))
        {
            return TempPathMethodNames.Contains(method.Name);
        }

        return TypeSymbols.IsNamed(method.ContainingType, "Guid", "System")
               && string.Equals(method.Name, "NewGuid", StringComparison.Ordinal);
    }

    private static bool ContainsLocalApplicationData(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var memberAccess in expression.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            if (string.Equals(memberAccess.Name.Identifier.ValueText, "LocalApplicationData", StringComparison.Ordinal)
                && model.GetSymbolInfo(memberAccess, cancellationToken).Symbol is IFieldSymbol field
                && TypeSymbols.IsNamed(field.ContainingType, "SpecialFolder", "System"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool DeclarationReadsRoot(
        TypeDeclarationSyntax declaration,
        HashSet<ISymbol> roots,
        INamedTypeSymbol fileType,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
                || !SymbolEqualityComparer.Default.Equals(method.ContainingType, fileType)
                || !IsReadMethod(method.Name)
                || model.GetOperation(invocation, cancellationToken) is not IInvocationOperation operation)
            {
                continue;
            }

            if (GetPathExpression(operation) is { } path
                && ExpressionUsesRoot(
                    path,
                    roots,
                    model,
                    new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                    cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsReadMethod(string name)
    {
        return FileReadMethods.Contains(name) || string.Equals(name, "Exists", StringComparison.Ordinal);
    }

    private static bool ExpressionUsesRoot(
        ExpressionSyntax expression,
        HashSet<ISymbol> roots,
        SemanticModel model,
        HashSet<ISymbol> visitedLocals,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (model.GetSymbolInfo(identifier, cancellationToken).Symbol is not { } symbol)
            {
                continue;
            }

            if (roots.Contains(symbol))
            {
                return true;
            }

            if (symbol is ILocalSymbol
                && visitedLocals.Add(symbol)
                && FollowsRoot(
                    GetInitializerExpressions(symbol, cancellationToken),
                    roots,
                    model,
                    visitedLocals,
                    cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool FollowsRoot(
        ImmutableArray<ExpressionSyntax> expressions,
        HashSet<ISymbol> roots,
        SemanticModel model,
        HashSet<ISymbol> visitedLocals,
        CancellationToken cancellationToken)
    {
        foreach (var expression in expressions)
        {
            if (expression.SyntaxTree == model.SyntaxTree
                && ExpressionUsesRoot(expression, roots, model, visitedLocals, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }
}
