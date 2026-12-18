using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128413: Reports an <c lang="csharp">HttpClient.Timeout</c> assignment inside an
///     <c lang="csharp">AddHttpClient</c> chain that applies
///     <c lang="csharp">AddStandardResilienceHandler</c> when the client timeout is at or below
///     the pipeline total timeout.
/// </summary>
/// <remarks>
///     The rule reads inline <c lang="csharp">TimeSpan.From*</c> constants only. A computed value,
///     a method-group configuration, a custom <c lang="csharp">AddTimeout</c> chain, and a chain
///     without a standard resilience handler stay silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HttpClientTimeoutVsPipelineAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128413";

    private const string HttpClientMetadataName = "System.Net.Http.HttpClient";

    private const string TimeSpanMetadataName = "System.TimeSpan";

    private const string TimeoutPropertyName = "Timeout";

    private const string TotalRequestTimeoutName = "TotalRequestTimeout";

    private const string AddHttpClientName = "AddHttpClient";

    private const string AddStandardResilienceHandlerName = "AddStandardResilienceHandler";

    private const string AddTimeoutName = "AddTimeout";

    private static TimeSpan DefaultTotalTimeout => TimeSpan.FromSeconds(30);

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "HttpClient timeout is at or below the pipeline timeout",
        "HttpClient.Timeout ({0}) is at or below the pipeline total timeout ({1}), so the client cancels requests before the resilience pipeline finishes",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "The HttpClient timeout caps the whole request, including every retry and attempt that the " +
        "resilience pipeline runs. A client timeout at or below the pipeline total timeout cancels " +
        "the request before the pipeline can finish. Raise the client timeout above the pipeline " +
        "total timeout.");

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
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (!SyntaxTokenScan.ContainsAny(
                context.Compilation,
                [AddStandardResilienceHandlerName],
                context.CancellationToken))
        {
            return;
        }

        var httpClientTypes = MetadataTypes.Find(context.Compilation, HttpClientMetadataName);
        var timeSpanTypes = MetadataTypes.Find(context.Compilation, TimeSpanMetadataName);

        if (httpClientTypes.IsEmpty || timeSpanTypes.IsEmpty)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeAssignment(nodeContext, httpClientTypes, timeSpanTypes),
            SyntaxKind.SimpleAssignmentExpression);
    }

    private static void AnalyzeAssignment(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> httpClientTypes,
        ImmutableArray<INamedTypeSymbol> timeSpanTypes)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        var token = context.CancellationToken;

        if (model.GetSymbolInfo(assignment.Left, token).Symbol is not IPropertySymbol property
            || !string.Equals(property.Name, TimeoutPropertyName, StringComparison.Ordinal)
            || !MetadataTypes.Contains(httpClientTypes, property.ContainingType))
        {
            return;
        }

        if (!TryReadTimeSpan(assignment.Right, model, timeSpanTypes, token, out var clientTimeout))
        {
            return;
        }

        var addHttpClient = FindEnclosingAddHttpClient(assignment);

        if (addHttpClient is null
            || !TryFindStandardHandler(addHttpClient, out var handlerInvocation)
            || handlerInvocation is null
            || !TryReadTotalTimeout(handlerInvocation, model, timeSpanTypes, token, out var totalTimeout))
        {
            return;
        }

        if (clientTimeout > totalTimeout)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            assignment.GetLocation(),
            FormatTimeout(clientTimeout),
            FormatTimeout(totalTimeout)));
    }

    private static InvocationExpressionSyntax? FindEnclosingAddHttpClient(AssignmentExpressionSyntax assignment)
    {
        var lambda = assignment.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().FirstOrDefault();

        if (lambda?.Parent is not ArgumentSyntax argument
            || !ReferenceEquals(argument.Expression, lambda)
            || argument.Parent is not ArgumentListSyntax argumentList
            || argumentList.Parent is not InvocationExpressionSyntax invocation
            || !string.Equals(InvocationNames.GetName(invocation), AddHttpClientName, StringComparison.Ordinal))
        {
            return null;
        }

        return invocation;
    }

    private static bool TryFindStandardHandler(
        InvocationExpressionSyntax addHttpClient,
        out InvocationExpressionSyntax? handlerInvocation)
    {
        handlerInvocation = null;
        var found = false;
        var current = addHttpClient;

        while (current.Parent is MemberAccessExpressionSyntax member
               && ReferenceEquals(member.Expression, current)
               && member.Parent is InvocationExpressionSyntax next
               && ReferenceEquals(next.Expression, member))
        {
            var name = InvocationNames.GetName(next);

            if (string.Equals(name, AddTimeoutName, StringComparison.Ordinal))
            {
                return false;
            }

            if (!found && string.Equals(name, AddStandardResilienceHandlerName, StringComparison.Ordinal))
            {
                handlerInvocation = next;
                found = true;
            }

            current = next;
        }

        return found;
    }

    private static bool TryReadTotalTimeout(
        InvocationExpressionSyntax handlerInvocation,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> timeSpanTypes,
        CancellationToken cancellationToken,
        out TimeSpan totalTimeout)
    {
        totalTimeout = DefaultTotalTimeout;

        if (handlerInvocation.ArgumentList.Arguments.Count is 0)
        {
            return true;
        }

        if (handlerInvocation.ArgumentList.Arguments.Count is not 1
            || handlerInvocation.ArgumentList.Arguments[0].Expression is not AnonymousFunctionExpressionSyntax configure)
        {
            return false;
        }

        return TryReadConfiguredTotalTimeout(
            configure,
            model,
            timeSpanTypes,
            cancellationToken,
            ref totalTimeout);
    }

    private static bool TryReadConfiguredTotalTimeout(
        AnonymousFunctionExpressionSyntax configure,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> timeSpanTypes,
        CancellationToken cancellationToken,
        ref TimeSpan totalTimeout)
    {
        var totalAssignment = Assignments(configure)
            .LastOrDefault(static assignment => WritesTotalRequestTimeout(assignment.Left));

        if (totalAssignment is null)
        {
            return true;
        }

        if (!totalAssignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
            || !IsTotalRequestTimeoutTimeoutProperty(totalAssignment.Left))
        {
            return false;
        }

        return TryReadTimeSpan(totalAssignment.Right, model, timeSpanTypes, cancellationToken, out totalTimeout);
    }

    private static IEnumerable<AssignmentExpressionSyntax> Assignments(AnonymousFunctionExpressionSyntax configure)
    {
        return configure.Body is null
            ? []
            : configure.Body
                .DescendantNodesAndSelf(static node => node is not AnonymousFunctionExpressionSyntax)
                .OfType<AssignmentExpressionSyntax>();
    }

    private static bool WritesTotalRequestTimeout(ExpressionSyntax left)
    {
        return left is MemberAccessExpressionSyntax access
               && (string.Equals(access.Name.Identifier.ValueText, TotalRequestTimeoutName, StringComparison.Ordinal)
                   || IsTotalRequestTimeoutTimeoutProperty(access));
    }

    private static bool IsTotalRequestTimeoutTimeoutProperty(ExpressionSyntax left)
    {
        return left is MemberAccessExpressionSyntax timeoutAccess
               && string.Equals(
                   timeoutAccess.Name.Identifier.ValueText,
                   TimeoutPropertyName,
                   StringComparison.Ordinal)
               && timeoutAccess.Expression is MemberAccessExpressionSyntax totalAccess
               && string.Equals(
                   totalAccess.Name.Identifier.ValueText,
                   TotalRequestTimeoutName,
                   StringComparison.Ordinal);
    }

    private static bool TryReadTimeSpan(
        ExpressionSyntax expression,
        SemanticModel model,
        ImmutableArray<INamedTypeSymbol> timeSpanTypes,
        CancellationToken cancellationToken,
        out TimeSpan value)
    {
        value = default;

        if (expression is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || invocation.ArgumentList.Arguments.Count is not 1
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.Contains(timeSpanTypes, method.ContainingType))
        {
            return false;
        }

        var constant = model.GetConstantValue(
            invocation.ArgumentList.Arguments[0].Expression,
            cancellationToken);

        if (!constant.HasValue)
        {
            return false;
        }

        return TryCreateTimeSpan(access.Name.Identifier.ValueText, constant.Value, out value);
    }

    private static bool TryCreateTimeSpan(string methodName, object? number, out TimeSpan value)
    {
        value = default;

        if (string.Equals(methodName, "FromTicks", StringComparison.Ordinal))
        {
            return TryCreateTicks(number, out value);
        }

        if (!NumericValue.TryGetDouble(number, out var amount)
            || double.IsNaN(amount)
            || double.IsInfinity(amount))
        {
            return false;
        }

        try
        {
            switch (methodName)
            {
                case "FromDays":
                    value = TimeSpan.FromDays(amount);
                    return true;
                case "FromHours":
                    value = TimeSpan.FromHours(amount);
                    return true;
                case "FromMinutes":
                    value = TimeSpan.FromMinutes(amount);
                    return true;
                case "FromSeconds":
                    value = TimeSpan.FromSeconds(amount);
                    return true;
                case "FromMilliseconds":
                    value = TimeSpan.FromMilliseconds(amount);
                    return true;
                default:
                    return false;
            }
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static bool TryCreateTicks(object? number, out TimeSpan value)
    {
        value = default;

        switch (number)
        {
            case int intValue:
                value = TimeSpan.FromTicks(intValue);
                return true;
            case long longValue:
                value = TimeSpan.FromTicks(longValue);
                return true;
            default:
                return false;
        }
    }

    private static string FormatTimeout(TimeSpan timeout)
    {
        return timeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture) + " s";
    }
}
