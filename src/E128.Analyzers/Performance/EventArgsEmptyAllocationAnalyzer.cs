using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128276: Flags a parameterless <c lang="csharp">System.EventArgs</c> construction. The type
///     carries no event data, so the shared <c lang="csharp">EventArgs.Empty</c> instance avoids an
///     allocation. Ported from PerformanceSharp.Analyzers PSH1022.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EventArgsEmptyAllocationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128276";

    private const string EventArgsMetadataName = "System.EventArgs";

    private const string EventArgsName = "EventArgs";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use EventArgs.Empty instead of a new EventArgs",
        "A parameterless EventArgs allocation has no event data. Use EventArgs.Empty.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "The base EventArgs type carries no event data. EventArgs.Empty returns the shared instance " +
        "and avoids one allocation per raise.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        var eventArgsTypes = MetadataTypes.Find(context.Compilation, EventArgsMetadataName);
        if (eventArgsTypes.IsEmpty)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeCreation(nodeContext, eventArgsTypes),
            SyntaxKind.ObjectCreationExpression,
            SyntaxKind.ImplicitObjectCreationExpression);
    }

    private static void AnalyzeCreation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> eventArgsTypes)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;

        if (creation.Initializer is not null)
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type;
        if (!MetadataTypes.Contains(eventArgsTypes, type))
        {
            return;
        }

        if (creation is ObjectCreationExpressionSyntax explicitCreation && !IsNamedEventArgs(explicitCreation.Type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
    }

    private static bool IsNamedEventArgs(TypeSyntax type)
    {
        return type switch
        {
            IdentifierNameSyntax identifier =>
                string.Equals(identifier.Identifier.ValueText, EventArgsName, StringComparison.Ordinal),
            QualifiedNameSyntax qualified =>
                string.Equals(qualified.Right.Identifier.ValueText, EventArgsName, StringComparison.Ordinal),
            AliasQualifiedNameSyntax alias =>
                string.Equals(alias.Name.Identifier.ValueText, EventArgsName, StringComparison.Ordinal),
            _ => false
        };
    }
}
