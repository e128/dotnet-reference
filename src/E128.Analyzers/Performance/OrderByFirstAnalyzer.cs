using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OrderByFirstAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128009";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use MinBy/MaxBy instead of OrderBy().First()",
        "Replace OrderBy/OrderByDescending + First/FirstOrDefault with MinBy/MaxBy for O(n) instead of O(n log n)",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static startContext =>
        {
            if (startContext.Compilation.GetTypeByMetadataName("System.Linq.Enumerable") is not { } enumerable)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, enumerable),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol enumerable)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (!IsFirstOrFirstOrDefault(invocation, out var outerAccess, out var outerName))
        {
            return;
        }

        if (!IsOrderByWithSingleArg(outerAccess, out var innerInvocation))
        {
            return;
        }

        var outerSymbol = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol;
        if (outerSymbol is not IMethodSymbol outerMethod
            || !IsEnumerableMethod(outerMethod, outerName, enumerable))
        {
            return;
        }

        var innerSymbol = context.SemanticModel.GetSymbolInfo(innerInvocation, context.CancellationToken).Symbol;
        if (innerSymbol is not IMethodSymbol innerMethod
            || !IsOrderByMethod(innerMethod, enumerable))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsFirstOrFirstOrDefault(
        InvocationExpressionSyntax invocation,
        [NotNullWhen(true)] out MemberAccessExpressionSyntax? outerAccess,
        [NotNullWhen(true)] out string? name)
    {
        outerAccess = null;
        name = null;

        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        var memberName = access.Name.Identifier.ValueText;
        if (!string.Equals(memberName, "First", StringComparison.Ordinal)
            && !string.Equals(memberName, "FirstOrDefault", StringComparison.Ordinal))
        {
            return false;
        }

        if (invocation.ArgumentList.Arguments.Any())
        {
            return false;
        }

        outerAccess = access;
        name = memberName;
        return true;
    }

    private static bool IsOrderByWithSingleArg(
        MemberAccessExpressionSyntax outerAccess,
        [NotNullWhen(true)] out InvocationExpressionSyntax? innerInvocation)
    {
        innerInvocation = null;

        if (outerAccess.Expression is not InvocationExpressionSyntax inner)
        {
            return false;
        }

        if (inner.Expression is not MemberAccessExpressionSyntax innerAccess)
        {
            return false;
        }

        var innerName = innerAccess.Name.Identifier.ValueText;
        if (!string.Equals(innerName, "OrderBy", StringComparison.Ordinal)
            && !string.Equals(innerName, "OrderByDescending", StringComparison.Ordinal))
        {
            return false;
        }

        if (inner.ArgumentList.Arguments.Count is not 1)
        {
            return false;
        }

        innerInvocation = inner;
        return true;
    }

    private static bool IsOrderByMethod(IMethodSymbol method, INamedTypeSymbol enumerable)
    {
        var original = method.ReducedFrom ?? method;

        return (string.Equals(original.Name, "OrderBy", StringComparison.Ordinal)
                || string.Equals(original.Name, "OrderByDescending", StringComparison.Ordinal))
            && IsFromEnumerable(original, enumerable);
    }

    private static bool IsEnumerableMethod(IMethodSymbol method, string name, INamedTypeSymbol enumerable)
    {
        var original = method.ReducedFrom ?? method;

        return string.Equals(original.Name, name, StringComparison.Ordinal)
            && IsFromEnumerable(original, enumerable);
    }

    private static bool IsFromEnumerable(IMethodSymbol method, INamedTypeSymbol enumerable)
    {
        return SymbolEqualityComparer.Default.Equals(method.ContainingType, enumerable);
    }
}
