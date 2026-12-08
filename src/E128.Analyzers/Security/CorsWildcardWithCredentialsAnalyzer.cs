using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128241: One CORS policy builder chain calls both <c lang="csharp">AllowAnyOrigin</c> and
///     <c lang="csharp">AllowCredentials</c>.
/// </summary>
/// <remarks>
///     A browser rejects a credentialed request to a wildcard origin, so the policy cannot work
///     as written. It also states an intent to trust every origin with credentials. The rule
///     reports the chain once, at the <c lang="csharp">AllowAnyOrigin</c> call, in either order.
///     The rule resolves <c lang="csharp">CorsPolicyBuilder</c> and stays silent without an
///     ASP.NET Core reference. The remedy needs the allowed origin list, so the rule carries no
///     code fix.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CorsWildcardWithCredentialsAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128241";

    private const string BuilderTypeName = "Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicyBuilder";

    private const string AllowAnyOriginName = "AllowAnyOrigin";

    private const string AllowCredentialsName = "AllowCredentials";

    private const string SetIsOriginAllowedName = "SetIsOriginAllowed";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "CORS wildcard with credentials",
        "A CORS policy allows any origin together with credentials",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "AllowAnyOrigin with AllowCredentials trusts every origin with credentialed requests, and a browser rejects the combination. List the trusted origins.");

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

        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation.GetTypeByMetadataName(BuilderTypeName) is not { } builderType)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(nodeContext => Analyze(nodeContext, builderType), SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, INamedTypeSymbol builderType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, builderType))
        {
            return;
        }

        if (IsBypassWithCredentials(invocation, method, builderType, context))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
            return;
        }

        if (string.Equals(method.Name, AllowAnyOriginName, StringComparison.Ordinal)
            && FindInChain(invocation, AllowCredentialsName, builderType, context) is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
            return;
        }

        if (!string.Equals(method.Name, AllowCredentialsName, StringComparison.Ordinal))
        {
            return;
        }

        if (FindInChain(invocation, AllowAnyOriginName, builderType, context) is not { } anyOrigin)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, anyOrigin.GetLocation()));
    }

    /// <summary>
    ///     Returns the earlier call in the receiver chain with the given name, or null. The walk
    ///     moves toward the receiver only, so a pair reports once at its later call.
    /// </summary>
    private static InvocationExpressionSyntax? FindInChain(
        InvocationExpressionSyntax invocation,
        string methodName,
        INamedTypeSymbol builderType,
        SyntaxNodeAnalysisContext context)
    {
        var current = invocation.Expression;
        while (current is MemberAccessExpressionSyntax access)
        {
            if (access.Expression is not InvocationExpressionSyntax previous)
            {
                return null;
            }

            if (context.SemanticModel.GetSymbolInfo(previous, context.CancellationToken).Symbol is IMethodSymbol method
                && SymbolEqualityComparer.Default.Equals(method.ContainingType, builderType)
                && string.Equals(method.Name, methodName, StringComparison.Ordinal))
            {
                return previous;
            }

            current = previous.Expression;
        }

        return null;
    }

    private static bool IsBypassWithCredentials(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        INamedTypeSymbol builderType,
        SyntaxNodeAnalysisContext context)
    {
        return string.Equals(method.Name, SetIsOriginAllowedName, StringComparison.Ordinal)
               && invocation.ArgumentList.Arguments.Count is 1
               && IsAlwaysTrueLambda(invocation.ArgumentList.Arguments[0].Expression)
               && HasCredentials(invocation, builderType, context);
    }

    /// <summary>
    ///     Returns true when the policy that calls <c lang="csharp">SetIsOriginAllowed</c> also calls
    ///     <c lang="csharp">AllowCredentials</c>, in the same chain or on the same builder in the same
    ///     lambda or method.
    /// </summary>
    private static bool HasCredentials(
        InvocationExpressionSyntax setOrigin,
        INamedTypeSymbol builderType,
        SyntaxNodeAnalysisContext context)
    {
        return HasCredentialsInChain(setOrigin, builderType, context)
               || HasCredentialsOnReceiver(setOrigin, builderType, context);
    }

    private static bool HasCredentialsInChain(
        InvocationExpressionSyntax setOrigin,
        INamedTypeSymbol builderType,
        SyntaxNodeAnalysisContext context)
    {
        var current = setOrigin;

        while (current.Parent is MemberAccessExpressionSyntax member
               && member.Expression == current
               && member.Parent is InvocationExpressionSyntax call)
        {
            if (IsMethod(call, AllowCredentialsName, builderType, context))
            {
                return true;
            }

            current = call;
        }

        return false;
    }

    private static bool HasCredentialsOnReceiver(
        InvocationExpressionSyntax setOrigin,
        INamedTypeSymbol builderType,
        SyntaxNodeAnalysisContext context)
    {
        if (setOrigin.Expression is not MemberAccessExpressionSyntax setMember)
        {
            return false;
        }

        var receiver = context.SemanticModel.GetSymbolInfo(setMember.Expression, context.CancellationToken).Symbol;
        if (receiver is null)
        {
            return false;
        }

        var scope = setOrigin.Ancestors().FirstOrDefault(static ancestor =>
                        ancestor is AnonymousFunctionExpressionSyntax
                            or BaseMethodDeclarationSyntax
                            or LocalFunctionStatementSyntax)
                    ?? setOrigin.SyntaxTree.GetRoot(context.CancellationToken);

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (IsMethod(invocation, AllowCredentialsName, builderType, context)
                && invocation.Expression is MemberAccessExpressionSyntax allowMember
                && SymbolEqualityComparer.Default.Equals(
                    context.SemanticModel.GetSymbolInfo(allowMember.Expression, context.CancellationToken).Symbol,
                    receiver))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMethod(
        InvocationExpressionSyntax invocation,
        string methodName,
        INamedTypeSymbol builderType,
        SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, builderType)
               && string.Equals(method.Name, methodName, StringComparison.Ordinal);
    }

    private static bool IsAlwaysTrueLambda(ExpressionSyntax expression)
    {
        return expression switch
        {
            SimpleLambdaExpressionSyntax simple => IsAlwaysTrueBody(simple.Body),
            ParenthesizedLambdaExpressionSyntax parenthesized => IsAlwaysTrueBody(parenthesized.Body),
            AnonymousMethodExpressionSyntax anonymous => IsAlwaysTrueBody(anonymous.Block),
            _ => false
        };
    }

    private static bool IsAlwaysTrueBody(CSharpSyntaxNode body)
    {
        if (body is ExpressionSyntax expression)
        {
            return Unwrap(expression).IsKind(SyntaxKind.TrueLiteralExpression);
        }

        if (body is not BlockSyntax block)
        {
            return false;
        }

        var returns = block
            .DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax)
            .OfType<ReturnStatementSyntax>()
            .ToList();

        return returns.Count > 0
               && block.Statements.LastOrDefault() is ReturnStatementSyntax
               && returns.TrueForAll(static statement =>
                   statement.Expression is not null
                   && Unwrap(statement.Expression).IsKind(SyntaxKind.TrueLiteralExpression));
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current;
    }
}
