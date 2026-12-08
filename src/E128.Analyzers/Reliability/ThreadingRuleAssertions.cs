using System;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Classifies the main-thread assertion and check methods that E128316 and E128317 read. The default
///     set holds the Visual Studio and JoinableTaskContext members. A
///     <c lang="csharp">vs-threading.MainThreadAssertingMethods.txt</c> file adds more assertions.
/// </summary>
internal static class ThreadingRuleAssertions
{
    private static readonly AssertionMember[] DefaultAssertions =
    [
        new("Microsoft.VisualStudio.Shell", "ThreadHelper", "ThrowIfNotOnUIThread"),
        new(ThreadingRuleSymbols.ThreadingNamespace, "JoinableTaskContext", "VerifyIsOnMainThread"),
    ];

    private static readonly AssertionMember[] DefaultChecks =
    [
        new("Microsoft.VisualStudio.Shell", "ThreadHelper", "CheckAccess"),
    ];

    internal static bool IsAssertion(IMethodSymbol method, ThreadingRuleConfig configured)
    {
        return Matches(DefaultAssertions, method) || configured.Contains(method.ContainingType, method.Name);
    }

    internal static bool IsCheck(IMethodSymbol method)
    {
        return Matches(DefaultChecks, method);
    }

    internal static bool IsThrowIfNotOnUIThread(IMethodSymbol method)
    {
        return string.Equals(method.Name, "ThrowIfNotOnUIThread", StringComparison.Ordinal)
               && TypeSymbols.IsNamed(method.ContainingType, "ThreadHelper", "Microsoft.VisualStudio.Shell");
    }

    private static bool Matches(AssertionMember[] members, IMethodSymbol method)
    {
        foreach (var member in members)
        {
            if (string.Equals(member.MethodName, method.Name, StringComparison.Ordinal)
                && TypeSymbols.IsNamed(method.ContainingType, member.TypeName, member.Namespace))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class AssertionMember
    {
        internal AssertionMember(string @namespace, string typeName, string methodName)
        {
            Namespace = @namespace;
            TypeName = typeName;
            MethodName = methodName;
        }

        internal string Namespace { get; }

        internal string TypeName { get; }

        internal string MethodName { get; }
    }
}
