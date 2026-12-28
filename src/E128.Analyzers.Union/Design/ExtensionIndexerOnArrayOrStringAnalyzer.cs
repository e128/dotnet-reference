using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128433: Reports an extension indexer declared on an array or a string receiver. C# 15
///     element access never considers an extension indexer for an array or a string, so the
///     declaration is dead API. The compiler reports no diagnostic on the declaration.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExtensionIndexerOnArrayOrStringAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = UnionRuleIds.ExtensionIndexerOnArrayOrString;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Extension indexer on an array or string is ignored",
        "Element access on {0} ignores this extension indexer. Remove it or change the receiver type.",
        "E128-Design",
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

        context.RegisterSyntaxNodeAction(AnalyzeIndexer, SyntaxKind.IndexerDeclaration);
    }

    private static void AnalyzeIndexer(SyntaxNodeAnalysisContext context)
    {
        var indexer = (IndexerDeclarationSyntax)context.Node;
        if (indexer.Parent is not ExtensionBlockDeclarationSyntax { ParameterList: { Parameters.Count: > 0 } parameters })
        {
            return;
        }

        var receiverParameter = parameters.Parameters[0];
        if (context.SemanticModel.GetDeclaredSymbol(receiverParameter, context.CancellationToken)
                is not IParameterSymbol { Type: { } receiverType })
        {
            return;
        }

        var isArray = receiverType is IArrayTypeSymbol;
        if (!isArray && receiverType.SpecialType is not SpecialType.System_String)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            indexer.ThisKeyword.GetLocation(),
            isArray ? "an array" : "a string"));
    }
}
