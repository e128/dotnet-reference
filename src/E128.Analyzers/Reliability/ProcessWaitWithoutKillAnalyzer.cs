using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reports <c lang="csharp">process.WaitForExitAsync(token)</c> when the enclosing member never calls
///     <c lang="csharp">Kill</c> on the same process instance. Cancelling the wait leaves the child running.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProcessWaitWithoutKillAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128367";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Cancelled process wait leaves the child running",
        "Cancelling WaitForExitAsync does not stop the child process; call Kill when the wait is cancelled",
        "E128-Reliability",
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
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.InvocationExpression);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.ArgumentList.Arguments.Count is 0 || !IsNamedCall(invocation, "WaitForExitAsync"))
        {
            return;
        }

        if (!IsProcessMethod(context, invocation)
            || GetReceiver(invocation) is not { } receiver
            || IsNonCancellableToken(context, invocation.ArgumentList.Arguments[0].Expression))
        {
            return;
        }

        var receiverSymbol = GetInstanceSymbol(context, receiver);
        if (receiverSymbol is null)
        {
            return;
        }

        if (HasKillCall(context, invocation, receiverSymbol))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool HasKillCall(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax waitCall,
        ISymbol receiverSymbol)
    {
        var scope = GetScope(waitCall, context.CancellationToken);
        foreach (var candidate in scope.DescendantNodes(static _ => true))
        {
            if (candidate is InvocationExpressionSyntax call
                && IsNamedCall(call, "Kill")
                && GetReceiver(call) is { } killReceiver
                && IsProcessMethod(context, call)
                && SymbolEqualityComparer.Default.Equals(GetInstanceSymbol(context, killReceiver), receiverSymbol))
            {
                return true;
            }
        }

        return false;
    }

    private static SyntaxNode GetScope(SyntaxNode node, System.Threading.CancellationToken cancellationToken)
    {
        var member = node.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        return member is null or GlobalStatementSyntax ? node.SyntaxTree.GetRoot(cancellationToken) : member;
    }

    private static bool IsNamedCall(InvocationExpressionSyntax invocation, string name)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => string.Equals(access.Name.Identifier.ValueText, name, StringComparison.Ordinal),
            MemberBindingExpressionSyntax binding => string.Equals(binding.Name.Identifier.ValueText, name, StringComparison.Ordinal),
            _ => false
        };
    }

    private static ExpressionSyntax? GetReceiver(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Expression,
            MemberBindingExpressionSyntax when invocation.Parent is ConditionalAccessExpressionSyntax conditional
                => conditional.Expression,
            _ => null
        };
    }

    private static bool IsNonCancellableToken(SyntaxNodeAnalysisContext context, ExpressionSyntax argument)
    {
        if (argument.IsKind(SyntaxKind.DefaultLiteralExpression) || argument is DefaultExpressionSyntax)
        {
            return true;
        }

        return context.SemanticModel.GetSymbolInfo(argument, context.CancellationToken).Symbol is IPropertySymbol property
               && string.Equals(property.Name, "None", StringComparison.Ordinal)
               && TypeSymbols.IsNamed(property.ContainingType, "CancellationToken", "System.Threading");
    }

    private static bool IsProcessMethod(SyntaxNodeAnalysisContext context, InvocationExpressionSyntax invocation)
    {
        return context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
               && TypeSymbols.IsNamed(method.ContainingType, "Process", "System.Diagnostics");
    }

    private static ISymbol? GetInstanceSymbol(SyntaxNodeAnalysisContext context, ExpressionSyntax receiver)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(receiver, context.CancellationToken).Symbol;
        return symbol is ILocalSymbol or IFieldSymbol or IParameterSymbol ? symbol : null;
    }
}
