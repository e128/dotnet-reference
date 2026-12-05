using System;
using System.Collections.Immutable;
using System.Threading;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128277: Flags an <c lang="csharp">HttpClient.BaseAddress</c> whose constant absolute URI has a
///     non-root path without a trailing slash. A relative request URI then drops the last path segment.
///     Ported from HttpClient.Resilience.Analyzers HCR087.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HttpClientBaseAddressTrailingSlashAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128277";

    private const string HttpClientMetadataName = "System.Net.Http.HttpClient";

    private const string UriMetadataName = "System.Uri";

    private const string BaseAddressPropertyName = "BaseAddress";

    private const string RootPath = "/";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "HttpClient BaseAddress path is missing a trailing slash",
        "A relative request URI drops the last BaseAddress path segment without a trailing slash",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "HttpClient resolves a relative request URI against BaseAddress by replacing the last path segment. " +
        "A base path without a trailing slash silently drops that segment.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var httpClientTypes = MetadataTypes.Find(context.Compilation, HttpClientMetadataName);
        var uriTypes = MetadataTypes.Find(context.Compilation, UriMetadataName);
        if (httpClientTypes.IsEmpty || uriTypes.IsEmpty)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeAssignment(nodeContext, httpClientTypes, uriTypes),
            SyntaxKind.SimpleAssignmentExpression);
    }

    private static void AnalyzeAssignment(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> httpClientTypes,
        ImmutableArray<INamedTypeSymbol> uriTypes)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;

        if (context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol
                is not IPropertySymbol property
            || !string.Equals(property.Name, BaseAddressPropertyName, StringComparison.Ordinal)
            || !MetadataTypes.Contains(httpClientTypes, property.ContainingType))
        {
            return;
        }

        if (!TryGetAbsoluteUri(
                assignment.Right,
                context.SemanticModel,
                uriTypes,
                context.CancellationToken,
                out var uri)
            || uri is null)
        {
            return;
        }

        var path = uri.AbsolutePath;
        if (string.Equals(path, RootPath, StringComparison.Ordinal)
            || path.EndsWith(RootPath, StringComparison.Ordinal))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.Right.GetLocation()));
    }

    private static bool TryGetAbsoluteUri(
        ExpressionSyntax value,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> uriTypes,
        CancellationToken cancellationToken,
        out Uri? uri)
    {
        uri = null;
        var literal = GetConstantText(value, model, uriTypes, cancellationToken);

        return literal is not null
               && Uri.TryCreate(literal, UriKind.Absolute, out uri);
    }

    private static string? GetConstantText(
        ExpressionSyntax value,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> uriTypes,
        CancellationToken cancellationToken)
    {
        if (value is ObjectCreationExpressionSyntax creation
            && MetadataTypes.Contains(uriTypes, model.GetTypeInfo(creation, cancellationToken).Type)
            && creation.ArgumentList is { Arguments.Count: > 0 })
        {
            return GetConstantString(creation.ArgumentList.Arguments[0].Expression, model, cancellationToken);
        }

        if (value is ImplicitObjectCreationExpressionSyntax implicitCreation
            && MetadataTypes.Contains(uriTypes, model.GetTypeInfo(implicitCreation, cancellationToken).Type)
            && implicitCreation.ArgumentList is { Arguments.Count: > 0 })
        {
            return GetConstantString(implicitCreation.ArgumentList.Arguments[0].Expression, model, cancellationToken);
        }

        return value is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
            ? literal.Token.ValueText
            : null;
    }

    private static string? GetConstantString(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetConstantValue(expression, cancellationToken) is { HasValue: true, Value: string value }
            ? value
            : null;
    }
}
