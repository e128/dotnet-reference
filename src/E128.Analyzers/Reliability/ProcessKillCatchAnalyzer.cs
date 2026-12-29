using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128429: Reports a filtered catch around <c lang="csharp">Process.Kill(entireProcessTree: true)</c>
///     that omits a documented exception type from its positive type pattern.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProcessKillCatchAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128429";

    internal static readonly ImmutableArray<(string MetadataName, string ShortName)> RequiredTypes =
    [
        ("System.AggregateException", "AggregateException"),
        ("System.NotSupportedException", "NotSupportedException"),
        ("System.ComponentModel.Win32Exception", "Win32Exception"),
        ("System.InvalidOperationException", "InvalidOperationException"),
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Process kill catch omits documented exceptions",
        "This catch filter around Process.Kill(entireProcessTree: true) omits {0}",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Kill with entireProcessTree true can throw AggregateException, NotSupportedException, " +
        "Win32Exception, and InvalidOperationException. A filter that omits one lets it escape.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeFilteredCatch, SyntaxKind.CatchClause);
    }

    private static void AnalyzeFilteredCatch(SyntaxNodeAnalysisContext context)
    {
        var catchClause = (CatchClauseSyntax)context.Node;
        if (catchClause.Filter is null
            || !TryGetMissing(catchClause, context.SemanticModel, context.CancellationToken, out var missingShortNames))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            catchClause.Filter.FilterExpression.GetLocation(),
            string.Join(", ", missingShortNames)));
    }

    internal static bool TryGetMissing(
        CatchClauseSyntax catchClause,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out ImmutableArray<string> missingShortNames)
    {
        missingShortNames = [];
        if (catchClause.Filter is null
            || catchClause.Parent is not TryStatementSyntax tryStatement
            || !ContainsKillTree(tryStatement.Block, semanticModel, cancellationToken)
            || HasSurroundingCatchAll(catchClause, semanticModel, cancellationToken))
        {
            return false;
        }

        var covered = PositivePatternMetadataNames(catchClause.Filter.FilterExpression, semanticModel, cancellationToken);
        var missing = ImmutableArray.CreateBuilder<string>();
        foreach (var (metadataName, shortName) in RequiredTypes)
        {
            if (!covered.Contains(metadataName))
            {
                missing.Add(shortName);
            }
        }

        if (missing.Count is 0)
        {
            return false;
        }

        missingShortNames = missing.ToImmutable();
        return true;
    }

    private static bool ContainsKillTree(
        BlockSyntax block,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in block.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (IsKillTree(invocation, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsKillTree(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol { Name: "Kill" } method
            || !TypeSymbols.IsNamed(method.ContainingType, "Process", "System.Diagnostics")
            || semanticModel.GetOperation(invocation, cancellationToken) is not IInvocationOperation operation)
        {
            return false;
        }

        foreach (var argument in operation.Arguments)
        {
            if (string.Equals(argument.Parameter?.Name, "entireProcessTree", StringComparison.Ordinal)
                && argument.Value.ConstantValue is { HasValue: true, Value: true })
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasSurroundingCatchAll(
        CatchClauseSyntax catchClause,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        for (var current = catchClause.Parent; current is not null; current = current.Parent)
        {
            if (current is TryStatementSyntax tryStatement
                && TryHasCatchAll(tryStatement, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryHasCatchAll(
        TryStatementSyntax tryStatement,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var clause in tryStatement.Catches)
        {
            if (IsCatchAll(clause, semanticModel, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCatchAll(
        CatchClauseSyntax clause,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (clause.Filter is not null)
        {
            return false;
        }

        if (clause.Declaration is null)
        {
            return true;
        }

        var type = semanticModel.GetTypeInfo(clause.Declaration.Type, cancellationToken).Type;
        return type is not null
               && (TypeSymbols.IsNamed(type, "Exception", "System")
                   || type.SpecialType is SpecialType.System_Object);
    }

    private static HashSet<string> PositivePatternMetadataNames(
        ExpressionSyntax filterExpression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var covered = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<ExpressionSyntax>();
        pending.Push(filterExpression);
        while (pending.Count > 0)
        {
            var current = ExpressionUnwrapper.Parentheses(pending.Pop());
            if (current is IsPatternExpressionSyntax isPattern)
            {
                CollectPatternTypes(isPattern.Pattern, semanticModel, covered, cancellationToken);
            }
            else if (current is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.IsExpression))
            {
                AddConstantPatternType(binary.Right, semanticModel, covered, cancellationToken);
            }
            else if (current is BinaryExpressionSyntax logicalOr && logicalOr.IsKind(SyntaxKind.LogicalOrExpression))
            {
                pending.Push(logicalOr.Right);
                pending.Push(logicalOr.Left);
            }
        }

        if (covered.Contains("System.Exception"))
        {
            foreach (var (metadataName, _) in RequiredTypes)
            {
                covered.Add(metadataName);
            }
        }

        return covered;
    }

    private static void CollectPatternTypes(
        PatternSyntax pattern,
        SemanticModel semanticModel,
        HashSet<string> covered,
        CancellationToken cancellationToken)
    {
        var pending = new Stack<PatternSyntax>();
        pending.Push(pattern);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is TypePatternSyntax typePattern)
            {
                AddType(typePattern.Type, semanticModel, covered, cancellationToken);
            }
            else if (current is DeclarationPatternSyntax declaration)
            {
                AddType(declaration.Type, semanticModel, covered, cancellationToken);
            }
            else if (current is BinaryPatternSyntax binary)
            {
                pending.Push(binary.Right);
                pending.Push(binary.Left);
            }
            else if (current is ParenthesizedPatternSyntax parenthesized)
            {
                pending.Push(parenthesized.Pattern);
            }
            else if (current is UnaryPatternSyntax unary && !unary.IsKind(SyntaxKind.NotPattern))
            {
                pending.Push(unary.Pattern);
            }
            else if (current is ConstantPatternSyntax constant)
            {
                AddConstantPatternType(constant.Expression, semanticModel, covered, cancellationToken);
            }
        }
    }

    private static void AddConstantPatternType(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        HashSet<string> covered,
        CancellationToken cancellationToken)
    {
        var symbol = semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol as ITypeSymbol;
        if (symbol is { TypeKind: not TypeKind.Error })
        {
            AddCovered(symbol, covered);
            return;
        }

        var name = expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            _ => GetSyntaxName(expression as TypeSyntax),
        };
        AddCoveredByName(name, semanticModel, covered);
    }

    private static void AddType(
        TypeSyntax typeSyntax,
        SemanticModel semanticModel,
        HashSet<string> covered,
        CancellationToken cancellationToken)
    {
        var symbol = semanticModel.GetSymbolInfo(typeSyntax, cancellationToken).Symbol as ITypeSymbol;
        if (symbol is { TypeKind: not TypeKind.Error })
        {
            AddCovered(symbol, covered);
            return;
        }

        AddCoveredByName(GetSyntaxName(typeSyntax), semanticModel, covered);
    }

    private static void AddCoveredByName(
        string name,
        SemanticModel semanticModel,
        HashSet<string> covered)
    {
        var metadataName = ResolveMetadataName(name);
        if (metadataName.Length is 0)
        {
            return;
        }

        if (semanticModel.Compilation.GetTypeByMetadataName(metadataName) is null)
        {
            return;
        }

        covered.Add(metadataName);
    }

    private static string GetSyntaxName(TypeSyntax? typeSyntax)
    {
        return typeSyntax switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => string.Empty,
        };
    }

    private static string ResolveMetadataName(string name)
    {
        return name switch
        {
            "AggregateException" => "System.AggregateException",
            "NotSupportedException" => "System.NotSupportedException",
            "Win32Exception" => "System.ComponentModel.Win32Exception",
            "InvalidOperationException" => "System.InvalidOperationException",
            "Exception" => "System.Exception",
            _ => string.Empty,
        };
    }

    private static void AddCovered(ITypeSymbol type, HashSet<string> covered)
    {

        if (TypeSymbols.IsNamed(type, "AggregateException", "System"))
        {
            covered.Add("System.AggregateException");
        }
        else if (TypeSymbols.IsNamed(type, "NotSupportedException", "System"))
        {
            covered.Add("System.NotSupportedException");
        }
        else if (TypeSymbols.IsNamed(type, "Win32Exception", "System.ComponentModel"))
        {
            covered.Add("System.ComponentModel.Win32Exception");
        }
        else if (TypeSymbols.IsNamed(type, "InvalidOperationException", "System"))
        {
            covered.Add("System.InvalidOperationException");
        }
        else if (TypeSymbols.IsNamed(type, "Exception", "System"))
        {
            covered.Add("System.Exception");
        }
    }
}
