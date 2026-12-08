using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128323: Flags a <c lang="csharp">ThreadStaticAttribute</c> on an instance field, an instance
///     auto-property backing field, or an instance field-like event. E128-owned equivalent of
///     VSTHRD116 from Microsoft.VisualStudio.Threading.Analyzers 18.12.1. The rule matches the
///     same shape as the SDK rule CA2259.
/// </summary>
/// <remarks>
///     The attribute has no effect on an instance member. Removing it and making the member static
///     have different meanings, so the rule carries no code fix.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThreadStaticInstanceMemberAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128323";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use ThreadStatic only with static members",
        "ThreadStatic has no effect on the instance member '{0}'. Make the member static, or remove the attribute.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Each object already owns its instance fields, so the runtime keeps no value per thread. Remove the attribute to share the value across threads for each object, or make the member static after you confirm the design.");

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
            if (ThreadStaticSymbols.TryCreate(start.Compilation) is not { } symbols)
            {
                return;
            }

            start.RegisterSymbolAction(symbolContext => AnalyzeField(symbolContext, symbols), SymbolKind.Field);
            start.RegisterSymbolAction(
                symbolContext => AnalyzeAccessor(symbolContext, symbols),
                SymbolKind.Property,
                SymbolKind.Event);
        });
    }

    private static void AnalyzeField(SymbolAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var field = (IFieldSymbol)context.Symbol;
        if (field.IsStatic || field.IsImplicitlyDeclared || field.AssociatedSymbol is not null)
        {
            return;
        }

        Report(context, field, symbols.HasAttribute(field));
    }

    private static void AnalyzeAccessor(SymbolAnalysisContext context, ThreadStaticSymbols symbols)
    {
        var symbol = context.Symbol;
        if (symbol.IsStatic)
        {
            return;
        }

        Report(context, symbol, symbols.HasStorageAttribute(symbol));
    }

    private static void Report(SymbolAnalysisContext context, ISymbol symbol, bool hasAttribute)
    {
        if (!hasAttribute || symbol.Locations.IsEmpty)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, symbol.Locations[0], symbol.Name));
    }
}
