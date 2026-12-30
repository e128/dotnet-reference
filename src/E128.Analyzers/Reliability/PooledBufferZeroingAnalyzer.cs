using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128110: Return on an ArrayPool buffer must follow CryptographicOperations.ZeroMemory of the
///     whole rented array, in the same finally block. A clearArray argument of <see langword="true" /> does
///     not satisfy the rule.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PooledBufferZeroingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128110";
    internal const string UseAfterReturnDiagnosticId = "E128111";

    private const string ArrayPoolMetadataName = "System.Buffers.ArrayPool`1";
    private const string CryptographicOperationsMetadataName = "System.Security.Cryptography.CryptographicOperations";
    private const int MinReturnArguments = 1;
    private const int MaxReturnArguments = 2;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Zero a pooled buffer before Return",
        "Zero '{0}' with CryptographicOperations.ZeroMemory (whole array) before Return in finally or on a guarded completion path",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A rented array is oversized and keeps its old contents. Call CryptographicOperations.ZeroMemory on the " +
        "whole array before returning it. Use finally only when all consumers have finished. On a guarded completion path, " +
        "clear the array immediately before returning it. Return(buffer, clearArray: true) does not satisfy the rule.");

    private static readonly DiagnosticDescriptor UseAfterReturnRule = new(
        UseAfterReturnDiagnosticId,
        "Do not use a pooled buffer after Return",
        "'{0}' is used after it is returned to the pool",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "After Return the pool may hand the array to another caller. A later read or write is a use-after-free. " +
        "Return from a finally block only when no other thread or pending async operation still uses the buffer. " +
        "Abandoning the buffer is safer than a use-after-free.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, UseAfterReturnRule];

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
            var cryptoType = compilationContext.Compilation.GetTypeByMetadataName(CryptographicOperationsMetadataName);

            _ = MetadataTypes.TryRegisterForTypes(
                compilationContext,
                ArrayPoolMetadataName,
                (nodeContext, poolTypes) => AnalyzeInvocation(nodeContext, poolTypes, cryptoType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> poolTypes,
        INamedTypeSymbol? cryptoType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess
            || !string.Equals(memberAccess.Name.Identifier.ValueText, "Return", StringComparison.Ordinal))
        {
            return;
        }

        var args = invocation.ArgumentList.Arguments;
        if (args.Count is < MinReturnArguments or > MaxReturnArguments)
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.ContainsOriginalDefinition(poolTypes, method.ContainingType))
        {
            return;
        }

        var model = context.SemanticModel;
        var bufferSymbol = model.GetSymbolInfo(args[0].Expression, context.CancellationToken).Symbol;
        var finallyClause = FindEnclosingFinally(invocation);

        if (bufferSymbol is not null)
        {
            ReportUseAfterReturn(context, invocation, bufferSymbol);
        }

        if (IsZeroedBeforeReturn(bufferSymbol, cryptoType, finallyClause, invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            args[0].Expression.ToString()));
    }

    private static bool IsZeroedBeforeReturn(
        ISymbol? bufferSymbol,
        INamedTypeSymbol? cryptoType,
        FinallyClauseSyntax? finallyClause,
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        return bufferSymbol is not null
               && cryptoType is not null
               && (finallyClause is not null
                   ? ZeroesWholeBufferBefore(finallyClause, invocation, bufferSymbol, cryptoType, context.SemanticModel, context.CancellationToken)
                   : HasGuardedClear(invocation, bufferSymbol, cryptoType, context));
    }

    private static bool HasGuardedClear(
        InvocationExpressionSyntax invocation,
        ISymbol bufferSymbol,
        INamedTypeSymbol cryptoType,
        SyntaxNodeAnalysisContext context)
    {
        if (invocation.Parent is not ExpressionStatementSyntax statement
            || statement.Parent is not BlockSyntax { Parent: IfStatementSyntax } block)
        {
            return false;
        }

        var index = block.Statements.IndexOf(statement);
        return index > 0
               && block.Statements[index - 1] is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax clear }
               && IsZeroMemoryOf(clear, bufferSymbol, cryptoType, context.SemanticModel, context.CancellationToken);
    }

    private static void ReportUseAfterReturn(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation,
        ISymbol bufferSymbol)
    {
        var use = FindUseAfterReturn(invocation, bufferSymbol, context.SemanticModel, context.CancellationToken);
        if (use is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(UseAfterReturnRule, use.GetLocation(), bufferSymbol.Name));
    }

    private static IdentifierNameSyntax? FindUseAfterReturn(
        InvocationExpressionSyntax returnCall,
        ISymbol bufferSymbol,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        SyntaxNode current = returnCall;
        foreach (var ancestor in returnCall.Ancestors())
        {
            if (ancestor is MemberDeclarationSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return null;
            }

            if (ancestor is BlockSyntax block && current is StatementSyntax statement)
            {
                var use = ScanFollowingStatements(block, statement, bufferSymbol, model, cancellationToken, out var reassigned);
                if (reassigned)
                {
                    return null;
                }

                if (use is not null)
                {
                    return use;
                }
            }

            current = ancestor;
        }

        return null;
    }

    private static IdentifierNameSyntax? ScanFollowingStatements(
        BlockSyntax block,
        StatementSyntax statement,
        ISymbol bufferSymbol,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken,
        out bool reassigned)
    {
        reassigned = false;
        var index = block.Statements.IndexOf(statement);
        for (var i = index + 1; i < block.Statements.Count; i++)
        {
            var next = block.Statements[i];
            if (Reassigns(next, bufferSymbol, model, cancellationToken))
            {
                reassigned = true;
                return null;
            }

            IdentifierNameSyntax? use = null;
            foreach (var name in next.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
            {
                if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name, cancellationToken).Symbol, bufferSymbol))
                {
                    use = name;
                    break;
                }
            }
            if (use is not null)
            {
                return use;
            }
        }

        return null;
    }

    private static bool Reassigns(
        StatementSyntax statement,
        ISymbol bufferSymbol,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        return statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment }
               && SymbolEqualityComparer.Default.Equals(
                   model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
                   bufferSymbol);
    }

    private static FinallyClauseSyntax? FindEnclosingFinally(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is FinallyClauseSyntax finallyClause)
            {
                return finallyClause;
            }

            if (ancestor is MemberDeclarationSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return null;
            }
        }

        return null;
    }

    private static bool ZeroesWholeBufferBefore(
        FinallyClauseSyntax finallyClause,
        InvocationExpressionSyntax returnCall,
        ISymbol bufferSymbol,
        INamedTypeSymbol cryptoType,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        return finallyClause.Block.Statements
            .OfType<ExpressionStatementSyntax>()
            .Select(static statement => statement.Expression)
            .OfType<InvocationExpressionSyntax>()
            .Any(call => call.Span.End <= returnCall.SpanStart
                         && IsZeroMemoryOf(call, bufferSymbol, cryptoType, model, cancellationToken));
    }

    private static bool IsZeroMemoryOf(
        InvocationExpressionSyntax call,
        ISymbol bufferSymbol,
        INamedTypeSymbol cryptoType,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        if (call.ArgumentList.Arguments.Count is not 1
            || model.GetSymbolInfo(call, cancellationToken).Symbol is not IMethodSymbol
            {
                Name: "ZeroMemory"
            } zeroMethod
            || !SymbolEqualityComparer.Default.Equals(zeroMethod.ContainingType, cryptoType))
        {
            return false;
        }

        var target = StripSpanAccess(call.ArgumentList.Arguments[0].Expression, model, cancellationToken);
        return SymbolEqualityComparer.Default.Equals(
            model.GetSymbolInfo(target, cancellationToken).Symbol,
            bufferSymbol);
    }

    private static ExpressionSyntax StripSpanAccess(
        ExpressionSyntax expression,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        while (expression is InvocationExpressionSyntax invocation)
        {
            if (invocation.Expression is MemberAccessExpressionSyntax access
                && string.Equals(access.Name.Identifier.ValueText, "AsSpan", StringComparison.Ordinal)
                && invocation.ArgumentList.Arguments.Count is 0)
            {
                expression = access.Expression;
            }
            else if (invocation.Expression is MemberAccessExpressionSyntax asBytes
                     && string.Equals(asBytes.Name.Identifier.ValueText, "AsBytes", StringComparison.Ordinal)
                     && invocation.ArgumentList.Arguments.Count is 1)
            {
                expression = invocation.ArgumentList.Arguments[0].Expression;
            }
            else if (IsStaticWholeArraySpan(invocation, model, cancellationToken))
            {
                expression = invocation.ArgumentList.Arguments[0].Expression;
            }
            else
            {
                break;
            }
        }

        return expression;
    }

    private static bool IsStaticWholeArraySpan(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        return invocation.ArgumentList.Arguments.Count is 1
               && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, "AsSpan", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   method.ContainingType, model.Compilation.GetTypeByMetadataName("System.MemoryExtensions"));
    }
}
