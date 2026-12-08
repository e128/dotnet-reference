using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128304: Flags a call to <c lang="csharp">JoinableTaskFactory.SwitchToMainThreadAsync</c>
///     whose awaitable is discarded. Without <c lang="csharp">await</c>, the call does not switch
///     threads. The rule covers an expression statement, a void expression-bodied function, and a
///     lambda that converts to a void delegate. E128 equivalent of
///     Microsoft.VisualStudio.Threading.Analyzers VSTHRD004. The rule reports the discarded shapes
///     only, so a stored or chained awaitable stays silent.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnawaitedSwitchToMainThreadAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128304";

    private const string FactoryMetadataName = "Microsoft.VisualStudio.Threading.JoinableTaskFactory";
    private const string MethodName = "SwitchToMainThreadAsync";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Await SwitchToMainThreadAsync",
        "The result of '{0}' is discarded, so the call does not switch threads. Await the call.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "JoinableTaskFactory.SwitchToMainThreadAsync returns an awaitable. The thread switches only when " +
        "the caller awaits it. A call used as a statement does nothing.");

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
            _ = MetadataTypes.TryRegisterForTypes(
                start,
                FactoryMetadataName,
                Analyze,
                SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> factories)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (ThreadingInvocationSyntax.GetNameNode(invocation) is not { } nameNode
            || !string.Equals(nameNode.Identifier.ValueText, MethodName, StringComparison.Ordinal))
        {
            return;
        }

        if (!IsDiscarded(invocation, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.Contains(factories, method.ContainingType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, nameNode.GetLocation(), MethodName));
    }

    private static bool IsDiscarded(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        switch (invocation.Parent)
        {
            case ExpressionStatementSyntax:
                return true;

            case ArrowExpressionClauseSyntax { Parent: MethodDeclarationSyntax method }:
                return IsVoid(method.ReturnType);

            case ArrowExpressionClauseSyntax { Parent: LocalFunctionStatementSyntax localFunction }:
                return IsVoid(localFunction.ReturnType);

            case AnonymousFunctionExpressionSyntax lambda when lambda.ExpressionBody == invocation:
                return semanticModel.GetSymbolInfo(lambda, cancellationToken).Symbol is IMethodSymbol { ReturnsVoid: true };

            default:
                return false;
        }
    }

    private static bool IsVoid(TypeSyntax type)
    {
        return type is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword);
    }
}
