using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Unsafe;

/// <summary>
///     E128200: Reports managed and unmanaged <c lang="csharp">delegate*</c> types because they require an unsafe context.
///     E128128 separately checks the lifetime of delegates passed to <c lang="csharp">Marshal.GetFunctionPointerForDelegate</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FunctionPointerTypeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128200";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Do not declare a function pointer type",
        "Function pointer type '{0}' requires an unsafe context. Prefer a managed delegate where the signature and calling convention allow it.",
        "E128-Unsafe",
        DiagnosticSeverity.Warning,
        true,
        "This policy applies to managed and unmanaged function pointer types. " +
        "E128128 separately checks the lifetime of delegates passed to Marshal.GetFunctionPointerForDelegate.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeFunctionPointer, SyntaxKind.FunctionPointerType);
    }

    private static void AnalyzeFunctionPointer(SyntaxNodeAnalysisContext context)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, context.Node.GetLocation(), context.Node.ToString()));
    }
}
