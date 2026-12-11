using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128357: Flags a finalizer with a body. A <c lang="csharp">SafeHandle</c> owns a native
///     resource and releases it without a finalizer on the containing type.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DoNotUseFinalizerAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128357";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Do not use a finalizer",
        "Release the resource through SafeHandle or Dispose instead of a finalizer",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A finalizer runs on the finalizer thread after other objects may be finalized. A SafeHandle owns a native resource and releases it without a finalizer on the containing type.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.DestructorDeclaration);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not DestructorDeclarationSyntax declaration
            || !HasStatements(declaration, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, declaration.Identifier.GetLocation()));
    }

    /// <summary>
    ///     CA1821 owns an empty finalizer and a finalizer whose statements only call conditionally
    ///     emitted methods, so this rule reads only a finalizer that runs a statement CA1821 counts.
    /// </summary>
    private static bool HasStatements(
        DestructorDeclarationSyntax declaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (declaration.ExpressionBody is not null)
        {
            return !IsConditionalCall(declaration.ExpressionBody.Expression, semanticModel, cancellationToken);
        }

        if (declaration.Body is not { Statements.Count: > 0 } body)
        {
            return false;
        }

        foreach (var statement in body.Statements)
        {
            if (statement is not ExpressionStatementSyntax { Expression: var expression }
                || !IsConditionalCall(expression, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsConditionalCall(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol is IMethodSymbol { IsConditional: true };
    }
}
