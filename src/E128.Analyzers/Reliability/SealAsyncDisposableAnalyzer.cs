using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SealAsyncDisposableAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128392";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Seal a class with no virtual DisposeAsyncCore",
        "Seal the class or add a protected virtual DisposeAsyncCore method, so a derived type can release its own resources",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "An unsealed public class that implements IAsyncDisposable without a virtual DisposeAsyncCore method gives derived types no way to join asynchronous disposal.");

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
            var symbols = DisposalSymbols.Create(start.Compilation);
            if (symbols?.DisposeAsyncMethod is null)
            {
                return;
            }

            start.RegisterSymbolAction(symbolContext => AnalyzeType(symbolContext, symbols), SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, DisposalSymbols symbols)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type is not { TypeKind: TypeKind.Class, IsSealed: false, IsAbstract: false }
            || symbols.DisposeAsyncMethod is not { } disposeAsyncMethod
            || !TypeVisibility.IsExternallyVisible(type)
            || FrameworkRequiresUnsealed.Matches(type)
            || !symbols.DeclaresAsyncDisposable(type)
            || symbols.IsDisposable(type)
            || HasVirtualHook(type, symbols)
            || HasOverridableAsyncDisposal(type, disposeAsyncMethod))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, type.Locations[0]));
    }

    private static bool HasOverridableAsyncDisposal(INamedTypeSymbol type, IMethodSymbol disposeAsyncMethod)
    {
        return type.FindImplementationForInterfaceMember(disposeAsyncMethod) is IMethodSymbol { IsSealed: false } implementation
            && (implementation.IsVirtual || implementation.IsAbstract || implementation.IsOverride);
    }

    private static bool HasVirtualHook(INamedTypeSymbol type, DisposalSymbols symbols)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers("DisposeAsyncCore"))
            {
                if (member is IMethodSymbol method && IsVirtualHook(method, symbols))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsVirtualHook(IMethodSymbol method, DisposalSymbols symbols)
    {
        return method is { IsStatic: false, IsGenericMethod: false, Parameters.Length: 0 }
            && symbols.IsValueTask(method.ReturnType)
            && method.DeclaredAccessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal or Accessibility.Public
            && !method.IsSealed
            && (method.IsVirtual || method.IsAbstract || method.IsOverride);
    }
}
