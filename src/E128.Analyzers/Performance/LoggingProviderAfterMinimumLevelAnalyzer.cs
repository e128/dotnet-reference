using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128459: Reports an <c lang="csharp">ILoggingBuilder.SetMinimumLevel</c> call at Warning or
///     above when the same logging builder still has its providers registered. Raising the level
///     suppresses messages, but the host still creates an Activity and a logging scope per request.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LoggingProviderAfterMinimumLevelAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128459";

    private const string LoggingBuilderExtensionsMetadataName = "Microsoft.Extensions.Logging.LoggingBuilderExtensions";

    private const int WarningLevel = 3;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Logging providers remain after raising the minimum log level",
        "Logging providers stay registered after SetMinimumLevel({0}); call ClearProviders() to remove their per-request scope and Activity cost",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Raising the minimum log level suppresses messages but keeps the providers registered. "
        + "The host still creates an Activity and a logging scope per request while a provider is registered. "
        + "ClearProviders removes them; do it only when the app needs no warning or error logs.");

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
            var extensions = MetadataTypes.Find(start.Compilation, LoggingBuilderExtensionsMetadataName);
            if (extensions.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, extensions),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> extensions)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;
        if (!TryReadSetMinimumLevel(
                invocation,
                extensions,
                model,
                cancellationToken,
                out var receiver,
                out var levelArgument))
        {
            return;
        }

        if (IsClearProvidersCall(receiver, extensions, model, cancellationToken)
            || HasClearProvidersCall(invocation, receiver, extensions, model, cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            levelArgument.WithoutTrivia().ToFullString()));
    }

    private static bool TryReadSetMinimumLevel(
        InvocationExpressionSyntax invocation,
        ImmutableArray<INamedTypeSymbol> extensions,
        SemanticModel model,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out ExpressionSyntax? receiver,
        [NotNullWhen(true)] out ExpressionSyntax? levelArgument)
    {
        receiver = null;
        levelArgument = null;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "SetMinimumLevel", StringComparison.Ordinal)
            || !IsExtensionCall(invocation, extensions, model, cancellationToken)
            || invocation.ArgumentList.Arguments.Count is not 1
            || !IsWarningOrHigher(invocation.ArgumentList.Arguments[0].Expression, model, cancellationToken))
        {
            return false;
        }

        receiver = access.Expression;
        levelArgument = invocation.ArgumentList.Arguments[0].Expression;
        return true;
    }

    private static bool IsWarningOrHigher(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetConstantValue(expression, cancellationToken) is { HasValue: true, Value: int level }
               && level >= WarningLevel;
    }

    private static bool IsExtensionCall(
        InvocationExpressionSyntax invocation,
        ImmutableArray<INamedTypeSymbol> extensions,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && method.ReducedFrom is not null
               && MetadataTypes.Contains(extensions, method.ContainingType);
    }

    private static bool IsClearProvidersCall(
        ExpressionSyntax expression,
        ImmutableArray<INamedTypeSymbol> extensions,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return expression is InvocationExpressionSyntax invocation
               && invocation.Expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "ClearProviders", StringComparison.Ordinal)
               && IsExtensionCall(invocation, extensions, model, cancellationToken);
    }

    private static bool HasClearProvidersCall(
        InvocationExpressionSyntax setMinimumLevel,
        ExpressionSyntax receiver,
        ImmutableArray<INamedTypeSymbol> extensions,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var scope = setMinimumLevel.Ancestors()
            .FirstOrDefault(static ancestor => ancestor is CompilationUnitSyntax or (MemberDeclarationSyntax and not GlobalStatementSyntax));
        if (scope is null)
        {
            return false;
        }

        foreach (var candidate in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (candidate != setMinimumLevel
                && IsMatchingClearProviders(candidate, receiver, extensions, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMatchingClearProviders(
        InvocationExpressionSyntax candidate,
        ExpressionSyntax receiver,
        ImmutableArray<INamedTypeSymbol> extensions,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (candidate.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "ClearProviders", StringComparison.Ordinal)
            || !IsExtensionCall(candidate, extensions, model, cancellationToken))
        {
            return false;
        }

        return SameLoggingBuilder(access.Expression, receiver, model, cancellationToken);
    }

    private static bool SameLoggingBuilder(
        ExpressionSyntax left,
        ExpressionSyntax right,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            if (left is ParenthesizedExpressionSyntax leftParenthesized
                && right is ParenthesizedExpressionSyntax rightParenthesized)
            {
                left = leftParenthesized.Expression;
                right = rightParenthesized.Expression;
                continue;
            }

            if (left is MemberAccessExpressionSyntax leftMember
                && right is MemberAccessExpressionSyntax rightMember)
            {
                if (!SymbolEqualityComparer.Default.Equals(
                        model.GetSymbolInfo(leftMember, cancellationToken).Symbol,
                        model.GetSymbolInfo(rightMember, cancellationToken).Symbol))
                {
                    return false;
                }

                left = leftMember.Expression;
                right = rightMember.Expression;
                continue;
            }

            if (left is not IdentifierNameSyntax leftIdentifier
                || right is not IdentifierNameSyntax rightIdentifier)
            {
                return false;
            }

            return string.Equals(
                       leftIdentifier.Identifier.ValueText,
                       rightIdentifier.Identifier.ValueText,
                       StringComparison.Ordinal)
                   && SymbolEqualityComparer.Default.Equals(
                       model.GetSymbolInfo(leftIdentifier, cancellationToken).Symbol,
                       model.GetSymbolInfo(rightIdentifier, cancellationToken).Symbol);
        }
    }
}
