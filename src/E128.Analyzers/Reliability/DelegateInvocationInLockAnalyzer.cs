using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128332: A delegate or event is invoked inside a lock body. Ported from
///     Meridian.Analyzer MER0047.
/// </summary>
/// <remarks>
///     A delegate call runs code that the lock owner does not control. The callee can
///     reenter the lock or wait for another thread that needs the same lock. Invoke the
///     delegate after the lock is released.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DelegateInvocationInLockAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128332";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Delegate invoked inside a lock",
        "A delegate call inside a lock can reenter or deadlock",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Invoke the delegate after the lock is released.");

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
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!IsInsideLock(invocation)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !IsDelegateOrEventCall(invocation, method, context))
        {
            return;
        }

        var location = invocation.Parent is ConditionalAccessExpressionSyntax conditional
            ? conditional.GetLocation()
            : invocation.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(Rule, location));
    }

    private static bool IsInsideLock(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is LockStatementSyntax statement)
            {
                return statement.Statement.Span.Contains(node.Span);
            }

            if (ancestor is MethodDeclarationSyntax or LocalFunctionStatementSyntax or AccessorDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsDelegateOrEventCall(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        SyntaxNodeAnalysisContext context)
    {
        if (method.MethodKind is MethodKind.DelegateInvoke)
        {
            return true;
        }

        if (!IsNamedInvokeCall(invocation, method)
            || invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        return IsDelegateOrEventReceiver(context.SemanticModel, access.Expression, context.CancellationToken);
    }

    private static bool IsNamedInvokeCall(InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        return !method.IsExtensionMethod
               && method.ReducedFrom is null
               && method.MethodKind is MethodKind.Ordinary
               && invocation.Expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "Invoke", StringComparison.Ordinal);
    }

    private static bool IsDelegateOrEventReceiver(
        SemanticModel semanticModel,
        ExpressionSyntax receiver,
        CancellationToken cancellationToken)
    {
        var symbol = semanticModel.GetSymbolInfo(receiver, cancellationToken).Symbol;
        return symbol is IEventSymbol
               || symbol is ILocalSymbol or IParameterSymbol or IFieldSymbol or IPropertySymbol
               && ReceiverType(symbol)?.TypeKind is TypeKind.Delegate;
    }

    private static ITypeSymbol? ReceiverType(ISymbol symbol)
    {
        return symbol switch
        {
            ILocalSymbol local => local.Type,
            IParameterSymbol parameter => parameter.Type,
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null
        };
    }
}
