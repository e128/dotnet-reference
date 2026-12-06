using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     Controller action detection for E128281.
/// </summary>
public sealed partial class MissingEndpointAuthorizationAnalyzer
{
    private static readonly string[] ExcludedActionNames =
    [
        "ToString",
        "GetHashCode",
        "Equals",
        "Dispose",
        "DisposeAsync",
        "Finalize"
    ];

    private static readonly string[] AuthorizationFilterNames = ["authoriz", "permission", "access"];

    private static void AnalyzeController(
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types,
        GlobalProtection protection)
    {
        var declaration = (ClassDeclarationSyntax)context.Node;

        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken)
                is not INamedTypeSymbol symbol
            || !IsCandidateController(symbol, types)
            || protection.Mvc)
        {
            return;
        }

        ReportUnauthorizedActions(declaration, symbol, context, types);
    }

    private static bool IsCandidateController(INamedTypeSymbol symbol, AuthorizationTypes types)
    {
        return symbol.DeclaredAccessibility is Accessibility.Public
               && !symbol.IsStatic
               && symbol.Name.EndsWith("Controller", StringComparison.Ordinal)
               && !HasAttribute(symbol, types.NonController);
    }

    private static void ReportUnauthorizedActions(
        ClassDeclarationSyntax declaration,
        INamedTypeSymbol symbol,
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        var typeAuthorized = IsAuthorizedType(symbol, types);

        foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
        {
            if (typeAuthorized
                || !IsAction(method, context, types)
                || context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)
                is not IMethodSymbol methodSymbol
                || IsAuthorized(methodSymbol, types))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, method.Identifier.GetLocation()));
        }
    }

    private static bool IsAction(
        MethodDeclarationSyntax method,
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        var symbol = context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken);

        return symbol is not null
               && symbol.DeclaredAccessibility is Accessibility.Public
               && !symbol.IsStatic
               && !symbol.IsAbstract
               && !HasAttribute(symbol, types.NonAction)
               && !ExcludedActionNames.Contains(symbol.Name, StringComparer.Ordinal);
    }

    private static bool IsAuthorizedType(INamedTypeSymbol type, AuthorizationTypes types)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (HasAuthorizationAttribute(current.GetAttributes(), types))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAuthorized(ISymbol symbol, AuthorizationTypes types)
    {
        return HasAuthorizationAttribute(symbol.GetAttributes(), types);
    }

    private static bool HasAuthorizationAttribute(
        ImmutableArray<AttributeData> attributes,
        AuthorizationTypes types)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass is { } attributeType && IsAuthorizationAttribute(attributeType, types))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAuthorizationAttribute(INamedTypeSymbol attributeType, AuthorizationTypes types)
    {
        return TypeSymbols.DerivesFrom(attributeType, types.AuthorizeAttribute)
               || Implements(attributeType, types.AuthorizeData)
               || Implements(attributeType, types.AllowAnonymous)
               || Implements(attributeType, types.AuthorizationFilter)
               || Implements(attributeType, types.AsyncAuthorizationFilter)
               || (TypeSymbols.DerivesFrom(attributeType, types.FilterAttribute)
                   && HasAuthorizationFilterName(attributeType.Name));
    }

    private static bool HasAuthorizationFilterName(string name)
    {
        foreach (var word in AuthorizationFilterNames)
        {
            if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Implements(ITypeSymbol type, INamedTypeSymbol? interfaceType)
    {
        if (interfaceType is null)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(type, interfaceType))
        {
            return true;
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(implemented, interfaceType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAttribute(ISymbol symbol, INamedTypeSymbol? attributeType)
    {
        if (attributeType is null)
        {
            return false;
        }

        foreach (var attribute in symbol.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType))
            {
                return true;
            }
        }

        return false;
    }
}
