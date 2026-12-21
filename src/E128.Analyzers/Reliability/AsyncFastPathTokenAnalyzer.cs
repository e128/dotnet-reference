using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncFastPathTokenAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128426";

    private const string CancellationTokenName = "CancellationToken";

    private const string TaskName = "Task";

    private const string ValueTaskName = "ValueTask";

    private static readonly ImmutableArray<string> ResourceSuffixes =
        ["Lease", "Handle", "Permit", "Slot", "Reservation"];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Async fast path ignores a canceled token",
        "Method '{0}' can return before observing '{1}'; check the token before the fast path",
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
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var method = (MethodDeclarationSyntax)context.Node;
        if (method.Body is not { } body
            || !method.Modifiers.Any(SyntaxKind.AsyncKeyword)
            || context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken) is not IMethodSymbol symbol
            || FindTokenParameter(symbol) is not { } tokenParameter
            || !ReturnsAcquiredResource(symbol.ReturnType))
        {
            return;
        }

        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (!TokenReferenced(body, tokenParameter, int.MaxValue, model, token)
            || FirstReturn(body) is not { } firstReturn
            || TokenReferenced(body, tokenParameter, firstReturn.Span.End, model, token))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            method.Identifier.GetLocation(),
            method.Identifier.ValueText,
            tokenParameter.Name));
    }

    private static IParameterSymbol? FindTokenParameter(IMethodSymbol method)
    {
        foreach (var parameter in method.Parameters)
        {
            if (TypeSymbols.IsNamed(
                    TypeSymbols.UnwrapNullable(parameter.Type),
                    CancellationTokenName,
                    "System.Threading"))
            {
                return parameter;
            }
        }

        return null;
    }

    private static bool ReturnsAcquiredResource(ITypeSymbol? returnType)
    {
        if (returnType is not INamedTypeSymbol named
            || named.TypeArguments.Length is not 1
            || !(TypeSymbols.IsNamed(named, TaskName, "System.Threading.Tasks")
                 || TypeSymbols.IsNamed(named, ValueTaskName, "System.Threading.Tasks")))
        {
            return false;
        }

        return IsAcquiredResource(named.TypeArguments[0]);
    }

    private static bool IsAcquiredResource(ITypeSymbol? type)
    {
        var unwrapped = type is null ? null : TypeSymbols.UnwrapNullable(type);
        if (TypeSymbols.WalkBaseTypes(
                unwrapped,
                static candidate => TypeSymbols.IsNamed(candidate, "WaitHandle", "System.Threading")))
        {
            return true;
        }

        if (unwrapped is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var suffix in ResourceSuffixes)
        {
            if (named.Name.EndsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static ReturnStatementSyntax? FirstReturn(BlockSyntax body)
    {
        ReturnStatementSyntax? first = null;
        foreach (var returnStatement in TopLevelNodes(body).OfType<ReturnStatementSyntax>())
        {
            if (returnStatement.Expression is null
                || returnStatement.Expression.IsKind(SyntaxKind.NullLiteralExpression))
            {
                continue;
            }

            if (first is null || returnStatement.SpanStart < first.SpanStart)
            {
                first = returnStatement;
            }
        }

        return first;
    }

    private static bool TokenReferenced(
        BlockSyntax body,
        IParameterSymbol tokenParameter,
        int endPosition,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var name in TopLevelNodes(body).OfType<IdentifierNameSyntax>())
        {
            if (name.Span.End > endPosition)
            {
                continue;
            }

            if (model.GetSymbolInfo(name, cancellationToken).Symbol is IParameterSymbol parameter
                && SymbolEqualityComparer.Default.Equals(parameter, tokenParameter))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<SyntaxNode> TopLevelNodes(SyntaxNode body)
    {
        return body.DescendantNodes(
            static node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax));
    }
}
