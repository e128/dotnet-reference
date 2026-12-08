using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128312: Flags a blocking call inside an async or Task-returning function. A synchronous method with an
///     accessible Async sibling, <c lang="csharp">Task.Wait</c>, <c lang="csharp">Task.WaitAll</c>,
///     <c lang="csharp">Task.WaitAny</c>, <c lang="csharp">JoinableTaskFactory.Run</c>, and
///     <c lang="csharp">JoinableTask.Join</c> all block the thread that the function should free.
///     Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD103, except that E128008 owns
///     <c lang="csharp">Task.Result</c> and <c lang="csharp">GetAwaiter().GetResult()</c>, and E128092 and E128093
///     own the File and DbConnection or DbCommand calls in a Task-returning method that is not async.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SyncCallInAsyncContextAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128312";

    internal const string SiblingPropertyName = "Sibling";

    private const string AsyncSuffix = "Async";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Call async methods when in an async method",
        "'{0}' blocks the calling thread in an async context. {1}.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A function that already runs asynchronously must not block its thread. Call the Async sibling of a " +
        "synchronous method and await it, and await a task instead of waiting on it.");

    private static readonly DefaultExclusion[] DefaultExclusions =
    [
        new("System.IO", "MemoryStream", ["CopyTo", "Dispose", "Flush", "Read", "Write"]),
        new("System.IO", "UnmanagedMemoryStream", ["CopyTo", "Dispose", "Flush", "Read", "Write"]),
        new("Microsoft.EntityFrameworkCore", "DbContext", ["Add", "AddRange"]),
        new("Microsoft.EntityFrameworkCore", "DbSet", ["Add", "AddRange"]),
        new("Microsoft.EntityFrameworkCore", "IDbContextFactory", ["CreateDbContext"]),
        new("NUnit.Framework", "Assert", ["That"]),
        new("Xunit", "Assert", ["Throws", "ThrowsAny"]),
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var excluded = ThreadingRuleConfig.Read(
                start.Options,
                ThreadingRuleConfig.SyncMethodsToExclude,
                start.CancellationToken);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, excluded),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, ThreadingRuleConfig excluded)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!ThreadingRuleScopes.IsAsyncOrTaskReturning(
                invocation,
                context.SemanticModel,
                context.CancellationToken,
                out var hasAsyncModifier)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method)
        {
            return;
        }

        if (IsBlockingWait(method) || ThreadingRuleSymbols.IsJoinableTaskFactoryRun(method)
                                   || ThreadingRuleSymbols.IsJoinableTaskJoin(method))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), method.Name, "Await the work instead"));
            return;
        }

        if (!hasAsyncModifier && IsOwnedByAsyncIoRules(method))
        {
            return;
        }

        var siblingName = FindSibling(invocation, method, excluded, context);
        if (siblingName is null)
        {
            return;
        }

        var properties = ImmutableDictionary<string, string?>.Empty.Add(SiblingPropertyName, siblingName);
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            properties,
            method.Name,
            "Await '" + siblingName + "' instead."));
    }

    private static bool IsBlockingWait(IMethodSymbol method)
    {
        return method.ContainingType is { } type
               && TypeSymbols.IsNamed(type.OriginalDefinition, "Task", "System.Threading.Tasks")
               && IsWaitMethodName(method.Name);
    }

    private static bool IsWaitMethodName(string name)
    {
        return name switch
        {
            "Wait" or "WaitAll" or "WaitAny" => true,
            _ => false,
        };
    }

    private static bool IsOwnedByAsyncIoRules(IMethodSymbol method)
    {
        return TypeSymbols.IsNamed(method.ContainingType, "File", "System.IO")
               || (method.ReceiverType is { } receiver
                   && TypeSymbols.WalkBaseTypes(
                       receiver,
                       static type => TypeSymbols.IsNamed(type, "DbConnection", "System.Data.Common")
                                      || TypeSymbols.IsNamed(type, "DbCommand", "System.Data.Common")));
    }

    private static string? FindSibling(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        ThreadingRuleConfig excluded,
        SyntaxNodeAnalysisContext context)
    {
        if (method.MethodKind is not (MethodKind.Ordinary or MethodKind.ReducedExtension)
            || method.Name.EndsWith(AsyncSuffix, StringComparison.Ordinal)
            || ThreadingRuleSymbols.IsAwaitable(method.ReturnType))
        {
            return null;
        }

        var receiverType = GetReceiverType(invocation, method, context);
        if (IsExcluded(method, receiverType, excluded))
        {
            return null;
        }

        var siblingName = method.Name + AsyncSuffix;
        foreach (var candidate in EnumerateCandidates(method, receiverType, siblingName))
        {
            if (IsSibling(method, candidate)
                && context.SemanticModel.IsAccessible(invocation.SpanStart, candidate))
            {
                return siblingName;
            }
        }

        return null;
    }

    private static ITypeSymbol? GetReceiverType(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        SyntaxNodeAnalysisContext context)
    {
        return invocation.Expression is MemberAccessExpressionSyntax access
            ? context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type
            : method.ContainingType;
    }

    private static bool IsExcluded(IMethodSymbol method, ITypeSymbol? receiverType, ThreadingRuleConfig excluded)
    {
        return excluded.Contains(method.ContainingType, method.Name)
               || excluded.Contains(receiverType, method.Name)
               || IsDefaultExclusion(method.ContainingType, method.Name)
               || IsDefaultExclusion(receiverType, method.Name);
    }

    private static bool IsDefaultExclusion(ITypeSymbol? type, string methodName)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var exclusion in DefaultExclusions)
        {
            if (TypeSymbols.IsNamed(named.OriginalDefinition, exclusion.TypeName, exclusion.Namespace)
                && Array.IndexOf(exclusion.Methods, methodName) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<IMethodSymbol> EnumerateCandidates(
        IMethodSymbol method,
        ITypeSymbol? receiverType,
        string siblingName)
    {
        foreach (var type in new[] { receiverType, method.ContainingType })
        {
            if (type is null)
            {
                continue;
            }

            foreach (var member in ThreadingRuleSymbols.FindMembers(type, siblingName).OfType<IMethodSymbol>())
            {
                yield return member;
            }

            foreach (var @interface in type.AllInterfaces)
            {
                foreach (var member in @interface.GetMembers(siblingName).OfType<IMethodSymbol>())
                {
                    yield return member;
                }
            }
        }
    }

    private static bool IsSibling(IMethodSymbol method, IMethodSymbol candidate)
    {
        if (candidate.MethodKind is not MethodKind.Ordinary
            || candidate.Arity != method.Arity
            || IsObsolete(candidate))
        {
            return false;
        }

        var isReduced = method.MethodKind is MethodKind.ReducedExtension;
        if (isReduced ? !candidate.IsExtensionMethod : candidate.IsStatic != method.IsStatic)
        {
            return false;
        }

        var siblings = candidate;
        if (method.Arity > 0)
        {
            siblings = candidate.Construct([.. method.TypeArguments]);
        }

        return HasMatchingParameters(method, siblings, isReduced) && HasMatchingReturn(method, siblings);
    }

    private static bool HasMatchingParameters(IMethodSymbol method, IMethodSymbol sibling, bool skipThisParameter)
    {
        var offset = skipThisParameter ? 1 : 0;
        var siblingCount = Math.Max(0, sibling.Parameters.Length - offset);
        if (siblingCount < method.Parameters.Length)
        {
            return false;
        }

        for (var index = 0; index < siblingCount; index++)
        {
            var parameter = sibling.Parameters[index + offset];
            if (index >= method.Parameters.Length)
            {
                if (!parameter.IsOptional && !parameter.IsParams)
                {
                    return false;
                }

                continue;
            }

            var original = method.Parameters[index];
            if (original.RefKind != parameter.RefKind
                || !SymbolEqualityComparer.Default.Equals(original.Type, parameter.Type))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasMatchingReturn(IMethodSymbol method, IMethodSymbol sibling)
    {
        if (!ThreadingRuleSymbols.IsTaskReturning(sibling.ReturnType)
            || sibling.ReturnType is not INamedTypeSymbol returnType)
        {
            return false;
        }

        return method.ReturnsVoid
            ? returnType.Arity is 0
            : returnType.Arity is 1
              && SymbolEqualityComparer.Default.Equals(returnType.TypeArguments[0], method.ReturnType);
    }

    private static bool IsObsolete(ISymbol symbol)
    {
        return symbol.GetAttributes().Any(static attribute =>
            TypeSymbols.IsNamed(attribute.AttributeClass, "ObsoleteAttribute", "System"));
    }

    private sealed class DefaultExclusion
    {
        internal DefaultExclusion(string @namespace, string typeName, string[] methods)
        {
            Namespace = @namespace;
            TypeName = typeName;
            Methods = methods;
        }

        internal string Namespace { get; }

        internal string TypeName { get; }

        internal string[] Methods { get; }
    }
}
