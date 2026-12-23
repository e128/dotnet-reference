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
public sealed class UnlinkedTimeoutTokenAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128424";

    private const string CancelAfterName = "CancelAfter";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Timeout CancellationTokenSource is not linked to the caller token",
        "Timeout source '{0}' is not linked to caller token '{1}'; link both tokens before the awaited call",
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
        context.RegisterSyntaxNodeAction(
            AnalyzeMember,
            SyntaxKind.MethodDeclaration,
            SyntaxKind.ConstructorDeclaration,
            SyntaxKind.LocalFunctionStatement);
    }

    private static void AnalyzeMember(SyntaxNodeAnalysisContext context)
    {
        var member = context.Node;
        var body = GetBody(member);
        if (body is null)
        {
            return;
        }

        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (model.GetDeclaredSymbol(member, token) is not IMethodSymbol method)
        {
            return;
        }

        var callerTokens = GetCallerTokens(method);
        if (callerTokens.IsEmpty)
        {
            return;
        }

        foreach (var source in FindTimeoutSources(body, model, token))
        {
            if (!UnlinkedTimeoutTokenAnalysis.NeedsReport(body, source, callerTokens, model, token))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                source.Creation.GetLocation(),
                source.Local.Name,
                callerTokens[0].Name));
        }
    }

    private static BlockSyntax? GetBody(SyntaxNode member)
    {
        return member switch
        {
            MethodDeclarationSyntax method => method.Body,
            ConstructorDeclarationSyntax constructor => constructor.Body,
            LocalFunctionStatementSyntax local => local.Body,
            _ => null,
        };
    }

    private static ImmutableArray<IParameterSymbol> GetCallerTokens(IMethodSymbol method)
    {
        var builder = ImmutableArray.CreateBuilder<IParameterSymbol>();
        foreach (var parameter in method.Parameters)
        {
            if (TypeSymbols.IsNamed(
                    TypeSymbols.UnwrapNullable(parameter.Type),
                    "CancellationToken",
                    "System.Threading"))
            {
                builder.Add(parameter);
            }
        }

        return builder.ToImmutable();
    }

    private static List<UnlinkedTimeoutSource> FindTimeoutSources(
        BlockSyntax body,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var sources = new List<UnlinkedTimeoutSource>();
        foreach (var variable in SyntaxBoundary.DescendantsOutsideNestedFunctions(body).OfType<VariableDeclaratorSyntax>())
        {
            if (variable.Initializer?.Value is not BaseObjectCreationExpressionSyntax creation
                || !IsCancellationTokenSource(creation, model, cancellationToken)
                || model.GetDeclaredSymbol(variable, cancellationToken) is not ILocalSymbol local
                || !IsTimeoutSource(creation, local, body, model, cancellationToken))
            {
                continue;
            }

            sources.Add(new UnlinkedTimeoutSource(local, creation));
        }

        return sources;
    }

    private static bool IsCancellationTokenSource(
        BaseObjectCreationExpressionSyntax creation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return TypeSymbols.IsNamed(
            model.GetTypeInfo(creation, cancellationToken).Type,
            UnlinkedTimeoutTokenAnalysis.CancellationTokenSourceName,
            "System.Threading");
    }

    private static bool IsTimeoutSource(
        BaseObjectCreationExpressionSyntax creation,
        ILocalSymbol local,
        BlockSyntax body,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (creation.ArgumentList is { Arguments.Count: > 0 })
        {
            return true;
        }

        return SyntaxBoundary.DescendantsOutsideNestedFunctions(body)
            .OfType<InvocationExpressionSyntax>()
            .Any(invocation => IsCancelAfterOn(invocation, local, model, cancellationToken));
    }

    private static bool IsCancelAfterOn(
        InvocationExpressionSyntax invocation,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(InvocationNames.GetName(invocation), CancelAfterName, StringComparison.Ordinal)
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !TypeSymbols.IsNamed(
                method.ContainingType,
                UnlinkedTimeoutTokenAnalysis.CancellationTokenSourceName,
                "System.Threading")
            || invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        return model.GetSymbolInfo(access.Expression, cancellationToken).Symbol is ILocalSymbol receiver
               && SymbolEqualityComparer.Default.Equals(receiver, local);
    }
}
