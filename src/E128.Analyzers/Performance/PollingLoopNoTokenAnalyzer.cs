using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PollingLoopNoTokenAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128211";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Task.Delay in a loop has no cancellation token",
        "'Task.Delay' in a loop does not observe cancellation — pass a CancellationToken",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static startContext =>
        {
            var task = startContext.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
            var cancellationToken = startContext.Compilation.GetTypeByMetadataName(
                "System.Threading.CancellationToken");
            if (task is null || cancellationToken is null)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, task, cancellationToken),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol task,
        INamedTypeSymbol cancellationToken)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!string.Equals(InvocationNames.GetName(invocation), "Delay", StringComparison.Ordinal))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, task))
        {
            return;
        }

        if (method.Parameters.Any(
                parameter => SymbolEqualityComparer.Default.Equals(parameter.Type, cancellationToken)))
        {
            return;
        }

        if (LoopContext.FindEnclosingLoop(invocation) is not { } loop)
        {
            return;
        }

        if (ObservesCancellation(loop, cancellationToken, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    /// <summary>
    ///     A token gives the loop a stop path only when the loop consults it through
    ///     <c lang="csharp">IsCancellationRequested</c> or
    ///     <c lang="csharp">ThrowIfCancellationRequested</c>, or hands it to a call. A token that is
    ///     only named, such as in a local assignment, does not.
    /// </summary>
    private static bool ObservesCancellation(
        SyntaxNode loop,
        INamedTypeSymbol cancellationToken,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var identifier in loop.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!SymbolEqualityComparer.Default.Equals(
                    context.SemanticModel.GetTypeInfo(identifier, context.CancellationToken).Type,
                    cancellationToken))
            {
                continue;
            }

            SyntaxNode token = identifier.Parent is MemberAccessExpressionSyntax { } owner
                               && owner.Name == identifier
                ? owner
                : identifier;

            if (token.Parent is MemberAccessExpressionSyntax consulted
                && consulted.Expression == token
                && (string.Equals(
                        consulted.Name.Identifier.ValueText,
                        "IsCancellationRequested",
                        StringComparison.Ordinal)
                    || string.Equals(
                        consulted.Name.Identifier.ValueText,
                        "ThrowIfCancellationRequested",
                        StringComparison.Ordinal)))
            {
                return true;
            }

            if (token.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax })
            {
                return true;
            }
        }

        return false;
    }
}
