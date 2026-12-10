using System;
using System.Collections.Immutable;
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

        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "Invoke", StringComparison.Ordinal))
        {
            return false;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(access.Expression, context.CancellationToken).Symbol;
        return symbol switch
        {
            IEventSymbol => true,
            ILocalSymbol local => local.Type.TypeKind is TypeKind.Delegate,
            IParameterSymbol parameter => parameter.Type.TypeKind is TypeKind.Delegate,
            IFieldSymbol field => field.Type.TypeKind is TypeKind.Delegate,
            IPropertySymbol property => property.Type.TypeKind is TypeKind.Delegate,
            _ => false
        };
    }
}
