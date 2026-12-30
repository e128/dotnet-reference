using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Performance;

/// <summary>
///     Finds the overload that a rule suggests in place of the called method, so a rule reports only
///     when the replacement call binds.
/// </summary>
internal static class OverloadTwin
{
    /// <summary>
    ///     True when the containing type of <paramref name="method" /> declares a method named
    ///     <paramref name="twinName" /> with the same type arguments and parameter types. A non-null
    ///     <paramref name="firstParameter" /> replaces the type of the first parameter.
    /// </summary>
    internal static bool Exists(IMethodSymbol method, string twinName, ITypeSymbol? firstParameter)
    {
        foreach (var member in method.ContainingType.GetMembers(twinName))
        {
            if (member is IMethodSymbol candidate
                && candidate.Arity == method.Arity
                && candidate.Parameters.Length == method.Parameters.Length
                && Matches(
                    candidate.Arity is 0 ? candidate : candidate.Construct([.. method.TypeArguments]),
                    method,
                    firstParameter))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Matches(IMethodSymbol candidate, IMethodSymbol method, ITypeSymbol? firstParameter)
    {
        for (var index = 0; index < method.Parameters.Length; index++)
        {
            var expected = index is 0 && firstParameter is not null
                ? firstParameter
                : method.Parameters[index].Type;

            if (!SymbolEqualityComparer.Default.Equals(candidate.Parameters[index].Type, expected))
            {
                return false;
            }
        }

        return true;
    }
}
