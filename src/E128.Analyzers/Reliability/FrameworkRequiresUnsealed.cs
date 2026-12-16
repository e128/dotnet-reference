using System;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

internal static class FrameworkRequiresUnsealed
{
    private const string BenchmarkNamespace = "BenchmarkDotNet.Attributes";
    private const string BenchmarkAttributeName = "BenchmarkAttribute";
    private const string DispatchProxyNamespace = "System.Reflection";
    private const string DispatchProxyName = "DispatchProxy";

    internal static bool Matches(INamedTypeSymbol type)
    {
        return DerivesFromDispatchProxy(type) || DeclaresBenchmarkMethod(type);
    }

    private static bool DerivesFromDispatchProxy(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (IsNamed(current, DispatchProxyNamespace, DispatchProxyName))
            {
                return true;
            }
        }

        return false;
    }

    private static bool DeclaresBenchmarkMethod(INamedTypeSymbol type)
    {
        for (var owner = type; owner is not null; owner = owner.BaseType)
        {
            foreach (var member in owner.GetMembers())
            {
                if (member is IMethodSymbol method && HasBenchmarkAttribute(method))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasBenchmarkAttribute(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (AttributeDerivesFromBenchmark(attribute))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AttributeDerivesFromBenchmark(AttributeData attribute)
    {
        for (var current = attribute.AttributeClass; current is not null; current = current.BaseType)
        {
            if (IsNamed(current, BenchmarkNamespace, BenchmarkAttributeName))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNamed(INamedTypeSymbol type, string namespaceName, string name)
    {
        return string.Equals(type.Name, name, StringComparison.Ordinal)
            && type.ContainingType is null
            && string.Equals(type.ContainingNamespace?.ToDisplayString(), namespaceName, StringComparison.Ordinal);
    }
}
