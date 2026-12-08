using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Symbol queries shared by the E128310 through E128318 rules. The queries resolve the
///     Microsoft.VisualStudio.Threading types by symbol, so a user type with the same name stays silent.
/// </summary>
internal static class ThreadingRuleSymbols
{
    internal const string ThreadingNamespace = "Microsoft.VisualStudio.Threading";

    private const string NotifyCompletionName = "INotifyCompletion";

    private const string CompilerServicesNamespace = "System.Runtime.CompilerServices";

    internal static bool IsJoinableTaskFactoryRun(IMethodSymbol method)
    {
        return string.Equals(method.Name, "Run", StringComparison.Ordinal)
               && TypeSymbols.WalkBaseTypes(
                   method.ContainingType,
                   static type => TypeSymbols.IsNamed(type, "JoinableTaskFactory", ThreadingNamespace));
    }

    internal static bool IsJoinableTaskJoin(IMethodSymbol method)
    {
        return string.Equals(method.Name, "Join", StringComparison.Ordinal)
               && method.ContainingType is { } type
               && TypeSymbols.IsNamed(type.OriginalDefinition, "JoinableTask", ThreadingNamespace);
    }

    internal static bool IsTaskReturning(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol named && TaskTypes.IsTaskOrValueTask(named);
    }

    internal static bool IsAwaitable(ITypeSymbol? type)
    {
        if (type is null || type.TypeKind is TypeKind.Error or TypeKind.TypeParameter)
        {
            return false;
        }

        if (IsTaskReturning(type))
        {
            return true;
        }

        var getAwaiter = FindMembers(type, "GetAwaiter")
            .OfType<IMethodSymbol>()
            .FirstOrDefault(static method => !method.IsStatic
                                             && !method.IsGenericMethod
                                             && method.Parameters.IsEmpty
                                             && method.DeclaredAccessibility is Accessibility.Public);
        return getAwaiter is not null && IsAwaiterShape(getAwaiter.ReturnType);
    }

    private static bool IsAwaiterShape(ITypeSymbol awaiter)
    {
        return awaiter.TypeKind is not TypeKind.Error
               && awaiter.AllInterfaces.Any(static @interface =>
                   TypeSymbols.IsNamed(@interface, NotifyCompletionName, CompilerServicesNamespace))
               && FindMembers(awaiter, "IsCompleted")
                   .OfType<IPropertySymbol>()
                   .Any(static property => property.Type.SpecialType is SpecialType.System_Boolean
                                           && property.GetMethod is not null)
               && FindMembers(awaiter, "GetResult")
                   .OfType<IMethodSymbol>()
                   .Any(static method => !method.IsStatic && method.Parameters.IsEmpty);
    }

    internal static bool IsExternallyVisible(ISymbol symbol)
    {
        var current = symbol;
        while (current is not null)
        {
            if (current.DeclaredAccessibility is not (Accessibility.Public
                or Accessibility.Protected
                or Accessibility.ProtectedOrInternal))
            {
                return false;
            }

            current = current.ContainingType;
        }

        return true;
    }

    internal static bool ImplementsOrOverridesVisibleMember(IMethodSymbol method)
    {
        for (var overridden = method.OverriddenMethod; overridden is not null; overridden = overridden.OverriddenMethod)
        {
            if (IsExternallyVisible(overridden))
            {
                return true;
            }
        }

        if (method.ExplicitInterfaceImplementations.Any(IsExternallyVisible))
        {
            return true;
        }

        var type = method.ContainingType;
        if (type is null)
        {
            return false;
        }

        foreach (var @interface in type.AllInterfaces)
        {
            foreach (var member in @interface.GetMembers(method.Name).OfType<IMethodSymbol>())
            {
                if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(member), method)
                    && IsExternallyVisible(member))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static IEnumerable<ISymbol> FindMembers(ITypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers(name))
            {
                yield return member;
            }
        }
    }
}
