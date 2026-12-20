using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

internal static class GetOrAddFactoryCapture
{
    internal const string DictionaryMetadataName = "System.Collections.Concurrent.ConcurrentDictionary`2";
    internal const string Func2MetadataName = "System.Func`2";
    internal const string Func3MetadataName = "System.Func`3";

    private const string GetOrAddMethodName = "GetOrAdd";
    private const int GetOrAddArgumentCount = 2;
    private const int FactoryParameterIndex = 1;
    private const int StateOverloadParameterCount = 3;

    internal sealed class Capture
    {
        internal Capture(IdentifierNameSyntax identifier, ISymbol symbol)
        {
            Identifier = identifier;
            Symbol = symbol;
        }

        internal IdentifierNameSyntax Identifier { get; }

        internal ISymbol Symbol { get; }
    }

    internal static bool HasStateOverload(INamedTypeSymbol dictionaryType, INamedTypeSymbol func3Type)
    {
        foreach (var member in dictionaryType.GetMembers(GetOrAddMethodName))
        {
            if (member is IMethodSymbol
                {
                    IsStatic: false,
                    TypeParameters.Length: 1,
                    Parameters.Length: StateOverloadParameterCount
                } method
                && method.Parameters[FactoryParameterIndex].Type is INamedTypeSymbol func
                && SymbolEqualityComparer.Default.Equals(func.OriginalDefinition, func3Type))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool TryMatch(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol dictionaryType,
        INamedTypeSymbol func2Type,
        CancellationToken cancellationToken,
        out ArgumentSyntax? keyArgument,
        out LambdaExpressionSyntax? factory)
    {
        keyArgument = null;
        factory = null;

        if (!HasSimpleArguments(invocation, out var arguments, out var lambda)
            || !IsGetOrAddCall(invocation, model, dictionaryType, func2Type, cancellationToken))
        {
            return false;
        }

        keyArgument = arguments[0];
        factory = lambda;
        return true;
    }

    private static bool HasSimpleArguments(
        InvocationExpressionSyntax invocation,
        out SeparatedSyntaxList<ArgumentSyntax> arguments,
        out LambdaExpressionSyntax? lambda)
    {
        arguments = invocation.ArgumentList.Arguments;
        lambda = null;

        if (!string.Equals(GetName(invocation), GetOrAddMethodName, StringComparison.Ordinal)
            || arguments.Count is not GetOrAddArgumentCount
            || arguments[0].NameColon is not null
            || arguments[1].NameColon is not null
            || !arguments[0].RefKindKeyword.IsKind(SyntaxKind.None)
            || !arguments[1].RefKindKeyword.IsKind(SyntaxKind.None)
            || arguments[FactoryParameterIndex].Expression is not LambdaExpressionSyntax found)
        {
            return false;
        }

        lambda = found;
        return true;
    }

    private static string? GetName(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression is MemberAccessExpressionSyntax access
            ? access.Name.Identifier.ValueText
            : null;
    }

    private static bool IsGetOrAddCall(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol dictionaryType,
        INamedTypeSymbol func2Type,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && !method.IsStatic
               && SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, dictionaryType)
               && method.Parameters.Length is GetOrAddArgumentCount
               && method.Parameters[FactoryParameterIndex].Type is INamedTypeSymbol func
               && SymbolEqualityComparer.Default.Equals(func.OriginalDefinition, func2Type);
    }

    internal static ImmutableArray<Capture> GetCapturedReferences(
        LambdaExpressionSyntax factory,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<Capture>();

        foreach (var identifier in factory.Body.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (IsInsideNameOf(identifier, factory)
                || model.GetSymbolInfo(identifier, cancellationToken).Symbol is not { } symbol
                || !IsCapturable(symbol)
                || IsDeclaredInside(symbol, factory))
            {
                continue;
            }

            builder.Add(new Capture(identifier, symbol));
        }

        return builder.ToImmutable();
    }

    private static bool IsCapturable(ISymbol symbol)
    {
        return symbol switch
        {
            ILocalSymbol local => !local.IsConst,
            IParameterSymbol => true,
            _ => false
        };
    }

    private static bool IsDeclaredInside(ISymbol symbol, SyntaxNode boundary)
    {
        foreach (var location in symbol.Locations)
        {
            if (location.IsInSource && boundary.Span.Contains(location.SourceSpan))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsInsideNameOf(SyntaxNode node, SyntaxNode boundary)
    {
        for (var current = node.Parent; current is not null && current != boundary; current = current.Parent)
        {
            if (current is InvocationExpressionSyntax
                {
                    Expression: IdentifierNameSyntax name
                }
                && string.Equals(name.Identifier.ValueText, "nameof", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
