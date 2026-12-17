using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThrowHelperWithoutDoesNotReturnAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128402";

    internal const string DoesNotReturnMetadataName = "System.Diagnostics.CodeAnalysis.DoesNotReturnAttribute";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Throw helper method lacks DoesNotReturn",
        "Method '{0}' always throws but lacks [DoesNotReturn]; add the attribute so callers know it does not return",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "The [DoesNotReturn] attribute lets the JIT mark code after the call unreachable and remove the method's return path.");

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
            var doesNotReturnTypes = MetadataTypes.Find(start.Compilation, DoesNotReturnMetadataName);
            if (doesNotReturnTypes.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, doesNotReturnTypes),
                SyntaxKind.MethodDeclaration);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> doesNotReturnTypes)
    {
        var method = (MethodDeclarationSyntax)context.Node;
        if (method.Body is null && method.ExpressionBody is null
            || method.Modifiers.Any(SyntaxKind.AsyncKeyword)
            || ContainsYieldOrReturn(method)
            || context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken) is not IMethodSymbol symbol
            || HasDoesNotReturn(symbol, doesNotReturnTypes)
            || !AlwaysThrows(method))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, method.Identifier.GetLocation(), method.Identifier.ValueText));
    }

    private static bool HasDoesNotReturn(IMethodSymbol symbol, ImmutableArray<INamedTypeSymbol> doesNotReturnTypes)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (MetadataTypes.Contains(doesNotReturnTypes, attribute.AttributeClass))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsYieldOrReturn(MethodDeclarationSyntax method)
    {
        foreach (var node in method.DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax
                                                                     and not LocalFunctionStatementSyntax))
        {
            if (node is ReturnStatementSyntax or YieldStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool AlwaysThrows(MethodDeclarationSyntax method)
    {
        if (method.ExpressionBody is { } expressionBody)
        {
            return expressionBody.Expression is ThrowExpressionSyntax;
        }

        return method.Body is { } body
               && body.Statements.Count is not 0
               && StatementNeverCompletes(body.Statements.Last());
    }

    private static bool StatementNeverCompletes(StatementSyntax statement)
    {
        var pending = new Stack<StatementSyntax>();
        pending.Push(statement);
        while (pending.Count > 0)
        {
            switch (pending.Pop())
            {
                case ThrowStatementSyntax:
                    continue;
                case BlockSyntax { Statements.Count: > 0 } block:
                    pending.Push(block.Statements.Last());
                    continue;
                case IfStatementSyntax { Else: { } elseClause } ifStatement:
                    pending.Push(ifStatement.Statement);
                    pending.Push(elseClause.Statement);
                    continue;
                case ExpressionStatementSyntax { Expression: ThrowExpressionSyntax }:
                    continue;
                default:
                    return false;
            }
        }

        return true;
    }
}
