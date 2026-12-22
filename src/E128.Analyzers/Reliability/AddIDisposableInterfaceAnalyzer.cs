using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AddIDisposableInterfaceAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128388";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Add IDisposable interface",
        "Declare IDisposable on the type, because a using statement or a container cannot call this Dispose method",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A class with a public parameterless Dispose method that does not implement IDisposable hides the method from using statements, dependency injection containers, and disposal analyzers.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["Dispose"], start.CancellationToken))
            {
                return;
            }

            var symbols = DisposalSymbols.Create(start.Compilation);
            if (symbols is null)
            {
                return;
            }

            start.RegisterSymbolAction(symbolContext => AnalyzeMethod(symbolContext, symbols), SymbolKind.Method);
        });
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context, DisposalSymbols symbols)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!IsDisposeMethodWithoutInterface(method, symbols))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, method.Locations[0]));
    }

    private static bool IsDisposeMethodWithoutInterface(IMethodSymbol method, DisposalSymbols symbols)
    {
        return method is
        {
            MethodKind: MethodKind.Ordinary,
            DeclaredAccessibility: Accessibility.Public,
            IsStatic: false,
            IsOverride: false,
            IsGenericMethod: false,
            ReturnsVoid: true,
            Parameters.Length: 0,
            ContainingType.TypeKind: TypeKind.Class,
        }
            && string.Equals(method.Name, "Dispose", StringComparison.Ordinal)
            && !symbols.IsDisposable(method.ContainingType);
    }
}
