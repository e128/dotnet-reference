using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128313: Flags a publicly visible synchronous method that calls JoinableTaskFactory.Run and has no
///     visible Async counterpart. An async caller cannot avoid the block.
///     Parity with the JoinableTaskFactory.Run part of Microsoft.VisualStudio.Threading.Analyzers 18.12.1
///     VSTHRD104. The Task.Result check that version 18.12.1 also reports under VSTHRD104 stays with E128008.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JoinableTaskRunWithoutAsyncOptionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128313";

    private const string AsyncSuffix = "Async";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Offer an async option",
        "The public method blocks with JoinableTaskFactory.Run and offers no async option. Add a visible '{0}' method and call it from the Run delegate.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A caller that is already asynchronous cannot reuse a method whose body blocks inside JoinableTaskFactory.Run. " +
        "Implement the work in a visible Async method, and let the synchronous method call it from the Run delegate.");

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
            || !ThreadingRuleSymbols.IsJoinableTaskFactoryRun(callee)
            || ThreadingRuleScopes.FindEnclosingFunction(invocation) is not MethodDeclarationSyntax member
            || context.SemanticModel.GetDeclaredSymbol(member, context.CancellationToken) is not IMethodSymbol owner)
        {
            return;
        }

        if (!IsReportableOwner(owner))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, GetNameLocation(invocation), owner.Name + AsyncSuffix));
    }

    private static bool IsReportableOwner(IMethodSymbol owner)
    {
        return owner.MethodKind is MethodKind.Ordinary
               && ThreadingRuleSymbols.IsExternallyVisible(owner)
               && !ThreadingRuleSymbols.IsTaskReturning(owner.ReturnType)
               && !(owner.IsStatic && string.Equals(owner.Name, "Main", StringComparison.Ordinal))
               && !ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(owner)
               && !HasVisibleAsyncSibling(owner);
    }

    private static bool HasVisibleAsyncSibling(IMethodSymbol owner)
    {
        var siblingName = owner.Name + AsyncSuffix;
        if (HasVisibleMethod(owner.ContainingType, siblingName, false))
        {
            return true;
        }

        return owner.IsExtensionMethod
               && !owner.Parameters.IsEmpty
               && HasVisibleMethod(owner.Parameters[0].Type, siblingName, true);
    }

    private static bool HasVisibleMethod(ITypeSymbol? type, string name, bool includeInterfaces)
    {
        if (type is null)
        {
            return false;
        }

        var found = ThreadingRuleSymbols.FindMembers(type, name)
            .OfType<IMethodSymbol>()
            .Any(static method => method.MethodKind is MethodKind.Ordinary
                                  && ThreadingRuleSymbols.IsExternallyVisible(method));
        if (found || !includeInterfaces || type.TypeKind is not TypeKind.Interface)
        {
            return found;
        }

        return type.AllInterfaces
            .SelectMany(@interface => @interface.GetMembers(name))
            .OfType<IMethodSymbol>()
            .Any(static method => ThreadingRuleSymbols.IsExternallyVisible(method));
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
