using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Unsafe;

/// <summary>
///     Resolves the type that a reflection lookup runs against. The receiver is either
///     <c lang="csharp">typeof(T)</c> or <c lang="csharp">value.GetType()</c>. The unsafe
///     reflection rules share this shape.
/// </summary>
internal static class ReflectionTargets
{
    private const int MaxLocalHops = 8;

    internal static bool TryGet(
        ExpressionSyntax? receiver,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ITypeSymbol? target)
    {
        return TryGet(receiver, model, 0, cancellationToken, out target);
    }

    private static bool TryGet(
        ExpressionSyntax? receiver,
        SemanticModel model,
        int hops,
        CancellationToken cancellationToken,
        out ITypeSymbol? target)
    {
        target = null;

        switch (receiver)
        {
            case TypeOfExpressionSyntax typeOf:
                target = model.GetTypeInfo(typeOf.Type, cancellationToken).Type;
                break;

            case InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax
                {
                    Name.Identifier.ValueText: "GetType",
                    Expression: var instance,
                },
                ArgumentList.Arguments.Count: 0,
            }:
                target = model.GetTypeInfo(instance, cancellationToken).Type;
                return target is not null && IsKnowableRuntimeType(target);

            case IdentifierNameSyntax identifier
                when model.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol local:
                return TryGetFromLocal(local, model, hops, cancellationToken, out target);

            default:
                return false;
        }

        return target is not null;
    }

    private static bool IsKnowableRuntimeType(ITypeSymbol type)
    {
        return type.SpecialType is not SpecialType.System_Object
               && type.TypeKind is not (TypeKind.Interface or TypeKind.TypeParameter or TypeKind.Dynamic);
    }

    private static bool TryGetFromLocal(
        ILocalSymbol local,
        SemanticModel model,
        int hops,
        CancellationToken cancellationToken,
        out ITypeSymbol? target)
    {
        target = null;

        if (hops >= MaxLocalHops)
        {
            return false;
        }

        var declarator = local.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<VariableDeclaratorSyntax>()
            .FirstOrDefault();

        return declarator?.Initializer?.Value is { } initializer
               && TryGet(initializer, model, hops + 1, cancellationToken, out target);
    }
}
