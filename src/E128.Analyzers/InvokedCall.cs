using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

internal static class InvokedCall
{

    internal static string? GetName(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            SimpleNameSyntax name => name.Identifier.ValueText,
            _ => null,
        };
    }

    internal static ExpressionSyntax? GetReceiver(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Expression,
            MemberBindingExpressionSyntax => GetConditionalAccess(invocation)?.Expression,
            _ => null,
        };
    }

    internal static Location GetLocation(InvocationExpressionSyntax invocation)
    {
        return GetConditionalAccess(invocation) is { } access ? access.GetLocation() : invocation.GetLocation();
    }

    /// <summary>
    ///     Returns the location of the called method name, or of the whole callee expression when the
    ///     callee has no member name.
    /// </summary>
    internal static Location GetNameLocation(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.GetLocation(),
            MemberBindingExpressionSyntax binding => binding.Name.GetLocation(),
            _ => invocation.Expression.GetLocation(),
        };
    }

    private static ConditionalAccessExpressionSyntax? GetConditionalAccess(InvocationExpressionSyntax invocation)
    {
        return invocation is { Parent: ConditionalAccessExpressionSyntax access }
               && ReferenceEquals(access.WhenNotNull, invocation)
            ? access
            : null;
    }
}
