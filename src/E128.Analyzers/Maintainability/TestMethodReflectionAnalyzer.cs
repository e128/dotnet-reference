using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Maintainability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestMethodReflectionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128090";

    private const string BindingFlagsMetadataName = "System.Reflection.BindingFlags";

    private const string TypeMetadataName = "System.Type";

    private const int NonPublicFlag = 32;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid reflection in test methods",
        "Test method uses {0} — consider testing through public API instead",
        "E128-Maintainability",
        DiagnosticSeverity.Info,
        true);

    private static readonly ImmutableArray<string> ReflectionMethods =
        ["GetMethod", "GetProperty", "GetField"];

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
            var bindingFlagsType = startContext.Compilation.GetTypeByMetadataName(BindingFlagsMetadataName);
            var typeType = startContext.Compilation.GetTypeByMetadataName(TypeMetadataName);
            if (bindingFlagsType is null || typeType is null)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeMethod(nodeContext, bindingFlagsType, typeType),
                SyntaxKind.MethodDeclaration);
        });
    }

    private static void AnalyzeMethod(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol bindingFlagsType,
        INamedTypeSymbol typeType)
    {
        var declaration = (MethodDeclarationSyntax)context.Node;

        if (XunitTestHelper.GetFactOrTheoryAttribute(declaration) is null)
        {
            return;
        }

        var reflectionCalls = new List<InvocationExpressionSyntax>();
        foreach (var node in declaration.DescendantNodes())
        {
            if (node is InvocationExpressionSyntax invocation)
            {
                if (AnalyzeInvocation(context, invocation, bindingFlagsType, typeType))
                {
                    reflectionCalls.Add(invocation);
                }
            }
            else if (node is IdentifierNameSyntax identifier
                     && !IsInsideReflectionCall(reflectionCalls, identifier))
            {
                AnalyzeIdentifier(context, identifier, bindingFlagsType);
            }
        }
    }

    private static bool IsInsideReflectionCall(
        List<InvocationExpressionSyntax> reflectionCalls,
        IdentifierNameSyntax identifier)
    {
        return reflectionCalls.Exists(call => call.ArgumentList.Span.Contains(identifier.Span));
    }

    private static bool AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation,
        INamedTypeSymbol bindingFlagsType,
        INamedTypeSymbol typeType)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member
            || !ReflectionMethods.Contains(member.Name.Identifier.ValueText, StringComparer.Ordinal)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !TypeSymbols.DerivesFrom(method.ContainingType, typeType))
        {
            return false;
        }

        if (!RequestsNonPublic(context, invocation, bindingFlagsType))
        {
            return true;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), method.Name));
        return true;
    }

    private static bool RequestsNonPublic(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation,
        INamedTypeSymbol bindingFlagsType)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (context.SemanticModel.GetTypeInfo(argument.Expression, context.CancellationToken).Type is not { } type
                || !SymbolEqualityComparer.Default.Equals(type, bindingFlagsType))
            {
                continue;
            }

            var constant = context.SemanticModel.GetConstantValue(argument.Expression, context.CancellationToken);
            if (!constant.HasValue
                || constant.Value is not int value
                || (value & NonPublicFlag) is 0)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static void AnalyzeIdentifier(
        SyntaxNodeAnalysisContext context,
        IdentifierNameSyntax identifier,
        INamedTypeSymbol bindingFlagsType)
    {
        if (string.Equals(identifier.Identifier.ValueText, "var", StringComparison.Ordinal))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol is not INamedTypeSymbol symbol
            || !SymbolEqualityComparer.Default.Equals(symbol, bindingFlagsType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), "BindingFlags"));
    }
}
