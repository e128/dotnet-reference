using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128339: An enum reflection call runs inside a loop. Ported from ZeroAlloc.Analyzers
///     ZA0803.
/// </summary>
/// <remarks>
///     Enum.GetValues allocates a new array on every call. Enum.GetName and Enum.GetNames
///     walk the reflection metadata. A cached static field removes both costs.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EnumReflectionInLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128339";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Enum reflection call inside a loop",
        "Cache the enum names or values outside the loop",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Enum.GetValues allocates and Enum.GetName walks metadata on each call.");

    private static readonly ImmutableHashSet<string> ReflectionNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetName",
        "GetNames",
        "GetValues");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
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
            var enumType = start.Compilation.GetSpecialType(SpecialType.System_Enum);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, enumType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol enumType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !ReflectionNames.Contains(access.Name.Identifier.ValueText)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, enumType)
            || !LoopContext.IsWithinAnyLoop(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }
}
