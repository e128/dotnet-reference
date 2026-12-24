using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Testing;

/// <summary>
///     E128428: Reports an xUnit test method that returns early under a <c lang="csharp">File.Exists</c> or
///     <c lang="csharp">Directory.Exists</c> check for a missing fixture. The test then passes without
///     running its assertions.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MissingFixtureEarlyReturnAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128428";

    private static readonly ImmutableArray<string> ExistsIdentifier = ["Exists"];

    private static readonly ImmutableHashSet<string> SkipHelperMembers = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "If",
        "When",
        "Unless");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Test method returns early when a fixture is missing",
        "Test method '{0}' returns early when a fixture is missing; the test passes without asserting",
        "E128-Testing",
        DiagnosticSeverity.Warning,
        true,
        "A test that returns early when a File.Exists or Directory.Exists check is false passes silently. " +
        "Use Assert.Skip or Assert.SkipWhen to report the missing fixture.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext =>
        {
            var fileTypes = MetadataTypes.Find(compilationContext.Compilation, "System.IO.File");
            var directoryTypes = MetadataTypes.Find(compilationContext.Compilation, "System.IO.Directory");

            if ((fileTypes.IsEmpty && directoryTypes.IsEmpty)
                || MetadataTypes.Find(compilationContext.Compilation, "Xunit.FactAttribute").IsEmpty
                || !SyntaxTokenScan.ContainsAny(compilationContext.Compilation, ExistsIdentifier, compilationContext.CancellationToken))
            {
                return;
            }

            var types = new KnownTypes(fileTypes, directoryTypes);
            compilationContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeMethod(nodeContext, types),
                SyntaxKind.MethodDeclaration);
        });
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context, KnownTypes types)
    {
        var declaration = (MethodDeclarationSyntax)context.Node;
        if (declaration.Body is not { } body)
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not { } method
            || !XunitTestHelper.IsXunitTestMethod(method)
            || XunitTestHelper.HasSkipArgument(method))
        {
            return;
        }

        var reported = new HashSet<int>();

        foreach (var guard in SyntaxBoundary.DescendantsOutsideNestedFunctions(body, includeSelf: true)
                     .OfType<IfStatementSyntax>())
        {
            ReportGuard(context, method, guard, types, reported);
        }
    }

    private static void ReportGuard(
        SyntaxNodeAnalysisContext context,
        IMethodSymbol method,
        IfStatementSyntax guard,
        KnownTypes types,
        HashSet<int> reported)
    {
        if (!IsMissingFixtureCondition(guard.Condition, context.SemanticModel, types, context.CancellationToken)
            || ReportsMissingFixture(guard.Statement, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        foreach (var returnStatement in SyntaxBoundary.DescendantsOutsideNestedFunctions(guard.Statement, includeSelf: true)
                     .OfType<ReturnStatementSyntax>())
        {
            ReportBareReturn(context, method, returnStatement, reported);
        }
    }

    private static void ReportBareReturn(
        SyntaxNodeAnalysisContext context,
        IMethodSymbol method,
        ReturnStatementSyntax returnStatement,
        HashSet<int> reported)
    {
        if (returnStatement.Expression is not null || !reported.Add(returnStatement.SpanStart))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, returnStatement.GetLocation(), method.Name));
    }

    private static bool IsMissingFixtureCondition(
        ExpressionSyntax condition,
        SemanticModel model,
        KnownTypes types,
        CancellationToken cancellationToken)
    {
        foreach (var node in condition.DescendantNodesAndSelf())
        {
            if (IsNegatedExistence(node, model, types, cancellationToken)
                || IsFalseComparison(node, model, types, cancellationToken)
                || IsTrueComparison(node, model, types, cancellationToken)
                || IsFalsePattern(node, model, types, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNegatedExistence(
        SyntaxNode node,
        SemanticModel model,
        KnownTypes types,
        CancellationToken cancellationToken)
    {
        return node is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression } negation
               && IsExistenceCheck(negation.Operand, model, types, cancellationToken);
    }

    private static bool IsFalseComparison(
        SyntaxNode node,
        SemanticModel model,
        KnownTypes types,
        CancellationToken cancellationToken)
    {
        if (node is not BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals)
        {
            return false;
        }

        return (IsFalseLiteral(equals.Left) && IsExistenceCheck(equals.Right, model, types, cancellationToken))
               || (IsFalseLiteral(equals.Right) && IsExistenceCheck(equals.Left, model, types, cancellationToken));
    }

    private static bool IsTrueComparison(
        SyntaxNode node,
        SemanticModel model,
        KnownTypes types,
        CancellationToken cancellationToken)
    {
        if (node is not BinaryExpressionSyntax { RawKind: (int)SyntaxKind.NotEqualsExpression } notEquals)
        {
            return false;
        }

        return (IsTrueLiteral(notEquals.Left) && IsExistenceCheck(notEquals.Right, model, types, cancellationToken))
               || (IsTrueLiteral(notEquals.Right) && IsExistenceCheck(notEquals.Left, model, types, cancellationToken));
    }

    private static bool IsFalsePattern(
        SyntaxNode node,
        SemanticModel model,
        KnownTypes types,
        CancellationToken cancellationToken)
    {
        return node is IsPatternExpressionSyntax isPattern
               && isPattern.Pattern is ConstantPatternSyntax constant
               && IsFalseLiteral(constant.Expression)
               && IsExistenceCheck(isPattern.Expression, model, types, cancellationToken);
    }

    private static bool IsExistenceCheck(
        ExpressionSyntax expression,
        SemanticModel model,
        KnownTypes types,
        CancellationToken cancellationToken)
    {
        return ExpressionUnwrapper.Parentheses(expression) is InvocationExpressionSyntax invocation
               && invocation.Expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "Exists", StringComparison.Ordinal)
               && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol { IsStatic: true } method
               && (MetadataTypes.Contains(types.Files, method.ContainingType)
                   || MetadataTypes.Contains(types.Directories, method.ContainingType));
    }

    private static bool IsFalseLiteral(ExpressionSyntax expression)
    {
        return ExpressionUnwrapper.Parentheses(expression) is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.FalseLiteralExpression);
    }

    private static bool IsTrueLiteral(ExpressionSyntax expression)
    {
        return ExpressionUnwrapper.Parentheses(expression) is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.TrueLiteralExpression);
    }

    private static bool ReportsMissingFixture(
        SyntaxNode branch,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in SyntaxBoundary.DescendantsOutsideNestedFunctions(branch, includeSelf: true))
        {
            if (node is ThrowStatementSyntax)
            {
                return true;
            }

            if (node is InvocationExpressionSyntax invocation
                && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol called
                && IsReportingCall(called))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsReportingCall(IMethodSymbol method)
    {
        if (method.ContainingType is not { } containingType)
        {
            return false;
        }

        if (XunitTestHelper.IsAssertType(containingType))
        {
            return OutOfRepoResolverAssertionAnalyzer.SkipMembers.Contains(method.Name)
                   || string.Equals(method.Name, "Fail", StringComparison.Ordinal);
        }

        return string.Equals(containingType.Name, "Skip", StringComparison.Ordinal)
               && SkipHelperMembers.Contains(method.Name);
    }

    private sealed class KnownTypes
    {
        internal KnownTypes(ImmutableArray<INamedTypeSymbol> files, ImmutableArray<INamedTypeSymbol> directories)
        {
            Files = files;
            Directories = directories;
        }

        internal ImmutableArray<INamedTypeSymbol> Files { get; }

        internal ImmutableArray<INamedTypeSymbol> Directories { get; }
    }
}
