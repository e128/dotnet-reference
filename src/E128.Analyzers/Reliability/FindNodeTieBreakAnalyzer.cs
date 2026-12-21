using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FindNodeTieBreakAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128423";

    private const string TieBreakParameterName = "getInnermostNodeForTie";

    private const string FindNodeName = "FindNode";

    private const string RegisterNodeFixName = "RegisterNodeFix";

    private const string SyntaxNodeMetadataName = "Microsoft.CodeAnalysis.SyntaxNode";

    private const string InvocationSyntaxMetadataName = "Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "FindNode omits the innermost tie break for an invocation",
        "'{0}' can return an outer node at a shared span; pass 'getInnermostNodeForTie: true' when the result must be an invocation",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true);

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
        var syntaxNode = context.Compilation.GetTypeByMetadataName(SyntaxNodeMetadataName);
        var invocationType = context.Compilation.GetTypeByMetadataName(InvocationSyntaxMetadataName);
        if (syntaxNode is null || invocationType is null)
        {
            return;
        }

        var types = new RoslynTypes(syntaxNode, invocationType);
        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, types),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, RoslynTypes types)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return;
        }

        var name = ResolveRuleName(invocation, method, context.SemanticModel, types, context.CancellationToken);
        if (name is null || HasTrueTieBreak(invocation, method, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        var report = string.Equals(name, RegisterNodeFixName, StringComparison.Ordinal)
                     || IsExpectedAsInvocation(invocation, context.SemanticModel, types, context.CancellationToken);
        if (!report)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), name));
    }

    private static string? ResolveRuleName(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        SemanticModel semanticModel,
        RoslynTypes types,
        CancellationToken cancellationToken)
    {
        if (string.Equals(method.Name, FindNodeName, StringComparison.Ordinal)
            && TypeSymbols.DerivesFrom(method.ContainingType, types.SyntaxNode))
        {
            return FindNodeName;
        }

        return IsRegisterNodeFixInvocation(invocation, method, semanticModel, types, cancellationToken)
            ? RegisterNodeFixName
            : null;
    }

    private static bool IsRegisterNodeFixInvocation(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        SemanticModel semanticModel,
        RoslynTypes types,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(method.Name, RegisterNodeFixName, StringComparison.Ordinal)
            || GetGenericName(invocation) is not { TypeArgumentList.Arguments.Count: 1 } generic)
        {
            return false;
        }

        var typeArgument = generic.TypeArgumentList.Arguments[0];
        return semanticModel.GetSymbolInfo(typeArgument, cancellationToken).Symbol is ITypeSymbol symbol
               && SymbolEqualityComparer.Default.Equals(symbol, types.InvocationSyntax);
    }

    private static GenericNameSyntax? GetGenericName(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax { Name: GenericNameSyntax generic } => generic,
            GenericNameSyntax generic => generic,
            _ => null,
        };
    }

    private static bool HasTrueTieBreak(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var arguments = invocation.ArgumentList.Arguments;
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var parameter = ResolveParameter(argument, index, method);
            if (parameter is null || !string.Equals(parameter.Name, TieBreakParameterName, StringComparison.Ordinal))
            {
                continue;
            }

            var constant = semanticModel.GetConstantValue(argument.Expression, cancellationToken);
            return constant.HasValue && constant.Value is true;
        }

        return false;
    }

    private static IParameterSymbol? ResolveParameter(ArgumentSyntax argument, int index, IMethodSymbol method)
    {
        if (argument.NameColon is { } nameColon)
        {
            var name = nameColon.Name.Identifier.ValueText;
            foreach (var parameter in method.Parameters)
            {
                if (string.Equals(parameter.Name, name, StringComparison.Ordinal))
                {
                    return parameter;
                }
            }

            return null;
        }

        return index < method.Parameters.Length ? method.Parameters[index] : null;
    }

    private static bool IsExpectedAsInvocation(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        RoslynTypes types,
        CancellationToken cancellationToken)
    {
        return IsExpectedExpression(invocation, semanticModel, types, cancellationToken)
               || IsExpectedThroughLocal(invocation, semanticModel, types, cancellationToken);
    }

    private static bool IsExpectedThroughLocal(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        RoslynTypes types,
        CancellationToken cancellationToken)
    {
        if (invocation.Parent is not EqualsValueClauseSyntax
            {
                Parent: VariableDeclaratorSyntax
                {
                    Parent: VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax }
                } declarator
            })
        {
            return false;
        }

        if (semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local
            || declarator.FirstAncestorOrSelf<BlockSyntax>() is not { } block)
        {
            return false;
        }

        foreach (var name in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (IsInsideNestedFunction(name, block)
                || !SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(name, cancellationToken).Symbol,
                    local))
            {
                continue;
            }

            if (IsExpectedExpression(name, semanticModel, types, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideNestedFunction(SyntaxNode node, SyntaxNode boundary)
    {
        for (var current = node.Parent; current is not null && current != boundary; current = current.Parent)
        {
            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsExpectedExpression(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        RoslynTypes types,
        CancellationToken cancellationToken)
    {
        var current = expression;
        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current.Parent switch
        {
            IsPatternExpressionSyntax isPattern when isPattern.Expression == current =>
                IsInvocationPattern(isPattern.Pattern, semanticModel, types, cancellationToken),
            BinaryExpressionSyntax binary when binary.Left == current
                && binary.Right is TypeSyntax rightType
                && (binary.IsKind(SyntaxKind.AsExpression) || binary.IsKind(SyntaxKind.IsExpression)) =>
                IsInvocationType(rightType, semanticModel, types, cancellationToken),
            CastExpressionSyntax cast when cast.Expression == current =>
                IsInvocationType(cast.Type, semanticModel, types, cancellationToken),
            _ => false,
        };
    }

    private static bool IsInvocationPattern(
        PatternSyntax pattern,
        SemanticModel semanticModel,
        RoslynTypes types,
        CancellationToken cancellationToken)
    {
        var current = pattern;
        while (true)
        {
            switch (current)
            {
                case UnaryPatternSyntax unary:
                    current = unary.Pattern;
                    break;
                case ParenthesizedPatternSyntax parenthesized:
                    current = parenthesized.Pattern;
                    break;
                case DeclarationPatternSyntax declaration:
                    return IsInvocationType(declaration.Type, semanticModel, types, cancellationToken);
                case TypePatternSyntax typePattern:
                    return IsInvocationType(typePattern.Type, semanticModel, types, cancellationToken);
                default:
                    return false;
            }
        }
    }

    private static bool IsInvocationType(
        TypeSyntax typeSyntax,
        SemanticModel semanticModel,
        RoslynTypes types,
        CancellationToken cancellationToken)
    {
        var type = semanticModel.GetTypeInfo(typeSyntax, cancellationToken).Type;
        return type is not null && SymbolEqualityComparer.Default.Equals(type, types.InvocationSyntax);
    }

    private sealed class RoslynTypes
    {
        internal RoslynTypes(INamedTypeSymbol syntaxNode, INamedTypeSymbol invocationSyntax)
        {
            SyntaxNode = syntaxNode;
            InvocationSyntax = invocationSyntax;
        }

        internal INamedTypeSymbol SyntaxNode { get; }

        internal INamedTypeSymbol InvocationSyntax { get; }
    }
}
