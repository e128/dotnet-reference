using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128331: A concurrent dictionary is enumerated through Keys or Values. Ported from
///     ZeroAlloc.Analyzers ZA0111.
/// </summary>
/// <remarks>
///     Each Keys or Values read takes every lock and copies the contents into a new
///     collection. Enumerating the dictionary itself takes no lock and copies nothing.
///     A stored snapshot stays silent, because a consistent copy can be the intent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConcurrentDictionaryKeysValuesEnumerationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128331";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Enumerate the concurrent dictionary instead of its Keys or Values",
        "Enumerate the dictionary instead of a locked Keys or Values snapshot",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "ConcurrentDictionary.Keys and Values copy a locked snapshot. Enumerate the dictionary directly.");

    private static readonly ImmutableHashSet<string> NonEnumeratingNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Any",
        "Count",
        "LongCount");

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
            var dictionaryType = start.Compilation.GetTypeByMetadataName(
                "System.Collections.Concurrent.ConcurrentDictionary`2");
            if (dictionaryType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeMemberAccess(nodeContext, dictionaryType),
                SyntaxKind.SimpleMemberAccessExpression);
        });
    }

    private static void AnalyzeMemberAccess(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol dictionaryType)
    {
        var access = (MemberAccessExpressionSyntax)context.Node;
        var name = access.Name.Identifier.ValueText;
        if ((!string.Equals(name, "Keys", StringComparison.Ordinal)
                && !string.Equals(name, "Values", StringComparison.Ordinal))
            || context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type is not INamedTypeSymbol receiver
            || !SymbolEqualityComparer.Default.Equals(receiver.OriginalDefinition, dictionaryType)
            || !IsEnumerated(access))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, access.GetLocation()));
    }

    private static bool IsEnumerated(MemberAccessExpressionSyntax access)
    {
        if (access.Parent is ForEachStatementSyntax statement && statement.Expression == access)
        {
            return true;
        }

        if (access.Parent is not MemberAccessExpressionSyntax outer)
        {
            return false;
        }

        return !NonEnumeratingNames.Contains(outer.Name.Identifier.ValueText);
    }
}
