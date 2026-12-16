using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

public sealed partial class RemoteQueryInterpolationAnalyzer
{
    private static IOperation? FindUnescapedHole(IOperation value, bool requireQueryMarker, IAssemblySymbol assembly)
    {
        switch (ResolveValue(value, assembly))
        {
            case IInterpolatedStringOperation interpolated:
                return ScanInterpolated(interpolated, requireQueryMarker);
            case IInvocationOperation join when !requireQueryMarker && JoinedLambdaReturn(join) is { } returned:
                return ResolveValue(returned, assembly) is IInterpolatedStringOperation inner
                    ? ScanInterpolated(inner, requireQueryMarker: false)
                    : null;
            default:
                return null;
        }
    }

    private static IOperation ResolveValue(IOperation value, IAssemblySymbol assembly)
    {
        var current = Strip(value);
        var visited = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        while (UnwrapOnce(current, assembly, visited) is { } next)
        {
            current = next;
        }

        return current;
    }

    private static IOperation? UnwrapOnce(
        IOperation current,
        IAssemblySymbol assembly,
        HashSet<ILocalSymbol> visited)
    {
        if (current is IObjectCreationOperation { Constructor.ContainingType: { } type } creation
            && IsFrameworkType(type, "System", "Uri", assembly))
        {
            return UriArgument(creation);
        }

        return current is ILocalReferenceOperation local
               && visited.Add(local.Local)
               && SingleInitializer(local) is { } initializer
            ? Strip(initializer)
            : null;
    }

    private static IOperation? UriArgument(IObjectCreationOperation creation)
    {
        foreach (var argument in creation.Arguments)
        {
            if (string.Equals(argument.Parameter?.Name, "uriString", StringComparison.Ordinal)
                || string.Equals(argument.Parameter?.Name, "relativeUri", StringComparison.Ordinal))
            {
                return Strip(argument.Value);
            }
        }

        return null;
    }

    private static IOperation? JoinedLambdaReturn(IInvocationOperation join)
    {
        if (join.TargetMethod is not { Name: "Join", IsStatic: true, ContainingType.SpecialType: SpecialType.System_String }
            || join.Arguments.Length < 2
            || Strip(join.Arguments[join.Arguments.Length - 1].Value) is not IInvocationOperation { TargetMethod.Name: "Select" } select)
        {
            return null;
        }

        for (var i = select.Arguments.Length - 1; i >= 0; i--)
        {
            if (Strip(select.Arguments[i].Value) is IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda })
            {
                return ReturnedExpression(lambda.Body);
            }
        }

        return null;
    }

    private static IOperation? ReturnedExpression(IBlockOperation body)
    {
        return body.Operations.Length is 1 && body.Operations[0] is IReturnOperation { ReturnedValue: { } returned }
            ? returned
            : null;
    }

    private static IOperation? ScanInterpolated(IInterpolatedStringOperation interpolated, bool requireQueryMarker)
    {
        if (interpolated.ConstantValue.HasValue)
        {
            return null;
        }

        var inQuery = !requireQueryMarker;
        foreach (var part in interpolated.Parts)
        {
            if (part is IInterpolatedStringTextOperation { Text.ConstantValue: { HasValue: true, Value: string text } })
            {
                inQuery |= text.IndexOf('?') >= 0;
            }
            else if (part is IInterpolationOperation interpolation && inQuery && IsUnescapedHole(interpolation.Expression))
            {
                return interpolation.Expression;
            }
        }

        return null;
    }

    private static bool IsUnescapedHole(IOperation expression)
    {
        var hole = ResolveLocals(Strip(expression));
        return !hole.ConstantValue.HasValue
            && hole.Type is not null and not { IsValueType: true }
            && !ContainsEscape(hole);
    }

    private static IOperation ResolveLocals(IOperation hole)
    {
        var current = hole;
        var visited = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        while (current is ILocalReferenceOperation local
               && visited.Add(local.Local)
               && SingleInitializer(local) is { } initializer)
        {
            current = Strip(initializer);
        }

        return current;
    }

    private static bool ContainsEscape(IOperation operation)
    {
        return Strip(operation) is IInvocationOperation invocation && IsEscapeName(invocation.TargetMethod.Name);
    }

    private static bool IsEscapeName(string name)
    {
        if (string.Equals(name, "EscapeUriString", StringComparison.Ordinal)
            || name.EndsWith("UrlPathEncode", StringComparison.Ordinal)
            || name.EndsWith("HtmlEncode", StringComparison.Ordinal)
            || name.IndexOf("Base64", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        foreach (var word in WordSplitter.Split(name, "_"))
        {
            if (EscapeWords.Contains(word))
            {
                return true;
            }
        }

        return false;
    }

    private static IOperation? SingleInitializer(ILocalReferenceOperation reference)
    {
        IOperation top = reference;
        while (top.Parent is not null)
        {
            top = top.Parent;
        }

        IOperation? initializer = null;
        foreach (var node in top.DescendantsAndSelf())
        {
            if (node is IVariableDeclaratorOperation declarator && SymbolEqualityComparer.Default.Equals(declarator.Symbol, reference.Local))
            {
                initializer = declarator.Initializer?.Value;
            }
            else if (WritesLocal(node, reference.Local))
            {
                return null;
            }
        }

        return initializer;
    }

    private static bool WritesLocal(IOperation node, ILocalSymbol local)
    {
        return (node is IAssignmentOperation { Target: ILocalReferenceOperation target }
                && SymbolEqualityComparer.Default.Equals(target.Local, local))
            || (node is IIncrementOrDecrementOperation { Target: ILocalReferenceOperation incremented }
                && SymbolEqualityComparer.Default.Equals(incremented.Local, local))
            || (node is IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out, Value: ILocalReferenceOperation byRef }
                && SymbolEqualityComparer.Default.Equals(byRef.Local, local));
    }

    private static IOperation Strip(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IConversionOperation { OperatorMethod: null } conversion:
                    current = conversion.Operand;
                    break;
                case IParenthesizedOperation parenthesized:
                    current = parenthesized.Operand;
                    break;
                default:
                    return current;
            }
        }
    }
}
