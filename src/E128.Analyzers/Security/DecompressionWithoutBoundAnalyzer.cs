using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128267: A read loop over a decompression stream writes into a
///     <c lang="csharp">MemoryStream</c> with no running output bound. A crafted archive
///     then expands without limit.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DecompressionWithoutBoundAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128267";

    private const string MemoryStreamMetadataName = "System.IO.MemoryStream";

    private static readonly string[] DecompressionMetadataNames =
    [
        "System.IO.Compression.GZipStream",
        "System.IO.Compression.DeflateStream",
        "System.IO.Compression.BrotliStream",
        "System.IO.Compression.ZLibStream",
    ];

    private static readonly string[] ReadNames = ["Read", "ReadAsync"];

    private static readonly string[] WriteNames = ["Write", "WriteAsync"];

    private static readonly string[] CopyNames = ["CopyTo", "CopyToAsync"];

    private static readonly string[] ThrowIfNames = ["ThrowIfGreaterThan", "ThrowIfGreaterThanOrEqual"];

    private static readonly string[] BoundWords = ["max", "limit", "cap", "bound"];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Decompression loop has no output bound",
        "Decompression loop writes into a MemoryStream with no output bound: track the total and stop at a cap",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A decompression loop that writes into a MemoryStream with no running total and no entry length test expands an archive bomb without limit. Track the total and stop at a cap.");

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
            if (!SyntaxTokenScan.ContainsAny(
                    start.Compilation,
                    ["Read", "ReadAsync", "Write", "WriteAsync", "CopyTo", "CopyToAsync"],
                    start.CancellationToken))
            {
                return;
            }

            var memoryStream = start.Compilation.GetTypeByMetadataName(MemoryStreamMetadataName);

            if (memoryStream is null)
            {
                return;
            }

            var decompression = ResolveDecompression(start.Compilation);

            if (decompression.Length is 0)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                node => Analyze(node, decompression, memoryStream),
                SyntaxKind.WhileStatement,
                SyntaxKind.DoStatement,
                SyntaxKind.ForStatement);
            start.RegisterSyntaxNodeAction(
                node => AnalyzeCopy(node, decompression, memoryStream),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> decompression,
        INamedTypeSymbol memoryStream)
    {
        if (context.Node is not StatementSyntax loop
            || !HasRead(loop, context, decompression)
            || !HasWrite(loop, context, memoryStream)
            || HasBound(loop, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, loop.GetLocation()));
    }

    private static bool HasRead(
        StatementSyntax loop,
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> decompression)
    {
        foreach (var invocation in loop.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (IsOneOf(invocation, ReadNames)
                && context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol
                && ReceiverType(invocation, context) is { } receiverType
                && IsDecompression(receiverType, decompression))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasWrite(
        StatementSyntax loop,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol memoryStream)
    {
        foreach (var invocation in loop.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (IsOneOf(invocation, WriteNames)
                && ReceiverType(invocation, context) is { } receiverType
                && SymbolEqualityComparer.Default.Equals(receiverType, memoryStream))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasBound(StatementSyntax loop, SyntaxNodeAnalysisContext context)
    {
        return HasBoundComparison(loop) || HasThrowIfGreaterThan(loop, context);
    }

    private static bool HasBoundComparison(StatementSyntax loop)
    {
        foreach (var condition in Conditions(loop))
        {
            foreach (var comparison in condition.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>())
            {
                if (IsBoundComparison(comparison))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasThrowIfGreaterThan(StatementSyntax loop, SyntaxNodeAnalysisContext context)
    {
        foreach (var invocation in loop.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (IsOneOf(invocation, ThrowIfNames)
                && context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol { IsStatic: true } method
                && string.Equals(method.ContainingType.ToDisplayString(), "System.ArgumentOutOfRangeException", StringComparison.Ordinal)
                && IsRunningTotal(loop, invocation))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsRunningTotal(StatementSyntax loop, InvocationExpressionSyntax invocation)
    {
        if (invocation.ArgumentList.Arguments.Count is 0)
        {
            return false;
        }

        var name = ExpressionUnwrapper.Parentheses(invocation.ArgumentList.Arguments[0].Expression) switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            _ => string.Empty,
        };

        return name.Length > 0
               && loop.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(assignment =>
                   assignment.IsKind(SyntaxKind.AddAssignmentExpression)
                   && string.Equals(NameOf(assignment.Left), name, StringComparison.Ordinal));
    }

    private static string NameOf(ExpressionSyntax expression)
    {
        return expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            _ => string.Empty,
        };
    }

    private static IEnumerable<ExpressionSyntax> Conditions(StatementSyntax loop)
    {
        if (loop is WhileStatementSyntax whileStatement)
        {
            yield return whileStatement.Condition;
        }
        else if (loop is DoStatementSyntax doStatement)
        {
            yield return doStatement.Condition;
        }
        else if (loop is ForStatementSyntax forStatement && forStatement.Condition is { } condition)
        {
            yield return condition;
        }

        foreach (var ifStatement in loop.DescendantNodes().OfType<IfStatementSyntax>())
        {
            yield return ifStatement.Condition;
        }
    }

    private static bool IsBoundComparison(BinaryExpressionSyntax comparison)
    {
        if (comparison.Kind() is not (SyntaxKind.GreaterThanExpression
            or SyntaxKind.GreaterThanOrEqualExpression
            or SyntaxKind.LessThanExpression
            or SyntaxKind.LessThanOrEqualExpression))
        {
            return false;
        }

        return IsBoundSide(comparison.Left) || IsBoundSide(comparison.Right)
               || (IsCounter(comparison.Left) && IsPositiveLiteral(comparison.Right))
               || (IsCounter(comparison.Right) && IsPositiveLiteral(comparison.Left));
    }

    private static bool IsBoundSide(ExpressionSyntax expression)
    {
        var value = ExpressionUnwrapper.Parentheses(expression);

        if (value is MemberAccessExpressionSyntax access
            && (string.Equals(access.Name.Identifier.ValueText, "Length", StringComparison.Ordinal)
                || string.Equals(access.Name.Identifier.ValueText, "Position", StringComparison.Ordinal)))
        {
            return true;
        }

        var name = value switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            _ => string.Empty,
        };

        foreach (var word in BoundWords)
        {
            if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCounter(ExpressionSyntax expression)
    {
        var value = ExpressionUnwrapper.Parentheses(expression);
        return value is IdentifierNameSyntax identifier
               && identifier.Identifier.ValueText.IndexOf("total", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsPositiveLiteral(ExpressionSyntax expression)
    {
        var value = ExpressionUnwrapper.Parentheses(expression);
        return value is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.NumericLiteralExpression)
               && literal.Token.Value is int and > 0 or uint and > 0 or long and > 0 or ulong and > 0;
    }

    private static bool IsOneOf(InvocationExpressionSyntax invocation, string[] names)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        foreach (var name in names)
        {
            if (string.Equals(access.Name.Identifier.ValueText, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static ITypeSymbol? ReceiverType(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        return invocation.Expression is MemberAccessExpressionSyntax access
            ? context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type
            : null;
    }

    private static bool IsDecompression(ITypeSymbol receiverType, ImmutableArray<INamedTypeSymbol> decompression)
    {
        foreach (var type in decompression)
        {
            if (TypeSymbols.IsOrDerivesFrom(receiverType, type))
            {
                return true;
            }
        }

        return false;
    }

    private static void AnalyzeCopy(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> decompression,
        INamedTypeSymbol memoryStream)
    {
        if (context.Node is not InvocationExpressionSyntax invocation
            || !IsOneOf(invocation, CopyNames)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || method.IsStatic
            || ReceiverType(invocation, context) is not { } receiverType
            || !IsDecompression(receiverType, decompression)
            || invocation.ArgumentList.Arguments.Count is 0
            || context.SemanticModel.GetTypeInfo(invocation.ArgumentList.Arguments[0].Expression, context.CancellationToken).Type is not { } destination
            || !TypeSymbols.WalkBaseTypes(destination, current => SymbolEqualityComparer.Default.Equals(current, memoryStream)))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static ImmutableArray<INamedTypeSymbol> ResolveDecompression(Compilation compilation)
    {
        var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();

        foreach (var name in DecompressionMetadataNames)
        {
            if (compilation.GetTypeByMetadataName(name) is { } type)
            {
                builder.Add(type);
            }
        }

        return builder.ToImmutable();
    }
}
