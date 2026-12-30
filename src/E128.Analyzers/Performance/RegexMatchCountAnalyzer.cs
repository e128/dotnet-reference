using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     Reports a <see cref="System.Text.RegularExpressions.Regex" /> match collection used only for its count.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RegexMatchCountAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128481";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Regular expression creates matches just to count them",
        "Consider Regex.Count when only the match count is needed",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "Regex.Count counts matches without materializing a MatchCollection.");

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
            var regex = start.Compilation.GetTypeByMetadataName("System.Text.RegularExpressions.Regex");
            var matches = start.Compilation.GetTypeByMetadataName("System.Text.RegularExpressions.MatchCollection");
            if (regex is null || matches is null || !regex.GetMembers("Count").OfType<IMethodSymbol>().Any(IsInstanceCount))
            {
                return;
            }

            start.RegisterOperationAction(action => Analyze(action, regex, matches), OperationKind.PropertyReference);
        });
    }

    private static bool IsInstanceCount(IMethodSymbol method)
    {
        return !method.IsStatic && method.Parameters.Length is 1
               && method.Parameters[0].Type.SpecialType is SpecialType.System_String;
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol regex, INamedTypeSymbol matches)
    {
        var property = (IPropertyReferenceOperation)context.Operation;
        if (!string.Equals(property.Property.Name, "Count", StringComparison.Ordinal)
            || !SymbolEqualityComparer.Default.Equals(property.Property.ContainingType, matches)
            || property.Instance is not IInvocationOperation { TargetMethod: var method }
            || !IsInstanceCount(method)
            || !string.Equals(method.Name, "Matches", StringComparison.Ordinal)
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, regex))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, property.Syntax.GetLocation()));
    }
}
