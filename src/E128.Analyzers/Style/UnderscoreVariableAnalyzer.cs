using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Style;

/// <summary>
///     E128374: Reports a variable whose identifier is exactly <c lang="csharp">_</c> but which
///     binds to a real symbol. A reader takes the name for a discard, yet the variable holds a
///     value, keeps its scope, and can be read later. The rule covers a local declaration, a
///     <c lang="csharp">using</c> variable, a <c lang="csharp">for</c> declaration, a
///     <c lang="csharp">foreach</c> variable, a <c lang="csharp">catch</c> declaration, and a
///     pattern variable.
/// </summary>
/// <remarks>
///     The rule asks the semantic model for the declared symbol, so a true discard stays silent:
///     <c lang="csharp">_ = expression;</c>, <c lang="csharp">out _</c>,
///     <c lang="csharp">is int _</c>, and a lambda parameter named <c lang="csharp">_</c> never
///     declare a local.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnderscoreVariableAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128374";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Variable is named underscore",
        "Variable '_' is a real symbol, not a discard; give it a descriptive name",
        "E128-Style",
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
        context.RegisterSyntaxNodeAction(AnalyzeDeclarator, SyntaxKind.VariableDeclarator);
        context.RegisterSyntaxNodeAction(AnalyzeForEach, SyntaxKind.ForEachStatement);
        context.RegisterSyntaxNodeAction(AnalyzeCatch, SyntaxKind.CatchDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeDesignation, SyntaxKind.SingleVariableDesignation);
    }

    private static void AnalyzeDeclarator(SyntaxNodeAnalysisContext context)
    {
        var declarator = (VariableDeclaratorSyntax)context.Node;
        Report(context, declarator.Identifier, declarator);
    }

    private static void AnalyzeForEach(SyntaxNodeAnalysisContext context)
    {
        var statement = (ForEachStatementSyntax)context.Node;
        Report(context, statement.Identifier, statement);
    }

    private static void AnalyzeCatch(SyntaxNodeAnalysisContext context)
    {
        var declaration = (CatchDeclarationSyntax)context.Node;
        Report(context, declaration.Identifier, declaration);
    }

    private static void AnalyzeDesignation(SyntaxNodeAnalysisContext context)
    {
        var designation = (SingleVariableDesignationSyntax)context.Node;
        Report(context, designation.Identifier, designation);
    }

    private static void Report(SyntaxNodeAnalysisContext context, SyntaxToken identifier, SyntaxNode declaration)
    {
        if (!string.Equals(identifier.ValueText, "_", StringComparison.Ordinal))
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not ILocalSymbol)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation()));
    }
}
