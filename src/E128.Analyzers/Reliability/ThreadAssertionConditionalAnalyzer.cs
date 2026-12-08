using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128316: Flags a main-thread assertion that runs only on some paths. An assertion inside an if,
///     else, while, or for body, or a thread check inside the argument of a conditional method such as
///     Debug.Assert, lets a caller on the wrong thread pass until the rare path runs.
///     Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD108. A
///     <c lang="csharp">vs-threading.MainThreadAssertingMethods.txt</c> file adds assertion methods.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThreadAssertionConditionalAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128316";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Assert thread affinity unconditionally",
        "The thread assertion '{0}' does not run on every path. Move it outside the condition so a wrong-thread caller always fails.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A caller on the wrong thread cannot tell whether the assertion will run. If the assertion sits in a branch, " +
        "a loop body, or a conditional-compilation argument, the caller passes in tests and fails in production when " +
        "the rare path runs. Assert at the top of the member.");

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
            var configured = ThreadingRuleConfig.Read(
                start.Options,
                ThreadingRuleConfig.MainThreadAssertingMethods,
                start.CancellationToken);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, configured),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, ThreadingRuleConfig configured)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return;
        }

        var isAssertion = ThreadingRuleAssertions.IsAssertion(method, configured);
        if (!isAssertion && !ThreadingRuleAssertions.IsCheck(method))
        {
            return;
        }

        if (!((isAssertion && IsInsideConditionalBlock(invocation))
              || IsInsideConditionalCallArgument(invocation, context)))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, GetNameLocation(invocation), method.Name));
    }

    private static bool IsFunctionBoundary(SyntaxNode ancestor)
    {
        return ancestor is BaseMethodDeclarationSyntax
            or AccessorDeclarationSyntax
            or LocalFunctionStatementSyntax
            or AnonymousFunctionExpressionSyntax;
    }

    private static bool IsConditionalBranch(SyntaxNode ancestor, SyntaxNode child)
    {
        return ancestor switch
        {
            IfStatementSyntax ifStatement => child == ifStatement.Statement,
            WhileStatementSyntax whileStatement => child == whileStatement.Statement,
            ForStatementSyntax forStatement => child == forStatement.Statement,
            _ => false,
        };
    }

    private static bool IsInsideConditionalBlock(SyntaxNode invocation)
    {
        var child = invocation;
        foreach (var ancestor in invocation.Ancestors())
        {
            if (IsFunctionBoundary(ancestor))
            {
                return false;
            }

            if (ancestor is ElseClauseSyntax || IsConditionalBranch(ancestor, child))
            {
                return true;
            }

            child = ancestor;
        }

        return false;
    }

    private static bool IsInsideConditionalCallArgument(SyntaxNode invocation, SyntaxNodeAnalysisContext context)
    {
        foreach (var ancestor in invocation.Ancestors())
        {
            if (IsFunctionBoundary(ancestor))
            {
                return false;
            }

            if (ancestor is InvocationExpressionSyntax outer
                && outer != invocation
                && context.SemanticModel.GetSymbolInfo(outer, context.CancellationToken).Symbol
                    is IMethodSymbol outerMethod
                && IsConditionalMethod(outerMethod))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsConditionalMethod(IMethodSymbol method)
    {
        return method.GetAttributes().Any(static attribute =>
                   TypeSymbols.IsNamed(attribute.AttributeClass, "ConditionalAttribute", "System.Diagnostics"))
               || (string.Equals(method.Name, "Assert", StringComparison.Ordinal)
                   && TypeSymbols.IsNamed(method.ContainingType, "Debug", "System.Diagnostics"));
    }

    private static Location GetNameLocation(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.GetLocation(),
            MemberBindingExpressionSyntax binding => binding.Name.GetLocation(),
            _ => invocation.Expression.GetLocation(),
        };
    }
}
