using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Detection helpers for <see cref="RequiredJsonConstructorParameterAnalyzer" />.
/// </summary>
internal static class RequiredJsonConstructorParameters
{
    internal const string OptionPropertyName = "RespectRequiredConstructorParameters";

    private const int MaxOptionsDepth = 4;

    internal static bool IsDeserializeMethod(IMethodSymbol method)
    {
        return string.Equals(method.Name, "Deserialize", StringComparison.Ordinal)
               || string.Equals(method.Name, "DeserializeAsync", StringComparison.Ordinal);
    }

    internal static ArgumentSyntax? FindOptionsArgument(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method)
    {
        for (var index = 0; index < invocation.ArgumentList.Arguments.Count; index++)
        {
            var argument = invocation.ArgumentList.Arguments[index];
            if (argument.NameColon is { } nameColon)
            {
                if (string.Equals(nameColon.Name.Identifier.ValueText, "options", StringComparison.Ordinal))
                {
                    return argument;
                }

                continue;
            }

            if (index < method.Parameters.Length
                && string.Equals(method.Parameters[index].Name, "options", StringComparison.Ordinal))
            {
                return argument;
            }
        }

        return null;
    }

    internal static void AddCandidateTypes(ITypeSymbol type, ConcurrentBag<INamedTypeSymbol> targets)
    {
        var pending = new Stack<ITypeSymbol>();
        pending.Push(type);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is IArrayTypeSymbol array)
            {
                pending.Push(array.ElementType);
                continue;
            }

            if (current is not INamedTypeSymbol named)
            {
                continue;
            }

            var definition = named.OriginalDefinition;
            if (definition.TypeKind is TypeKind.Class or TypeKind.Struct
                && FirstSourceLocation(definition.Locations) is not null)
            {
                targets.Add(definition);
            }

            foreach (var argument in named.TypeArguments)
            {
                pending.Push(argument);
            }
        }
    }

    internal static bool OptionsRequireRequiredConstructorParameters(
        ExpressionSyntax expression,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> optionsTypes,
        HashSet<ISymbol> visited,
        int depth,
        CancellationToken cancellationToken)
    {
        if (depth > MaxOptionsDepth)
        {
            return false;
        }

        var unwrapped = UnwrapExpression(expression);
        if (unwrapped is BaseObjectCreationExpressionSyntax creation)
        {
            return InitializerSetsRequiredConstructorParameters(creation, model, cancellationToken);
        }

        return ReferencedOptionsRequireOption(
            unwrapped,
            model,
            optionsTypes,
            visited,
            depth,
            cancellationToken);
    }

    internal static bool ShouldReport(IParameterSymbol parameter)
    {
        return parameter.RefKind is RefKind.None
               && !parameter.IsParams
               && !parameter.HasExplicitDefaultValue
               && IsNullableType(parameter.Type);
    }

    internal static IReadOnlyList<IMethodSymbol> DeserializationConstructors(
        INamedTypeSymbol type,
        ImmutableArray<INamedTypeSymbol> jsonConstructorTypes)
    {
        var capacity = type.InstanceConstructors.Length;
        var result = new List<IMethodSymbol>(capacity);
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || type.IsAbstract || type.IsStatic)
        {
            return result;
        }

        var marked = new List<IMethodSymbol>(capacity);
        var publicConstructors = new List<IMethodSymbol>(capacity);

        foreach (var constructor in type.InstanceConstructors)
        {
            if (HasAttribute(constructor, jsonConstructorTypes))
            {
                marked.Add(constructor);
            }

            if (constructor.DeclaredAccessibility is Accessibility.Public)
            {
                publicConstructors.Add(constructor);
            }
        }

        if (marked.Count > 0)
        {
            result.AddRange(marked);
        }
        else if (publicConstructors.Count is 1)
        {
            result.Add(publicConstructors[0]);
        }

        return result;
    }

    internal static Location? ParameterLocation(
        IParameterSymbol parameter,
        IMethodSymbol constructor,
        INamedTypeSymbol target)
    {
        return FirstSourceLocation(parameter.Locations)
               ?? FirstSourceLocation(constructor.Locations)
               ?? FirstSourceLocation(target.Locations);
    }

    private static bool ReferencedOptionsRequireOption(
        ExpressionSyntax expression,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> optionsTypes,
        HashSet<ISymbol> visited,
        int depth,
        CancellationToken cancellationToken)
    {
        var symbol = model.GetSymbolInfo(expression, cancellationToken).Symbol;
        if (symbol is not (ILocalSymbol or IFieldSymbol) || !visited.Add(symbol))
        {
            return false;
        }

        var expressionType = model.GetTypeInfo(expression, cancellationToken).Type;
        if (expressionType is null || !MetadataTypes.Contains(optionsTypes, expressionType))
        {
            return false;
        }

        return GetInitializer(symbol, model, cancellationToken) is { } initializer
               && OptionsRequireRequiredConstructorParameters(
                   initializer,
                   model,
                   optionsTypes,
                   visited,
                   depth + 1,
                   cancellationToken);
    }

    private static ExpressionSyntax UnwrapExpression(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    continue;
                case CastExpressionSyntax cast:
                    current = cast.Expression;
                    continue;
                default:
                    return current;
            }
        }
    }

    private static bool InitializerSetsRequiredConstructorParameters(
        BaseObjectCreationExpressionSyntax creation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (creation.Initializer is null)
        {
            return false;
        }

        foreach (var expression in creation.Initializer.Expressions)
        {
            if (expression is not AssignmentExpressionSyntax assignment
                || !string.Equals(
                    InitializerAssignments.GetAssignedName(assignment.Left),
                    OptionPropertyName,
                    StringComparison.Ordinal))
            {
                continue;
            }

            var constant = model.GetConstantValue(UnwrapExpression(assignment.Right), cancellationToken);
            if (constant.HasValue && constant.Value is true)
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax? GetInitializer(
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var reference = symbol.DeclaringSyntaxReferences
            .FirstOrDefault(candidate => candidate.SyntaxTree == model.SyntaxTree);
        if (reference?.GetSyntax(cancellationToken) is not VariableDeclaratorSyntax declarator)
        {
            return null;
        }

        return declarator.Initializer?.Value;
    }

    private static bool HasAttribute(IMethodSymbol method, ImmutableArray<INamedTypeSymbol> attributeTypes)
    {
        return method.GetAttributes().Any(attribute => MetadataTypes.Contains(attributeTypes, attribute.AttributeClass));
    }

    private static bool IsNullableType(ITypeSymbol type)
    {
        if (type is ITypeParameterSymbol)
        {
            return false;
        }

        if (type.IsValueType)
        {
            return type.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T;
        }

        return type.NullableAnnotation is NullableAnnotation.Annotated;
    }

    private static Location? FirstSourceLocation(ImmutableArray<Location> locations)
    {
        foreach (var location in locations)
        {
            if (location.IsInSource)
            {
                return location;
            }
        }

        return null;
    }
}
