using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128278: Flags an unawaited async call inside a using block when the call uses the
///     disposable resource. The resource can be released before the call completes.
///     Ported from AsyncFixer AsyncFixer04.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FireAndForgetCallInUsingBlockAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128278";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Async call is not awaited inside a using block",
        "The async call is not awaited. The disposable resource can be released before the call completes.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A fire-and-forget call that uses a using resource can outlive the block. The block then releases the " +
        "resource while the call still reads it or writes through it. Await the call, or move it outside the block.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeUsingStatement, SyntaxKind.UsingStatement);
    }

    private static void AnalyzeUsingStatement(SyntaxNodeAnalysisContext context)
    {
        var usingStatement = (UsingStatementSyntax)context.Node;
        if (usingStatement.Declaration is null || usingStatement.Statement is null)
        {
            return;
        }

        var resources = GetUsingResources(usingStatement, context);
        if (resources.IsEmpty)
        {
            return;
        }

        foreach (var node in usingStatement.Statement.DescendantNodes(ShouldDescend))
        {
            if (node is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation })
            {
                continue;
            }

            if (context.SemanticModel.GetTypeInfo(invocation, context.CancellationToken).Type
                is not INamedTypeSymbol type
                || !TaskTypes.IsTaskOrValueTask(type))
            {
                continue;
            }

            if (!ReferencesResource(invocation, resources, context))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
        }
    }

    private static ImmutableArray<ILocalSymbol> GetUsingResources(
        UsingStatementSyntax usingStatement,
        SyntaxNodeAnalysisContext context)
    {
        var builder = ImmutableArray.CreateBuilder<ILocalSymbol>();
        foreach (var variable in usingStatement.Declaration!.Variables)
        {
            if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is ILocalSymbol local)
            {
                builder.Add(local);
            }
        }

        return builder.ToImmutable();
    }

    private static bool ReferencesResource(
        InvocationExpressionSyntax invocation,
        ImmutableArray<ILocalSymbol> resources,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var identifier in invocation.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol
                is not ILocalSymbol local)
            {
                continue;
            }

            foreach (var resource in resources)
            {
                if (SymbolEqualityComparer.Default.Equals(resource, local))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ShouldDescend(SyntaxNode node)
    {
        return node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or UsingStatementSyntax);
    }
}
