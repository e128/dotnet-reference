using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128328: Exception message text drives control flow. Ported from Meridian.Analyzer
///     MER0048.
/// </summary>
/// <remarks>
///     The rule reads a message or a string form of an exception in a condition, a switch
///     governing expression, or a catch filter. The message text is localized and can change
///     without a contract change, so a branch on it is fragile. The receiver type must expose
///     a structured member below <see cref="Exception"/>; a type whose chain declares no
///     instance property or field carries the message as its only error data and stays
///     silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExceptionMessageInControlFlowAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128328";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Exception message text drives control flow",
        "Branch on the exception type or a structured error, not on message text",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Exception message text is localized and unstable. Use the exception type or a structured error code.");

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

        context.RegisterCompilationStartAction(static start =>
        {
            var exceptionType = start.Compilation.GetTypeByMetadataName("System.Exception");
            if (exceptionType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeMemberAccess(nodeContext, exceptionType),
                SyntaxKind.SimpleMemberAccessExpression);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, exceptionType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeMemberAccess(SyntaxNodeAnalysisContext context, INamedTypeSymbol exceptionType)
    {
        var access = (MemberAccessExpressionSyntax)context.Node;
        if (!string.Equals(access.Name.Identifier.ValueText, "Message", StringComparison.Ordinal)
            || !DerivesFromException(access.Expression, context, exceptionType)
            || !HasStructuredErrorSurface(access.Expression, context, exceptionType)
            || !IsInControlFlow(access))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, access.GetLocation()));
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol exceptionType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.ArgumentList.Arguments.Count is not 0
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "ToString", StringComparison.Ordinal)
            || !DerivesFromException(access.Expression, context, exceptionType)
            || !HasStructuredErrorSurface(access.Expression, context, exceptionType)
            || !IsInControlFlow(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    /// <summary>
    ///     A type whose chain declares no instance property or field below
    ///     <see cref="Exception"/> carries the message text as its only error data. A branch on
    ///     the message is then the only available discriminator, so the rule stays silent. A
    ///     type with a structured member, such as
    ///     <c language="csharp">HttpRequestException.StatusCode</c>, keeps the report.
    /// </summary>
    private static bool HasStructuredErrorSurface(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol exceptionType)
    {
        var current = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type as INamedTypeSymbol;
        while (current is not null && !SymbolEqualityComparer.Default.Equals(current, exceptionType))
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol { IsStatic: false, DeclaredAccessibility: not Accessibility.Private }
                    or IFieldSymbol { IsStatic: false, DeclaredAccessibility: not Accessibility.Private })
                {
                    return true;
                }
            }

            current = current.BaseType;
        }

        return false;
    }

    private static bool DerivesFromException(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol exceptionType)
    {
        for (var type = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type;
             type is not null;
             type = type.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(type, exceptionType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInControlFlow(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            var condition = StatementCondition(current) ?? ExpressionCondition(current);
            if (condition is not null && condition.Span.Contains(node.Span))
            {
                return true;
            }

            if (current is BlockSyntax or ArrowExpressionClauseSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static ExpressionSyntax? StatementCondition(SyntaxNode node)
    {
        return node switch
        {
            IfStatementSyntax statement => statement.Condition,
            WhileStatementSyntax statement => statement.Condition,
            DoStatementSyntax statement => statement.Condition,
            ForStatementSyntax statement => statement.Condition,
            _ => null
        };
    }

    private static ExpressionSyntax? ExpressionCondition(SyntaxNode node)
    {
        return node switch
        {
            ConditionalExpressionSyntax expression => expression.Condition,
            SwitchStatementSyntax statement => statement.Expression,
            SwitchExpressionSyntax expression => expression.GoverningExpression,
            CatchFilterClauseSyntax clause => clause.FilterExpression,
            _ => null
        };
    }
}
