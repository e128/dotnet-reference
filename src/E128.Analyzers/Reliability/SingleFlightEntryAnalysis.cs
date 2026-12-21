using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

internal static class SingleFlightEntryAnalysis
{
    private const string ConcurrentDictionaryName = "ConcurrentDictionary";

    private const string ConcurrentDictionaryNamespace = "System.Collections.Concurrent";

    private const string TaskName = "Task";

    private const string TaskNamespace = "System.Threading.Tasks";

    private const string TaskCompletionSourceName = "TaskCompletionSource";

    private const string TrySetExceptionName = "TrySetException";

    private const string GetOrAddName = "GetOrAdd";

    private const string KeyParameterName = "key";

    private const int DictionaryTypeArgumentCount = 2;

    internal static SingleFlightEntry? FindEntry(
        InvocationExpressionSyntax setException,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(setException, cancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, TrySetExceptionName, StringComparison.Ordinal)
            || !IsTaskCompletionSource(method.ContainingType)
            || setException.Expression is not MemberAccessExpressionSyntax access)
        {
            return null;
        }

        return FindReceiver(access.Expression, model, cancellationToken);
    }

    private static SingleFlightEntry? FindReceiver(
        ExpressionSyntax receiver,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return receiver switch
        {
            ElementAccessExpressionSyntax element =>
                FromElementReceiver(element, model, cancellationToken),
            IdentifierNameSyntax identifier =>
                FromLocal(identifier, null, model, cancellationToken),
            MemberAccessExpressionSyntax
            {
                Expression: IdentifierNameSyntax root,
                Name: IdentifierNameSyntax name
            } => FromLocal(root, name.Identifier.ValueText, model, cancellationToken),
            MemberAccessExpressionSyntax
            {
                Expression: ElementAccessExpressionSyntax element,
                Name: IdentifierNameSyntax name
            } => FromElementMember(element, name.Identifier.ValueText, model, cancellationToken),
            _ => null,
        };
    }

    private static SingleFlightEntry? FromElementReceiver(
        ElementAccessExpressionSyntax element,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var entry = FromElement(element, model, cancellationToken);
        return entry is not null && IsTaskCompletionSource(entry.ValueType) ? entry : null;
    }

    private static SingleFlightEntry? FromElementMember(
        ElementAccessExpressionSyntax element,
        string memberName,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var entry = FromElement(element, model, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        var elementType = model.GetTypeInfo(element, cancellationToken).Type;
        return MemberMatches(entry, elementType, memberName) ? entry : null;
    }

    private static SingleFlightEntry? FromLocal(
        IdentifierNameSyntax root,
        string? memberName,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(root, cancellationToken).Symbol is not ILocalSymbol local)
        {
            return null;
        }

        var entry = FindLocalOrigin(local, root, model, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        var rootType = model.GetTypeInfo(root, cancellationToken).Type;
        return MemberMatches(entry, rootType, memberName) ? entry : null;
    }

    private static bool MemberMatches(SingleFlightEntry entry, ITypeSymbol? rootType, string? memberName)
    {
        if (rootType is null || !SymbolEqualityComparer.Default.Equals(rootType, entry.ValueType))
        {
            return false;
        }

        if (memberName is null)
        {
            return IsTaskCompletionSource(entry.ValueType);
        }

        foreach (var member in entry.ValueType.GetMembers(memberName))
        {
            if (member is IPropertySymbol property && IsTaskCompletionSource(property.Type))
            {
                return true;
            }

            if (member is IFieldSymbol field && IsTaskCompletionSource(field.Type))
            {
                return true;
            }
        }

        return false;
    }

    private static SingleFlightEntry? FindLocalOrigin(
        ILocalSymbol local,
        SyntaxNode from,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var body = EnclosingBody(from);
        if (body is null)
        {
            return null;
        }

        foreach (var node in TopLevelNodes(body))
        {
            if (LocalOrigin(node, local, model, cancellationToken) is { } origin)
            {
                return origin;
            }
        }

        return null;
    }

    private static SingleFlightEntry? LocalOrigin(
        SyntaxNode node,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return DeclaratorOrigin(node, local, model, cancellationToken)
               ?? AssignmentOrigin(node, local, model, cancellationToken);
    }

    private static SingleFlightEntry? DeclaratorOrigin(
        SyntaxNode node,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return node is VariableDeclaratorSyntax declarator
               && declarator.Initializer?.Value is { } value
               && model.GetDeclaredSymbol(declarator, cancellationToken) is ILocalSymbol declared
               && SymbolEqualityComparer.Default.Equals(declared, local)
            ? MapOrigin(value, model, cancellationToken)
            : null;
    }

    private static SingleFlightEntry? AssignmentOrigin(
        SyntaxNode node,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return node is AssignmentExpressionSyntax assignment
               && assignment.Left is IdentifierNameSyntax left
               && assignment.Right is ExpressionSyntax right
               && model.GetSymbolInfo(left, cancellationToken).Symbol is ILocalSymbol assigned
               && SymbolEqualityComparer.Default.Equals(assigned, local)
            ? MapOrigin(right, model, cancellationToken)
            : null;
    }

    private static BlockSyntax? EnclosingBody(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is AnonymousFunctionExpressionSyntax)
            {
                return null;
            }

            if (current is BlockSyntax block
                && block.Parent is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AccessorDeclarationSyntax)
            {
                return block;
            }
        }

        return null;
    }

    private static SingleFlightEntry? MapOrigin(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return ExpressionUnwrapper.Parentheses(expression) switch
        {
            InvocationExpressionSyntax invocation => GetOrAddOrigin(invocation, model, cancellationToken),
            ElementAccessExpressionSyntax element => FromElement(element, model, cancellationToken),
            _ => null,
        };
    }

    private static SingleFlightEntry? GetOrAddOrigin(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !TypeSymbols.IsNamed(method.ContainingType, ConcurrentDictionaryName, ConcurrentDictionaryNamespace)
            || !string.Equals(method.Name, GetOrAddName, StringComparison.Ordinal))
        {
            return null;
        }

        var map = GetMapField(access.Expression, model, cancellationToken);
        var key = KeyArgument(invocation.ArgumentList, method);
        return map is null || key is null ? null : new SingleFlightEntry(map, key, ValueType(map));
    }

    private static ExpressionSyntax? KeyArgument(ArgumentListSyntax arguments, IMethodSymbol method)
    {
        for (var index = 0; index < arguments.Arguments.Count; index++)
        {
            var argument = arguments.Arguments[index];
            var parameter = ArgumentParameter(argument, index, method);
            if (parameter is not null
                && string.Equals(parameter.Name, KeyParameterName, StringComparison.Ordinal))
            {
                return argument.Expression;
            }
        }

        return null;
    }

    private static IParameterSymbol? ArgumentParameter(ArgumentSyntax argument, int index, IMethodSymbol method)
    {
        if (argument.NameColon is { } nameColon)
        {
            var name = nameColon.Name.Identifier.ValueText;
            foreach (var parameter in method.Parameters)
            {
                if (string.Equals(parameter.Name, name, StringComparison.Ordinal))
                {
                    return parameter;
                }
            }

            return null;
        }

        return index < method.Parameters.Length ? method.Parameters[index] : null;
    }

    private static SingleFlightEntry? FromElement(
        ElementAccessExpressionSyntax element,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (element.ArgumentList.Arguments.Count is not 1)
        {
            return null;
        }

        var map = GetMapField(element.Expression, model, cancellationToken);
        if (map is null)
        {
            return null;
        }

        return new SingleFlightEntry(map, element.ArgumentList.Arguments[0].Expression, ValueType(map));
    }

    private static IFieldSymbol? GetMapField(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(ExpressionUnwrapper.Parentheses(expression), cancellationToken).Symbol is not IFieldSymbol field
            || field.Type is not INamedTypeSymbol named
            || !TypeSymbols.IsNamed(named, ConcurrentDictionaryName, ConcurrentDictionaryNamespace)
            || named.TypeArguments.Length is not DictionaryTypeArgumentCount
            || !IsSingleFlightValue(named.TypeArguments[1]))
        {
            return null;
        }

        return field;
    }

    private static ITypeSymbol ValueType(IFieldSymbol map)
    {
        return map.Type is INamedTypeSymbol { TypeArguments.Length: DictionaryTypeArgumentCount } named
            ? named.TypeArguments[1]
            : map.Type;
    }

    private static bool IsSingleFlightValue(ITypeSymbol type)
    {
        if (IsTask(type) || IsTaskCompletionSource(type))
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var member in named.GetMembers())
        {
            var memberType = member switch
            {
                IPropertySymbol property => property.Type,
                IFieldSymbol field => field.Type,
                _ => null,
            };

            if (IsTask(memberType) || IsTaskCompletionSource(memberType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTask(ITypeSymbol? type)
    {
        return TypeSymbols.IsNamed(type, TaskName, TaskNamespace);
    }

    private static bool IsTaskCompletionSource(ITypeSymbol? type)
    {
        return TypeSymbols.IsNamed(type, TaskCompletionSourceName, TaskNamespace);
    }

    internal static IEnumerable<SyntaxNode> TopLevelNodes(SyntaxNode node)
    {
        return node.DescendantNodes(
            static candidate => candidate is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax));
    }
}
