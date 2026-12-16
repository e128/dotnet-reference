using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RecordSecretMemberAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128380";

    private const string PrintMembersName = "PrintMembers";

    private const string ToStringName = "ToString";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Secret member printed by record ToString",
        "Record '{0}' contains {1} and uses generated formatting; review the output for secret disclosure",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "The compiler generates a ToString for a record that prints every public instance field and readable property " +
        "name. A secret-named string or byte array then reaches logs or exception messages. Override ToString or " +
        "PrintMembers to redact the member.");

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
            var stringBuilder = start.Compilation.GetTypeByMetadataName("System.Text.StringBuilder");
            start.RegisterSymbolAction(symbolContext => AnalyzeType(symbolContext, stringBuilder), SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, INamedTypeSymbol? stringBuilder)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!type.IsRecord
            || type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || DeclaresFormatting(type, stringBuilder)
            || BaseSealsToString(type)
            || type.Locations.FirstOrDefault(static location => location.IsInSource) is not { } location)
        {
            return;
        }

        var names = SecretMembers(type, stringBuilder);
        if (names.Count is 0)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, type.Name, Describe(names)));
    }

    private static bool DeclaresFormatting(INamedTypeSymbol type, INamedTypeSymbol? stringBuilder)
    {
        return DeclaresToStringOverride(type) || DeclaresPrintMembers(type, stringBuilder);
    }

    private static bool DeclaresToStringOverride(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol { IsImplicitlyDeclared: false, IsStatic: false } method
                && string.Equals(method.Name, ToStringName, StringComparison.Ordinal)
                && method.IsOverride
                && method.Parameters.Length is 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool DeclaresPrintMembers(INamedTypeSymbol type, INamedTypeSymbol? stringBuilder)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol { IsImplicitlyDeclared: false, IsStatic: false } method
                && string.Equals(method.Name, PrintMembersName, StringComparison.Ordinal)
                && method.ReturnType.SpecialType is SpecialType.System_Boolean
                && method.Parameters.Length is 1
                && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, stringBuilder))
            {
                return true;
            }
        }

        return false;
    }

    private static bool BaseSealsToString(INamedTypeSymbol type)
    {
        for (var baseType = type.BaseType; baseType is { SpecialType: not SpecialType.System_Object }; baseType = baseType.BaseType)
        {
            foreach (var member in baseType.GetMembers(ToStringName))
            {
                if (member is IMethodSymbol { IsSealed: true, IsOverride: true, Parameters.Length: 0, IsImplicitlyDeclared: false })
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static List<string> SecretMembers(INamedTypeSymbol type, INamedTypeSymbol? stringBuilder)
    {
        var names = OwnSecretMembers(type);
        var seen = new HashSet<string>(names, StringComparer.Ordinal);
        for (var baseType = type.BaseType; baseType is { IsRecord: true }; baseType = baseType.BaseType)
        {
            if (DeclaresPrintMembers(baseType, stringBuilder))
            {
                break;
            }

            if (DeclaresToStringOverride(baseType))
            {
                AddNewNames(OwnSecretMembers(baseType), seen, names);
            }
        }

        return names;
    }

    private static void AddNewNames(List<string> source, HashSet<string> seen, List<string> names)
    {
        foreach (var name in source)
        {
            if (seen.Add(name))
            {
                names.Add(name);
            }
        }
    }

    private static List<string> OwnSecretMembers(INamedTypeSymbol type)
    {
        var names = new List<string>();
        foreach (var member in type.GetMembers())
        {
            if (member.IsStatic
                || member.DeclaredAccessibility is not Accessibility.Public
                || !IsPrintedSecret(member))
            {
                continue;
            }

            names.Add(member.Name);
        }

        return names;
    }

    private static bool IsPrintedSecret(ISymbol member)
    {
        var type = member switch
        {
            IFieldSymbol { IsImplicitlyDeclared: false } field => field.Type,
            IPropertySymbol { IsIndexer: false, GetMethod: not null, ExplicitInterfaceImplementations.Length: 0 } property => property.Type,
            _ => null,
        };

        return type is not null && IsSecretCarrier(type) && SecretNameMatcher.IsSecretName(member.Name);
    }

    private static bool IsSecretCarrier(ITypeSymbol type)
    {
        return type.SpecialType is SpecialType.System_String
            || type is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Byte };
    }

    private static string Describe(List<string> names)
    {
        return (names.Count is 1 ? "the secret member " : "the secret members ")
            + string.Join(", ", names.Select(static name => "'" + name + "'"));
    }
}
