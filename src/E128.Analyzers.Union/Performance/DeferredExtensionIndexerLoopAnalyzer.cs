using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128434: Reports an element access bound to an extension indexer on a deferred sequence
///     inside a loop, where the index changes with the loop variable. The bound indexer walks the
///     sequence on every access, so an indexed loop turns an O(n) walk into O(n²) work.
///     Materializing the sequence changes deferred evaluation, so the rule offers no fix.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeferredExtensionIndexerLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = UnionRuleIds.DeferredExtensionIndexerLoop;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Deferred sequence extension indexer inside a loop",
        "This extension indexer walks the deferred sequence on every iteration. Materialize the sequence before the loop.",
        "E128-Performance",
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
            var enumerable = start.Compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1");
            if (enumerable is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeElementAccess(nodeContext, enumerable),
                SyntaxKind.ElementAccessExpression);
        });
    }

    private static void AnalyzeElementAccess(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol enumerable)
    {
        var elementAccess = (ElementAccessExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(elementAccess, context.CancellationToken).Symbol
                is not IPropertySymbol { IsIndexer: true, ContainingType.IsExtension: true })
        {
            return;
        }

        var receiverType = context.SemanticModel.GetTypeInfo(elementAccess.Expression, context.CancellationToken).Type;
        if (receiverType is null
            || !IsGenericEnumerable(receiverType, enumerable)
            || HasInstanceIndexer(receiverType))
        {
            return;
        }

        var body = LoopContext.FindEnclosingLoopBody(elementAccess);
        if (body is null
            || !LoopContext.ReferencesLoopVariable(elementAccess, body, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, elementAccess.GetLocation()));
    }

    private static bool IsGenericEnumerable(ITypeSymbol type, INamedTypeSymbol enumerable)
    {
        if (TypeSymbols.MatchesOriginalDefinition(type, enumerable))
        {
            return true;
        }

        return type.AllInterfaces.Any(@interface => TypeSymbols.MatchesOriginalDefinition(@interface, enumerable));
    }

    private static bool HasInstanceIndexer(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol || type.SpecialType is SpecialType.System_String)
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        for (var current = named; current is not null; current = current.BaseType)
        {
            if (HasIndexer(current))
            {
                return true;
            }
        }

        foreach (var @interface in named.AllInterfaces)
        {
            if (HasIndexer(@interface))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasIndexer(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IPropertySymbol { IsIndexer: true })
            {
                return true;
            }
        }

        return false;
    }
}
