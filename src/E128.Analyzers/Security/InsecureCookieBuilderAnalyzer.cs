using System;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128283: Flags a <c lang="csharp">CookieBuilder</c> assignment that turns off <c lang="csharp">HttpOnly</c>
///     or sets <c lang="csharp">SecurePolicy</c> to <c lang="csharp">None</c>. The cookie is the login,
///     so script access and plain HTTP both hand it to an attacker. Ported from
///     DotnetSecurityAnalyzers DSA005.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InsecureCookieBuilderAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128283";

    private const string CookieBuilderTypeName = "Microsoft.AspNetCore.Http.CookieBuilder";

    private const string CookieSecurePolicyTypeName = "Microsoft.AspNetCore.Http.CookieSecurePolicy";

    private const string HttpOnlyPropertyName = "HttpOnly";

    private const string SecurePolicyPropertyName = "SecurePolicy";

    private const string NoneFieldName = "None";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Security cookie is weakened",
        "The security cookie weakens HttpOnly or SecurePolicy. Use the safe value.",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "An authentication, session, or antiforgery cookie with HttpOnly false is readable by script. SecurePolicy None sends it over plain HTTP. Ported from DotnetSecurityAnalyzers DSA005.");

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

        var cookieBuilder = context.Compilation.GetTypeByMetadataName(CookieBuilderTypeName);
        if (cookieBuilder is null)
        {
            return;
        }

        var securePolicy = context.Compilation.GetTypeByMetadataName(CookieSecurePolicyTypeName);

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeAssignment(nodeContext, cookieBuilder, securePolicy),
            SyntaxKind.SimpleAssignmentExpression);
    }

    private static void AnalyzeAssignment(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol cookieBuilder,
        INamedTypeSymbol? securePolicy)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;

        if (GetCookieProperty(context, assignment, cookieBuilder) is not { } property)
        {
            return;
        }

        if (!IsHttpOnlyOff(assignment, property) && !IsSecurePolicyNone(assignment, property, securePolicy, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.GetLocation()));
    }

    private static IPropertySymbol? GetCookieProperty(
        SyntaxNodeAnalysisContext context,
        AssignmentExpressionSyntax assignment,
        INamedTypeSymbol cookieBuilder)
    {
        if (context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol
            is not IPropertySymbol property)
        {
            return null;
        }

        return SymbolEqualityComparer.Default.Equals(property.ContainingType, cookieBuilder) ? property : null;
    }

    private static bool IsHttpOnlyOff(AssignmentExpressionSyntax assignment, IPropertySymbol property)
    {
        return string.Equals(property.Name, HttpOnlyPropertyName, StringComparison.Ordinal)
               && Unwrap(assignment.Right).IsKind(SyntaxKind.FalseLiteralExpression);
    }

    private static bool IsSecurePolicyNone(
        AssignmentExpressionSyntax assignment,
        IPropertySymbol property,
        INamedTypeSymbol? securePolicy,
        SyntaxNodeAnalysisContext context)
    {
        return string.Equals(property.Name, SecurePolicyPropertyName, StringComparison.Ordinal)
               && securePolicy is not null
               && context.SemanticModel.GetSymbolInfo(Unwrap(assignment.Right), context.CancellationToken).Symbol
               is IFieldSymbol field
               && string.Equals(field.Name, NoneFieldName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(field.ContainingType, securePolicy);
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
