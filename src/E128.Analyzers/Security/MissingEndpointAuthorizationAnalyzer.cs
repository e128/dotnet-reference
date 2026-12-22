using System;
using System.Collections.Immutable;
using System.Threading;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128281: Flags a controller action or a minimal API endpoint with no authorization. An
///     endpoint is public by default. Ported from DotnetSecurityAnalyzers DSA001.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class MissingEndpointAuthorizationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128281";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Endpoint has no authorization",
        "The endpoint has no authorization. Add RequireAuthorization or AllowAnonymous, or protect the containing route group.",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "An endpoint is public by default. A controller action or a minimal API route with no authorization attribute lets any caller through. Ported from DotnetSecurityAnalyzers DSA001.");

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

        if (!SyntaxTokenScan.ContainsAny(context.Compilation, [.. MapMethodNames], context.CancellationToken)
            && !SyntaxTokenScan.ContainsSuffix(context.Compilation, "Controller", context.CancellationToken))
        {
            return;
        }

        var types = new AuthorizationTypes(context.Compilation);
        if (!types.HasControllerSurface && !types.HasEndpointSurface)
        {
            return;
        }

        var protection = GlobalProtection.Scan(context.Compilation, context.CancellationToken);

        if (types.HasControllerSurface && types.HasAuthorizationSurface)
        {
            context.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeController(nodeContext, types, protection),
                SyntaxKind.ClassDeclaration);
        }

        if (types.HasEndpointSurface)
        {
            context.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeEndpoint(nodeContext, types, protection),
                SyntaxKind.InvocationExpression);
        }
    }

    private sealed class AuthorizationTypes
    {
        internal AuthorizationTypes(Compilation compilation)
        {
            ControllerBase = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Mvc.ControllerBase");
            Controller = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Mvc.Controller");
            WebApplication = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Builder.WebApplication");
            EndpointRouteBuilder = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Routing.IEndpointRouteBuilder");
            RouteGroupBuilder = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Routing.RouteGroupBuilder");
            AuthorizeAttribute = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Authorization.AuthorizeAttribute");
            AuthorizeData = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Authorization.IAuthorizeData");
            AllowAnonymous = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Authorization.IAllowAnonymous");
            AuthorizationFilter = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Mvc.Filters.IAuthorizationFilter");
            AsyncAuthorizationFilter = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Mvc.Filters.IAsyncAuthorizationFilter");
            FilterAttribute = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Mvc.Filters.FilterAttribute");
            NonController = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Mvc.NonControllerAttribute");
            NonAction = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Mvc.NonActionAttribute");
        }

        internal INamedTypeSymbol? ControllerBase { get; }

        internal INamedTypeSymbol? Controller { get; }

        internal INamedTypeSymbol? WebApplication { get; }

        internal INamedTypeSymbol? EndpointRouteBuilder { get; }

        internal INamedTypeSymbol? RouteGroupBuilder { get; }

        internal INamedTypeSymbol? AuthorizeAttribute { get; }

        internal INamedTypeSymbol? AuthorizeData { get; }

        internal INamedTypeSymbol? AllowAnonymous { get; }

        internal INamedTypeSymbol? AuthorizationFilter { get; }

        internal INamedTypeSymbol? AsyncAuthorizationFilter { get; }

        internal INamedTypeSymbol? FilterAttribute { get; }

        internal INamedTypeSymbol? NonController { get; }

        internal INamedTypeSymbol? NonAction { get; }

        internal bool HasControllerSurface => ControllerBase is not null || Controller is not null;

        internal bool HasEndpointSurface => WebApplication is not null || EndpointRouteBuilder is not null;

        internal bool HasAuthorizationSurface =>
            AuthorizeAttribute is not null
            || AuthorizeData is not null
            || AllowAnonymous is not null
            || AuthorizationFilter is not null
            || AsyncAuthorizationFilter is not null;
    }

    private sealed class GlobalProtection
    {
        private GlobalProtection(bool mvc, bool minimalApi)
        {
            Mvc = mvc;
            MinimalApi = minimalApi;
        }

        internal bool Mvc { get; }

        internal bool MinimalApi { get; }

        internal static GlobalProtection Scan(Compilation compilation, CancellationToken cancellationToken)
        {
            if (!SyntaxTokenScan.ContainsAny(
                    compilation,
                    ["FallbackPolicy", "RequireAuthorization", "AuthorizeFilter"],
                    cancellationToken))
            {
                return new GlobalProtection(mvc: false, minimalApi: false);
            }

            var state = new ProtectionState();

            foreach (var tree in compilation.SyntaxTrees)
            {
                ScanTree(tree.GetRoot(cancellationToken), state);
            }

            return new GlobalProtection(state.Mvc, state.MinimalApi);
        }

        private static void ScanTree(SyntaxNode root, ProtectionState state)
        {
            foreach (var node in root.DescendantNodes())
            {
                if (node is AssignmentExpressionSyntax assignment && IsFallbackPolicyAssignment(assignment))
                {
                    SetFallbackPolicy(state);
                }
                else if (node is InvocationExpressionSyntax invocation)
                {
                    ScanInvocation(invocation, state);
                }
            }
        }

        private static void ScanInvocation(InvocationExpressionSyntax invocation, ProtectionState state)
        {
            var name = InvocationName(invocation);

            if (string.Equals(name, "SetFallbackPolicy", StringComparison.Ordinal))
            {
                SetFallbackPolicy(state);
            }
            else if (string.Equals(name, "Add", StringComparison.Ordinal)
                     && IsAuthorizeFilterRegistration(invocation))
            {
                state.Mvc = true;
            }
            else if (string.Equals(name, "RequireAuthorization", StringComparison.Ordinal)
                     && ContainsMapControllers(invocation))
            {
                state.Mvc = true;
            }
        }

        private static void SetFallbackPolicy(ProtectionState state)
        {
            state.Mvc = true;
            state.MinimalApi = true;
        }

        private sealed class ProtectionState
        {
            internal bool Mvc { get; set; }

            internal bool MinimalApi { get; set; }
        }

        private static bool IsFallbackPolicyAssignment(AssignmentExpressionSyntax assignment)
        {
            return assignment.Left is MemberAccessExpressionSyntax member
                   && string.Equals(member.Name.Identifier.ValueText, "FallbackPolicy", StringComparison.Ordinal)
                   && !IsNullOrDefault(assignment.Right);
        }

        private static bool IsNullOrDefault(ExpressionSyntax expression)
        {
            var current = expression;

            while (current is ParenthesizedExpressionSyntax parenthesized)
            {
                current = parenthesized.Expression;
            }

            if (current is PostfixUnaryExpressionSyntax postfix
                && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression))
            {
                current = postfix.Operand;
            }

            return current.IsKind(SyntaxKind.NullLiteralExpression)
                   || current.IsKind(SyntaxKind.DefaultLiteralExpression);
        }

        private static bool IsAuthorizeFilterRegistration(InvocationExpressionSyntax invocation)
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax member
                || member.Expression is not MemberAccessExpressionSyntax receiver
                || !string.Equals(receiver.Name.Identifier.ValueText, "Filters", StringComparison.Ordinal))
            {
                return false;
            }

            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                if (argument.Expression is ObjectCreationExpressionSyntax creation
                    && creation.Type.ToString().EndsWith("AuthorizeFilter", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsMapControllers(InvocationExpressionSyntax invocation)
        {
            var current = invocation.Expression;

            while (current is MemberAccessExpressionSyntax member)
            {
                if (member.Expression is InvocationExpressionSyntax previous
                    && string.Equals(InvocationName(previous), "MapControllers", StringComparison.Ordinal))
                {
                    return true;
                }

                current = member.Expression;
            }

            return false;
        }

        private static string? InvocationName(InvocationExpressionSyntax invocation)
        {
            return invocation.Expression switch
            {
                MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                _ => null
            };
        }
    }
}
