using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Testing;

/// <summary>
///     E128062: Flags <c lang="csharp">ReferenceAssemblies.Net.Net80</c> / <c lang="csharp">Net90</c> usages and
///     <c lang="csharp">new ReferenceAssemblies("net8.0", ...)</c> calls in test code
///     when the configured minimum framework version is higher. Tests that use older reference
///     assemblies may miss API availability issues specific to the production target framework.
///     Configurable via <c lang="csharp">e128_minimum_framework_version</c> in <c lang="csharp">.globalconfig</c>
///     (default: 100).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StaleReferenceAssembliesAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128062";
    internal const string MinimumVersionOptionKey = "e128_minimum_framework_version";

    /// <summary>
    ///     Default minimum framework version: 100 = net10.0.
    /// </summary>
    internal const int DefaultMinimumVersion = 100;

    private static readonly ImmutableDictionary<string, int> KnownVersions =
        ImmutableDictionary.CreateRange(StringComparer.Ordinal,
            [
                new KeyValuePair<string, int>("Net60", 60),
                new KeyValuePair<string, int>("Net70", 70),
                new KeyValuePair<string, int>("Net80", 80),
                new KeyValuePair<string, int>("Net90", 90),
                new KeyValuePair<string, int>("Net100", 100),
                new KeyValuePair<string, int>("Net110", 110)
            ]);

    internal static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Test uses outdated ReferenceAssemblies — does not match project target framework",
        "ReferenceAssemblies.Net.{0} is outdated — use Net{1} to match the project target framework",
        "E128-Testing",
        DiagnosticSeverity.Warning,
        true,
        "Tests using older ReferenceAssemblies (e.g., Net80 when the project targets net10.0) " +
        "may miss API availability issues. Set e128_minimum_framework_version in .globalconfig to match the project TFM.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterSyntaxNodeAction(AnalyzeMemberAccess, SyntaxKind.SimpleMemberAccessExpression);
        context.RegisterSyntaxNodeAction(AnalyzeCreation, SyntaxKind.ObjectCreationExpression);
    }

    private static void AnalyzeMemberAccess(SyntaxNodeAnalysisContext context)
    {
        var memberAccess = (MemberAccessExpressionSyntax)context.Node;

        if (!TryMatchPattern(memberAccess, out var versionName, out var versionNumber)
            || !IsReferenceAssembliesNetProperty(memberAccess, context))
        {
            return;
        }

        ReportIfStale(context, memberAccess.GetLocation(), versionNumber, versionName);
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context)
    {
        var creation = (ObjectCreationExpressionSyntax)context.Node;
        if (creation.ArgumentList is not { Arguments.Count: > 0 } arguments
            || !IsReferenceAssembliesConstructor(creation, context)
            || !TryGetConstantString(arguments.Arguments[0].Expression, context, out var targetFramework)
            || !TryGetFrameworkVersion(targetFramework, out var versionNumber, out var versionName))
        {
            return;
        }

        ReportIfStale(context, creation.GetLocation(), versionNumber, versionName);
    }

    private static void ReportIfStale(
        SyntaxNodeAnalysisContext context,
        Location location,
        int versionNumber,
        string versionName)
    {
        var minimumVersion = GetMinimumVersion(context);
        if (versionNumber >= minimumVersion)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            location,
            ImmutableDictionary.CreateRange(
                [
                    new KeyValuePair<string, string?>(MinimumVersionOptionKey, minimumVersion.ToString(CultureInfo.InvariantCulture))
                ]),
            versionName,
            minimumVersion));
    }

    private static bool IsReferenceAssembliesConstructor(
        ObjectCreationExpressionSyntax creation,
        SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol
                   is IMethodSymbol { MethodKind: MethodKind.Constructor, ContainingType: { } type }
               && TypeSymbols.IsNamed(type, "ReferenceAssemblies", "Microsoft.CodeAnalysis.Testing");
    }

    private static bool TryGetConstantString(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        out string value)
    {
        var constant = context.SemanticModel.GetConstantValue(expression, context.CancellationToken);
        if (constant.HasValue && constant.Value is string text)
        {
            value = text;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static bool TryGetFrameworkVersion(
        string targetFramework,
        out int versionNumber,
        out string versionName)
    {
        versionNumber = 0;
        versionName = string.Empty;
        const string prefix = "net";
        const string suffix = ".0";
        const int majorToMinor = 10;
        if (!targetFramework.StartsWith(prefix, StringComparison.Ordinal)
            || !targetFramework.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        var digits = targetFramework.Substring(
            prefix.Length,
            targetFramework.Length - prefix.Length - suffix.Length);
        if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || major <= 0)
        {
            return false;
        }

        versionNumber = major * majorToMinor;
        versionName = "Net" + versionNumber.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryMatchPattern(
        MemberAccessExpressionSyntax memberAccess,
        out string versionName,
        out int versionNumber)
    {
        versionName = string.Empty;
        versionNumber = 0;

        if (memberAccess.Name is not IdentifierNameSyntax versionIdentifier)
        {
            return false;
        }

        versionName = versionIdentifier.Identifier.ValueText;
        if (!KnownVersions.TryGetValue(versionName, out versionNumber))
        {
            return false;
        }

        if (memberAccess.Expression is not MemberAccessExpressionSyntax netAccess ||
            !string.Equals(netAccess.Name.Identifier.ValueText, "Net", StringComparison.Ordinal))
        {
            return false;
        }

        return netAccess.Expression is IdentifierNameSyntax refAssembliesIdentifier
               && string.Equals(refAssembliesIdentifier.Identifier.ValueText, "ReferenceAssemblies", StringComparison.Ordinal);
    }

    private static bool IsReferenceAssembliesNetProperty(
        MemberAccessExpressionSyntax memberAccess,
        SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken).Symbol;
        return symbol is IPropertySymbol propertySymbol
               && propertySymbol.ContainingType is not null
               && string.Equals(propertySymbol.ContainingType.Name, "Net", StringComparison.Ordinal)
               && propertySymbol.ContainingType.ContainingType is not null
               && string.Equals(propertySymbol.ContainingType.ContainingType.Name, "ReferenceAssemblies", StringComparison.Ordinal);
    }

    internal static int GetMinimumVersion(SyntaxNodeAnalysisContext context)
    {
        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(context.Node.SyntaxTree);

        return options.TryGetValue(MinimumVersionOptionKey, out var rawValue)
               && int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var version)
               && version > 0
            ? version
            : DefaultMinimumVersion;
    }
}
