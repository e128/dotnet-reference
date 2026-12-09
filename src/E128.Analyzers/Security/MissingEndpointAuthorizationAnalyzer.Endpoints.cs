using System;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     Minimal API endpoint detection for E128281.
/// </summary>
public sealed partial class MissingEndpointAuthorizationAnalyzer
{
    private static readonly string[] MapMethodNames =
    [
        "Map",
        "MapGet",
        "MapPost",
        "MapPut",
        "MapDelete",
        "MapPatch",
        "MapMethods"
    ];

    private static readonly string[] AuthorizationMethodNames =
    [
        "RequireAuthorization",
        "AllowAnonymous"
    ];

    private static void AnalyzeEndpoint(
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types,
        GlobalProtection protection)
    {
        if (protection.MinimalApi || FindMapInvocation(context, types) is not { } map)
        {
            return;
        }

        var (invocation, member) = map;

        if (IsStored(TopOfChain(invocation))
            || HasAuthorizationInChain(invocation)
            || HandlerIsAuthorized(invocation, context, types))
        {
            return;
        }

        var receiverType = context.SemanticModel.GetTypeInfo(member.Expression, context.CancellationToken).Type;
        var reports = IsAppRoot(receiverType, types)
                      || (IsGroup(receiverType, types) && !IsGroupProtected(member.Expression, context, types));

        if (!reports)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, member.Name.GetLocation()));
    }

    private static (InvocationExpressionSyntax Invocation, MemberAccessExpressionSyntax Member)? FindMapInvocation(
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.Expression is not MemberAccessExpressionSyntax member
            || !MapMethodNames.Contains(member.Name.Identifier.ValueText, StringComparer.Ordinal)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol method
            || !IsMapMethod(method, types))
        {
            return null;
        }

        return (invocation, member);
    }

    private static bool IsMapMethod(IMethodSymbol method, AuthorizationTypes types)
    {
        if (!method.IsExtensionMethod)
        {
            return false;
        }

        var parameters = method.ReducedFrom is { } reduced ? reduced.Parameters : method.Parameters;

        return !parameters.IsEmpty && TypeSymbols.Implements(parameters[0].Type, types.EndpointRouteBuilder);
    }

    private static bool IsAppRoot(ITypeSymbol? type, AuthorizationTypes types)
    {
        return TypeSymbols.DerivesFrom(type, types.WebApplication);
    }

    private static bool IsGroup(ITypeSymbol? type, AuthorizationTypes types)
    {
        return TypeSymbols.DerivesFrom(type, types.RouteGroupBuilder);
    }

    private static ExpressionSyntax TopOfChain(ExpressionSyntax expression)
    {
        var current = expression;

        while (current.Parent is MemberAccessExpressionSyntax member
               && member.Expression == current
               && member.Parent is InvocationExpressionSyntax call)
        {
            current = call;
        }

        return current;
    }

    private static bool IsStored(ExpressionSyntax expression)
    {
        return expression.Parent is EqualsValueClauseSyntax
            or ReturnStatementSyntax
            or ArrowExpressionClauseSyntax
            or ArgumentSyntax
            || (expression.Parent is AssignmentExpressionSyntax assignment && assignment.Right == expression);
    }

    private static bool HasAuthorizationInChain(ExpressionSyntax expression)
    {
        var current = expression;

        while (true)
        {
            if (current is InvocationExpressionSyntax invocation
                && IsAuthorizationCall(invocation))
            {
                return true;
            }

            if (current.Parent is not MemberAccessExpressionSyntax member
                || member.Expression != current
                || member.Parent is not InvocationExpressionSyntax call)
            {
                return false;
            }

            current = call;
        }
    }

    private static bool IsAuthorizationCall(InvocationExpressionSyntax invocation)
    {
        return InvokedName(invocation) is { } name
               && AuthorizationMethodNames.Contains(name, StringComparer.Ordinal);
    }

    private static bool HandlerIsAuthorized(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        if (invocation.ArgumentList.Arguments.Count is 0)
        {
            return false;
        }

        var handler = UnwrapEndpointSource(invocation.ArgumentList.Arguments.Last().Expression);

        if (handler is LambdaExpressionSyntax lambda)
        {
            return HasAuthorizationAttribute(lambda.AttributeLists, context, types);
        }

        return context.SemanticModel.GetSymbolInfo(handler, context.CancellationToken).Symbol is IMethodSymbol method
               && IsAuthorized(method, types);
    }

    private static bool HasAuthorizationAttribute(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        foreach (var attribute in attributeLists.SelectMany(static list => list.Attributes))
        {
            var symbol = context.SemanticModel.GetSymbolInfo(attribute, context.CancellationToken).Symbol;
            var attributeType = symbol is IMethodSymbol constructor
                ? constructor.ContainingType
                : symbol as INamedTypeSymbol;

            if (attributeType is not null && IsAuthorizationAttribute(attributeType, types))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsGroupProtected(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        var current = UnwrapEndpointSource(expression);

        return HasAuthorizationInChain(current)
               || IsProtectedOuterGroup(current, context, types)
               || IsProtectedLocal(current, context, types);
    }

    private static bool IsProtectedOuterGroup(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        return expression is InvocationExpressionSyntax invocation
               && string.Equals(InvokedName(invocation), "MapGroup", StringComparison.Ordinal)
               && invocation.Expression is MemberAccessExpressionSyntax member
               && IsGroupProtected(member.Expression, context, types);
    }

    private static bool IsProtectedLocal(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        AuthorizationTypes types)
    {
        if (context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol is not ILocalSymbol local)
        {
            return false;
        }

        return HasLaterGroupProtection(local, expression, context)
               || (Initializer(local, context.CancellationToken) is { } initializer
                   && IsGroupProtected(initializer, context, types));
    }

    private static bool HasLaterGroupProtection(
        ILocalSymbol local,
        SyntaxNode usage,
        SyntaxNodeAnalysisContext context)
    {
        var scope = usage.Ancestors().FirstOrDefault(static ancestor =>
                        ancestor is BaseMethodDeclarationSyntax
                            or LocalFunctionStatementSyntax
                            or AnonymousFunctionExpressionSyntax)
                    ?? usage.SyntaxTree.GetRoot(context.CancellationToken);

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (!IsAuthorizationCall(invocation)
                || invocation.Expression is not MemberAccessExpressionSyntax member)
            {
                continue;
            }

            if (context.SemanticModel.GetSymbolInfo(member.Expression, context.CancellationToken).Symbol
                is { } target
                && SymbolEqualityComparer.Default.Equals(target, local))
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax? Initializer(ILocalSymbol local, CancellationToken cancellationToken)
    {
        foreach (var reference in local.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Initializer.Value: { } value })
            {
                return value;
            }
        }

        return null;
    }

    private static string? InvokedName(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => null
        };
    }

    private static ExpressionSyntax UnwrapEndpointSource(ExpressionSyntax expression)
    {
        var current = expression;

        while (true)
        {
            switch (current)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    break;
                case CastExpressionSyntax cast:
                    current = cast.Expression;
                    break;
                default:
                    return current;
            }
        }
    }
}
