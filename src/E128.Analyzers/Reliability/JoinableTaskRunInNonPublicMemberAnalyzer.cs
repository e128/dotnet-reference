using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128311: Flags a JoinableTaskFactory.Run or JoinableTask.Join call in a member that outside code
///     cannot reach. Such a member can do its work asynchronously, so a public async caller blocks for nothing.
///     Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD102.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JoinableTaskRunInNonPublicMemberAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128311";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Implement internal logic asynchronously",
        "The non-public member blocks on a joinable task. Make the member async so public async callers stay async.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A private or internal member can run under a public member that is already asynchronous. Blocking in the " +
        "internal member with JoinableTaskFactory.Run or JoinableTask.Join forces every caller to block, " +
        "including an async caller.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol callee
            || !(ThreadingRuleSymbols.IsJoinableTaskFactoryRun(callee) || ThreadingRuleSymbols.IsJoinableTaskJoin(callee)))
        {
            return;
        }

        if (ThreadingRuleScopes.FindEnclosingFunction(invocation) is not BaseMethodDeclarationSyntax member
            || member is not (MethodDeclarationSyntax or ConstructorDeclarationSyntax))
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(member, context.CancellationToken) is not IMethodSymbol owner
            || !IsReportable(owner))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, GetNameLocation(invocation)));
    }

    private static bool IsReportable(IMethodSymbol owner)
    {
        if (ThreadingRuleSymbols.IsExternallyVisible(owner))
        {
            return false;
        }

        if (owner.MethodKind is MethodKind.Constructor)
        {
            return true;
        }

        return owner.MethodKind is MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation
               && !ThreadingRuleSymbols.IsTaskReturning(owner.ReturnType)
               && !IsEntryPoint(owner)
               && !ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(owner);
    }

    private static bool IsEntryPoint(IMethodSymbol owner)
    {
        return owner.IsStatic && string.Equals(owner.Name, "Main", StringComparison.Ordinal);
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
