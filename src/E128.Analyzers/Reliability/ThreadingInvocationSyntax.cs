using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Syntax queries shared by the threading rules E128301, E128302, and E128304.
/// </summary>
internal static class ThreadingInvocationSyntax
{
    /// <summary>
    ///     Returns the simple name of the called method for <c lang="csharp">a.M()</c>,
    ///     <c lang="csharp">a?.M()</c>, and a bare <c lang="csharp">M()</c>. Returns null for another shape.
    /// </summary>
    internal static SimpleNameSyntax? GetNameNode(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name,
            MemberBindingExpressionSyntax binding => binding.Name,
            SimpleNameSyntax name => name,
            _ => null,
        };
    }

    /// <summary>
    ///     Returns the receiver expression for <c lang="csharp">a.M()</c> and
    ///     <c lang="csharp">a?.M()</c>, with parentheses removed. Returns null when the call has no receiver.
    /// </summary>
    internal static ExpressionSyntax? GetReceiver(InvocationExpressionSyntax invocation)
    {
        var receiver = invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Expression,
            MemberBindingExpressionSyntax { Parent: InvocationExpressionSyntax { Parent: ConditionalAccessExpressionSyntax conditional } }
                => conditional.Expression,
            _ => null,
        };

        return receiver is null ? null : ExpressionUnwrapper.Parentheses(receiver);
    }
}
