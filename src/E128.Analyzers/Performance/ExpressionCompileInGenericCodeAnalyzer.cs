using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExpressionCompileInGenericCodeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128405";

    private const string ExpressionMetadataName = "System.Linq.Expressions.Expression";

    private const string ExpressionOfTMetadataName = "System.Linq.Expressions.Expression`1";

    private const string LambdaExpressionMetadataName = "System.Linq.Expressions.LambdaExpression";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Compiled expression delegate in generic code is never tiered",
        "'Expression.Lambda(...).Compile()' in generic code creates a delegate that is never tiered — use a generic method or type instead",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A delegate compiled once from an expression tree keeps no profile data and never gets a Tier 1 recompile. " +
        "A generic method or a generic helper class is compiled and tiered normally.");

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
            var expression = start.Compilation.GetTypeByMetadataName(ExpressionMetadataName);
            var expressionOfT = start.Compilation.GetTypeByMetadataName(ExpressionOfTMetadataName);
            var lambdaExpression = start.Compilation.GetTypeByMetadataName(LambdaExpressionMetadataName);
            if (expression is null || (expressionOfT is null && lambdaExpression is null))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, expression, expressionOfT, lambdaExpression),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol expressionType,
        INamedTypeSymbol? expressionOfT,
        INamedTypeSymbol? lambdaExpressionType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "Compile", StringComparison.Ordinal)
            || access.Expression is not InvocationExpressionSyntax lambdaCall)
        {
            return;
        }

        if (!IsCompileCall(invocation, context.SemanticModel, expressionOfT, lambdaExpressionType, context.CancellationToken)
            || !IsLambdaCall(lambdaCall, context.SemanticModel, expressionType, context.CancellationToken)
            || !IsInGenericContext(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsCompileCall(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol? expressionOfT,
        INamedTypeSymbol? lambdaExpressionType,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol compileMethod
               && !compileMethod.IsStatic
               && compileMethod.Parameters.Length is 0
               && IsCompileOwner(compileMethod.ContainingType, expressionOfT, lambdaExpressionType);
    }

    private static bool IsLambdaCall(
        InvocationExpressionSyntax lambdaCall,
        SemanticModel model,
        INamedTypeSymbol expressionType,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(lambdaCall, cancellationToken).Symbol is IMethodSymbol lambdaMethod
               && lambdaMethod.IsStatic
               && string.Equals(lambdaMethod.Name, "Lambda", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(lambdaMethod.ContainingType, expressionType);
    }

    private static bool IsCompileOwner(
        INamedTypeSymbol containingType,
        INamedTypeSymbol? expressionOfT,
        INamedTypeSymbol? lambdaExpressionType)
    {
        var original = containingType.OriginalDefinition;
        return (expressionOfT is not null && SymbolEqualityComparer.Default.Equals(original, expressionOfT))
               || (lambdaExpressionType is not null && SymbolEqualityComparer.Default.Equals(original, lambdaExpressionType));
    }

    private static bool IsInGenericContext(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is TypeDeclarationSyntax typeDeclaration && HasTypeParameters(typeDeclaration.TypeParameterList))
            {
                return true;
            }

            if (current is MethodDeclarationSyntax method && HasTypeParameters(method.TypeParameterList))
            {
                return true;
            }

            if (current is LocalFunctionStatementSyntax localFunction && HasTypeParameters(localFunction.TypeParameterList))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTypeParameters(TypeParameterListSyntax? typeParameterList)
    {
        return typeParameterList is { Parameters.Count: > 0 };
    }
}
