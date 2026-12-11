using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128346: Reports code that removes the trust boundary of the forwarded headers middleware.
///     An empty trusted proxy list, or a null <c lang="csharp">ForwardLimit</c>, lets the
///     middleware read forwarded headers from any client.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ForwardedHeadersTrustRemovedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128346";

    private const string OptionsMetadataName = "Microsoft.AspNetCore.HttpOverrides.ForwardedHeadersOptions";

    private const string ClearMethodName = "Clear";

    private const string AddMethodName = "Add";

    private const string LimitPropertyName = "ForwardLimit";

    private static readonly ImmutableHashSet<string> TrustedLists = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "KnownProxies",
        "KnownNetworks",
        "KnownIPNetworks");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Forwarded headers trust boundary removed",
        "'{0}' {1}",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "With every trusted proxy list empty, or with no forwarded-entry limit, the middleware " +
        "reads forwarded headers from any client, so a client can spoof its address.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static startContext =>
        {
            if (startContext.Compilation.GetTypeByMetadataName(OptionsMetadataName) is not { } options)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, options),
                SyntaxKind.InvocationExpression);
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeAssignment(nodeContext, options),
                SyntaxKind.SimpleAssignmentExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol options)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.ArgumentList.Arguments.Count is not 0
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, ClearMethodName, StringComparison.Ordinal)
            || TrustedList(access.Expression, context, options) is not { } list)
        {
            return;
        }

        if (AddsEntries(invocation, list, options, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            list.Name.Identifier.ValueText + ".Clear()",
            "empties a trusted proxy list, so the middleware can accept forwarded headers from any client"));
    }

    private static void AnalyzeAssignment(SyntaxNodeAnalysisContext context, INamedTypeSymbol options)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;

        if (assignment.Left is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, LimitPropertyName, StringComparison.Ordinal)
            || context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type is not { } type
            || !SymbolEqualityComparer.Default.Equals(type, options)
            || !IsNull(assignment.Right, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            assignment.GetLocation(),
            "ForwardLimit = null",
            "removes the limit on forwarded entries, so the middleware can read entries a client wrote"));
    }

    private static MemberAccessExpressionSyntax? TrustedList(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol options)
    {
        if (context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol
                is not IPropertySymbol property
            || !TrustedLists.Contains(property.Name)
            || !SymbolEqualityComparer.Default.Equals(property.ContainingType, options))
        {
            return null;
        }

        return expression as MemberAccessExpressionSyntax;
    }

    private static bool AddsEntries(
        InvocationExpressionSyntax clear,
        MemberAccessExpressionSyntax list,
        INamedTypeSymbol options,
        SyntaxNodeAnalysisContext context)
    {
        if (clear.Parent is not ExpressionStatementSyntax { Parent: BlockSyntax block })
        {
            return false;
        }

        var receiver = context.SemanticModel.GetSymbolInfo(list.Expression, context.CancellationToken).Symbol;

        return block.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Any(invocation => invocation.Expression is MemberAccessExpressionSyntax access
                               && string.Equals(
                                   access.Name.Identifier.ValueText,
                                   AddMethodName,
                                   StringComparison.Ordinal)
                               && TrustedList(access.Expression, context, options) is { } added
                               && SymbolEqualityComparer.Default.Equals(
                                   context.SemanticModel.GetSymbolInfo(added.Expression, context.CancellationToken)
                                       .Symbol,
                                   receiver));
    }

    private static bool IsNull(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        return expression.IsKind(SyntaxKind.NullLiteralExpression)
               || expression.IsKind(SyntaxKind.DefaultLiteralExpression)
               || context.SemanticModel.GetConstantValue(expression, context.CancellationToken)
                   is { HasValue: true, Value: null };
    }
}
