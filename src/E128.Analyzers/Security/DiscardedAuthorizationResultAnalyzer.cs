using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128275: Flags an <c lang="csharp">IAuthorizationService.AuthorizeAsync</c> call whose result is
///     discarded. A denied check returns a result, so ignoring it lets the protected operation run.
///     Ported from SecuritySharp.Analyzers SES1513.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DiscardedAuthorizationResultAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128275";

    private const string AuthorizationServiceMetadataName = "Microsoft.AspNetCore.Authorization.IAuthorizationService";

    private const string AuthorizeAsyncMethodName = "AuthorizeAsync";

    private const string ConfigureAwaitMethodName = "ConfigureAwait";

    private const string DiscardIdentifier = "_";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Authorization result is discarded",
        "The authorization result is discarded. Check Succeeded before the protected operation.",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "IAuthorizationService.AuthorizeAsync returns an AuthorizationResult, and a denied check does not throw. " +
        "Ignoring the result lets the protected operation run without authorization.");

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
        var serviceTypes = MetadataTypes.Find(context.Compilation, AuthorizationServiceMetadataName);
        if (serviceTypes.IsEmpty)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, serviceTypes),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> serviceTypes)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol method)
        {
            return;
        }

        if (!IsAuthorizationCall(method, serviceTypes) || !IsResultDiscarded(invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsAuthorizationCall(
        IMethodSymbol method,
        ImmutableArray<INamedTypeSymbol> serviceTypes)
    {
        if (!string.Equals(method.Name, AuthorizeAsyncMethodName, StringComparison.Ordinal))
        {
            return false;
        }

        if (MetadataTypes.Contains(serviceTypes, method.ContainingType))
        {
            return true;
        }

        var definition = method.ReducedFrom ?? method;
        return definition.IsExtensionMethod
               && definition.Parameters.Length > 0
               && MetadataTypes.Contains(serviceTypes, definition.Parameters[0].Type);
    }

    private static bool IsDiscardIdentifier(
        IdentifierNameSyntax identifier,
        SyntaxNodeAnalysisContext context)
    {
        if (!string.Equals(identifier.Identifier.ValueText, DiscardIdentifier, StringComparison.Ordinal))
        {
            return false;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol;
        return symbol switch
        {
            ILocalSymbol => false,
            IFieldSymbol => false,
            IParameterSymbol => false,
            IPropertySymbol => false,
            _ => true
        };
    }

    private static bool IsResultDiscarded(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        SyntaxNode current = invocation;

        while (true)
        {
            switch (current.Parent)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized;
                    continue;
                case AwaitExpressionSyntax awaited:
                    current = awaited;
                    continue;
                case PostfixUnaryExpressionSyntax postfix
                    when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                    current = postfix;
                    continue;
                case MemberAccessExpressionSyntax access
                    when access.Expression == current
                         && string.Equals(access.Name.Identifier.ValueText, ConfigureAwaitMethodName, StringComparison.Ordinal):
                    current = access.Parent is InvocationExpressionSyntax configureAwait
                        ? configureAwait
                        : access;
                    continue;
                case AssignmentExpressionSyntax assignment
                    when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                         && assignment.Right == current
                         && assignment.Left is IdentifierNameSyntax identifier
                         && IsDiscardIdentifier(identifier, context):
                    return true;
                case ExpressionStatementSyntax statement when statement.Expression == current:
                    return true;
                default:
                    return false;
            }
        }
    }
}
