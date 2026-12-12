using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128365: Flags a method or property whose declared return type is a tuple with a nullable
///     <c lang="csharp">string</c> element named <c lang="csharp">Error</c>. The tuple defines no
///     error type, so every caller writes its own null check and the signature cannot say which
///     failures it reports. Return a result type that names the error instead.
/// </summary>
/// <remarks>
///     The rule reads the declared type through <c lang="csharp">Task&lt;T&gt;</c> and
///     <c lang="csharp">ValueTask&lt;T&gt;</c>. It requires the element name, so an unnamed error
///     string, or a string documented as the error, stays quiet. It skips an override, an
///     explicit interface implementation, and the implementing part of a partial method, because
///     the declaring signature already reports the shape. A symbol action does not see a local
///     function, so that form stays quiet too.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullableErrorTupleAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128365";

    private const string ErrorElementName = "Error";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Return a result type instead of a nullable error string in a tuple",
        "The return type carries '{0}' as a nullable string. Return a result type that names its error.",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "A tuple with a nullable error string defines no error type. Each caller writes its own null check, and the signature does not say which failures it reports.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeSymbol, SymbolKind.Method, SymbolKind.Property);
    }

    private static void AnalyzeSymbol(SymbolAnalysisContext context)
    {
        var symbol = context.Symbol;
        if (IsSkipped(symbol) || ReturnTypes.Get(symbol) is not { } declared)
        {
            return;
        }

        if (UnwrapAsyncResult(declared) is not INamedTypeSymbol { IsTupleType: true } tuple)
        {
            return;
        }

        foreach (var element in tuple.TupleElements)
        {
            if (!IsNullableErrorString(element))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, symbol.Locations[0], element.Name));
            return;
        }
    }

    private static bool IsSkipped(ISymbol symbol)
    {
        if (symbol.IsImplicitlyDeclared || PartialMembers.IsImplementationPart(symbol))
        {
            return true;
        }

        return symbol is IMethodSymbol { IsOverride: true }
            or IMethodSymbol { MethodKind: MethodKind.ExplicitInterfaceImplementation }
            or IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet };
    }

    private static ITypeSymbol UnwrapAsyncResult(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { Arity: 1 } named && TaskTypes.IsTaskOrValueTask(named)
            ? named.TypeArguments[0]
            : type;
    }

    private static bool IsNullableErrorString(IFieldSymbol element)
    {
        return string.Equals(element.Name, ErrorElementName, StringComparison.Ordinal)
               && element.Type.SpecialType is SpecialType.System_String
               && element.Type.NullableAnnotation is NullableAnnotation.Annotated;
    }
}
