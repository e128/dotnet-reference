using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Testing;

/// <summary>
///     E128375: Reports an NUnit <c lang="csharp">[TestCaseSource]</c> or
///     <c lang="csharp">[ValueSource]</c> attribute that names its data source with a string
///     literal. A literal does not follow a rename, so the test fails at run time. The
///     <c lang="csharp">nameof</c> form fails at compile time instead.
/// </summary>
/// <remarks>
///     The rule reads the constructor symbol, so it reports only the overloads whose first
///     parameter is the source name. The <c lang="csharp">(Type, string)</c> overload names a
///     member on another type and stays silent. The rule registers only when the compilation
///     declares one of the two NUnit attribute types.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestCaseSourceNameofAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128375";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Test data source is named by a string",
        "Data source '{0}' is named by a string; use nameof so a rename stays safe",
        "E128-Testing",
        DiagnosticSeverity.Warning,
        true);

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
            var sourceTypes = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
            sourceTypes.AddRange(MetadataTypes.Find(start.Compilation, "NUnit.Framework.TestCaseSourceAttribute"));
            sourceTypes.AddRange(MetadataTypes.Find(start.Compilation, "NUnit.Framework.ValueSourceAttribute"));

            if (sourceTypes.Count is 0)
            {
                return;
            }

            var types = sourceTypes.ToImmutable();

            start.RegisterSyntaxNodeAction(
                attributeContext => AnalyzeAttribute(attributeContext, types),
                SyntaxKind.Attribute);
        });
    }

    private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> sourceTypes)
    {
        var attribute = (AttributeSyntax)context.Node;

        if (attribute.ArgumentList is not { Arguments.Count: > 0 } argumentList)
        {
            return;
        }

        var argument = argumentList.Arguments[0];
        if (argument.NameEquals is not null
            || argument.Expression is not LiteralExpressionSyntax literal
            || !literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(attribute, context.CancellationToken).Symbol is not IMethodSymbol constructor
            || !MetadataTypes.Contains(sourceTypes, constructor.ContainingType)
            || constructor.Parameters.Length is 0
            || constructor.Parameters[0].Type.SpecialType is not SpecialType.System_String)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, literal.GetLocation(), literal.Token.ValueText));
    }
}
