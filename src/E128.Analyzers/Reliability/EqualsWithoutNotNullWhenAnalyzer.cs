using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EqualsWithoutNotNullWhenAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128393";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Equals parameter without NotNullWhen",
        "Annotate parameter '{0}' with NotNullWhen(true)",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "An Equals method with a nullable reference parameter should carry [NotNullWhen(true)], so a caller sees that a true result proves the argument is not null.");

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
            var attribute = FrameworkTypes.ResolveUnique(start.Compilation, "System.Diagnostics.CodeAnalysis.NotNullWhenAttribute");
            if (attribute is null)
            {
                return;
            }

            var equatable = FrameworkTypes.ResolveUnique(start.Compilation, "System.IEquatable`1");
            start.RegisterSymbolAction(symbolContext => Analyze(symbolContext, attribute, equatable), SymbolKind.Method);
        });
    }

    private static void Analyze(
        SymbolAnalysisContext context,
        INamedTypeSymbol notNullWhenAttribute,
        INamedTypeSymbol? equatable)
    {
        if (context.Symbol is not IMethodSymbol method || !IsEligibleMethod(method))
        {
            return;
        }

        var parameter = method.Parameters[0];
        if (!IsMissingNotNullWhen(method, parameter, equatable, notNullWhenAttribute))
        {
            return;
        }

        if ((parameter.Locations.FirstOrDefault() ?? method.Locations.FirstOrDefault()) is not { } location)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, parameter.Name));
    }

    private static bool IsEligibleMethod(IMethodSymbol method)
    {
        return IsEqualsMethod(method)
            && method.ReturnType.SpecialType is SpecialType.System_Boolean
            && method.Parameters.Length is 1
            && !method.IsStatic
            && !method.ContainingType.IsValueType;
    }

    private static bool IsMissingNotNullWhen(
        IMethodSymbol method,
        IParameterSymbol parameter,
        INamedTypeSymbol? equatable,
        INamedTypeSymbol notNullWhenAttribute)
    {
        return parameter.Type.IsReferenceType
            && parameter.NullableAnnotation is NullableAnnotation.Annotated
            && IsEqualsContract(method, parameter, equatable)
            && !HasNotNullWhenTrue(parameter, notNullWhenAttribute);
    }

    private static bool IsEqualsMethod(IMethodSymbol method)
    {
        if (string.Equals(method.Name, "Equals", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var implementation in method.ExplicitInterfaceImplementations)
        {
            if (string.Equals(implementation.Name, "Equals", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsEqualsContract(IMethodSymbol method, IParameterSymbol parameter, INamedTypeSymbol? equatable)
    {
        if (method.IsOverride
            && parameter.Type.SpecialType is SpecialType.System_Object
            && OverridesObjectEquals(method))
        {
            return true;
        }

        if (equatable is null)
        {
            return false;
        }

        var containingType = method.ContainingType;
        foreach (var interfaceType in containingType.AllInterfaces)
        {
            if (!SymbolEqualityComparer.Default.Equals(interfaceType.OriginalDefinition, equatable))
            {
                continue;
            }

            var interfaceEquals = FindSingleParameterEquals(interfaceType);
            if (interfaceEquals is not null
                && SymbolEqualityComparer.Default.Equals(
                    containingType.FindImplementationForInterfaceMember(interfaceEquals),
                    method))
            {
                return true;
            }
        }

        return false;
    }

    private static IMethodSymbol? FindSingleParameterEquals(INamedTypeSymbol interfaceType)
    {
        foreach (var member in interfaceType.GetMembers("Equals"))
        {
            if (member is IMethodSymbol { Parameters.Length: 1 } method)
            {
                return method;
            }
        }

        return null;
    }

    private static bool OverridesObjectEquals(IMethodSymbol method)
    {
        for (var current = method.OverriddenMethod; current is not null; current = current.OverriddenMethod)
        {
            if (current.ContainingType.SpecialType is SpecialType.System_Object)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasNotNullWhenTrue(IParameterSymbol parameter, INamedTypeSymbol attribute)
    {
        foreach (var applied in parameter.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(applied.AttributeClass, attribute)
                && applied.ConstructorArguments.Length is 1
                && applied.ConstructorArguments[0].Value is true)
            {
                return true;
            }
        }

        return false;
    }
}
