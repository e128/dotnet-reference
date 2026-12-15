using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Unsafe;

/// <summary>
///     Reports a pointer declared by a <c lang="csharp">fixed</c> statement that leaves the block through
///     a return, a Span or ReadOnlySpan constructor in a return, or an assignment to a field or to a
///     local declared outside the block.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FixedPointerEscapeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128370";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Pointer from a fixed statement escapes its scope",
        "Pointer '{0}' leaves the fixed block, so it is no longer pinned; use it inside the block or copy the data",
        "E128-Unsafe",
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
        context.RegisterSyntaxNodeAction(AnalyzeFixed, SyntaxKind.FixedStatement);
    }

    private static void AnalyzeFixed(SyntaxNodeAnalysisContext context)
    {
        var fixedStatement = (FixedStatementSyntax)context.Node;
        if (fixedStatement.Declaration.Type is not PointerTypeSyntax)
        {
            return;
        }

        foreach (var variable in fixedStatement.Declaration.Variables)
        {
            if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not ILocalSymbol pointer)
            {
                continue;
            }

            ReportEscapes(context, fixedStatement, pointer);
        }
    }

    private static void ReportEscapes(
        SyntaxNodeAnalysisContext context,
        FixedStatementSyntax fixedStatement,
        ILocalSymbol pointer)
    {
        var nodes = fixedStatement.Statement.DescendantNodesAndSelf(
            static node => node is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax);

        foreach (var node in nodes)
        {
            var escaping = node switch
            {
                ReturnStatementSyntax { Expression: { } returned } => FindReturnedEscape(context, returned, pointer),
                AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                    => FindAssignedEscape(context, fixedStatement, assignment, pointer),
                _ => null,
            };

            if (escaping is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, escaping.GetLocation(), pointer.Name));
            }
        }
    }

    private static ExpressionSyntax? FindReturnedEscape(
        SyntaxNodeAnalysisContext context,
        ExpressionSyntax returned,
        ILocalSymbol pointer)
    {
        var expression = ExpressionUnwrapper.Parentheses(returned);
        if (IsPointerReference(context, expression, pointer))
        {
            return expression;
        }

        return expression is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: { Count: > 0 } arguments } creation
               && IsSpanType(context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type)
               && IsPointerReference(context, ExpressionUnwrapper.Parentheses(arguments[0].Expression), pointer)
            ? creation
            : null;
    }

    private static ExpressionSyntax? FindAssignedEscape(
        SyntaxNodeAnalysisContext context,
        FixedStatementSyntax fixedStatement,
        AssignmentExpressionSyntax assignment,
        ILocalSymbol pointer)
    {
        var right = ExpressionUnwrapper.Parentheses(assignment.Right);
        if (!IsPointerReference(context, right, pointer))
        {
            return null;
        }

        var target = context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol;
        return target switch
        {
            IFieldSymbol => right,
            ILocalSymbol local when IsDeclaredOutside(local, fixedStatement) => right,
            _ => null,
        };
    }

    private static bool IsDeclaredOutside(ILocalSymbol local, FixedStatementSyntax fixedStatement)
    {
        foreach (var reference in local.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree == fixedStatement.SyntaxTree && fixedStatement.Span.Contains(reference.Span))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPointerReference(
        SyntaxNodeAnalysisContext context,
        ExpressionSyntax expression,
        ILocalSymbol pointer)
    {
        return expression is IdentifierNameSyntax
               && SymbolEqualityComparer.Default.Equals(
                   context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol,
                   pointer);
    }

    private static bool IsSpanType(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { Arity: 1 }
               && (TypeSymbols.IsNamed(type, "Span", "System") || TypeSymbols.IsNamed(type, "ReadOnlySpan", "System"));
    }
}
