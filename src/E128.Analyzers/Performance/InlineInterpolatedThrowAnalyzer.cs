using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InlineInterpolatedThrowAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128401";

    internal const string DoesNotReturnMetadataName = "System.Diagnostics.CodeAnalysis.DoesNotReturnAttribute";

    private const string ExceptionMetadataName = "System.Exception";

    private const string MethodImplMetadataName = "System.Runtime.CompilerServices.MethodImplAttribute";

    private const int AggressiveInliningFlag = 0x0100;

    private const int MaxHotPathStatements = 8;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Interpolated exception message built inline in a hot method",
        "Interpolated exception message for '{0}' is built in the hot path; move the throw to a [DoesNotReturn] helper",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "An interpolated exception message grows the method body and its prologue even when the exception is never thrown. " +
        "A throw helper keeps the hot path small and builds the message only when the throw runs.");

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
            if (MetadataTypes.Find(start.Compilation, DoesNotReturnMetadataName).IsEmpty)
            {
                return;
            }

            var exceptionType = start.Compilation.GetTypeByMetadataName(ExceptionMetadataName);
            var methodImplType = start.Compilation.GetTypeByMetadataName(MethodImplMetadataName);
            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, exceptionType, methodImplType),
                SyntaxKind.ThrowStatement);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? exceptionType,
        INamedTypeSymbol? methodImplType)
    {
        var throwStatement = (ThrowStatementSyntax)context.Node;
        if (!IsInterpolatedExceptionThrow(throwStatement, context.SemanticModel, exceptionType, context.CancellationToken)
            || IsInExceptionHandler(throwStatement)
            || FindEnclosingFunction(throwStatement) is not { } function
            || HasNestedFunctionBoundary(throwStatement, function)
            || !IsHotPath(function, throwStatement, context, methodImplType))
        {
            return;
        }

        var thrownType = throwStatement.Expression is BaseObjectCreationExpressionSyntax creation
            ? context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type
            : null;
        var display = thrownType?.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) ?? "exception";
        context.ReportDiagnostic(Diagnostic.Create(Rule, throwStatement.GetLocation(), display));
    }

    private static bool IsHotPath(
        SyntaxNode function,
        ThrowStatementSyntax throwStatement,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? methodImplType)
    {
        if (HasAggressiveInlining(function, context, methodImplType))
        {
            return true;
        }

        if (context.SemanticModel.GetDeclaredSymbol(function, context.CancellationToken) is not IMethodSymbol { ReturnsVoid: false }
            || ContainsLoop(function)
            || ContainsSwitch(function)
            || CountStatements(function) > MaxHotPathStatements)
        {
            return false;
        }

        foreach (var node in function.DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax
                                                                       and not LocalFunctionStatementSyntax))
        {
            if (node is ReturnStatementSyntax { Expression: not null } returnStatement
                && returnStatement.SpanStart < throwStatement.SpanStart)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsLoop(SyntaxNode function)
    {
        foreach (var node in function.DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax
                                                                       and not LocalFunctionStatementSyntax))
        {
            if (node is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsSwitch(SyntaxNode function)
    {
        foreach (var node in function.DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax
                                                                       and not LocalFunctionStatementSyntax))
        {
            if (node is SwitchStatementSyntax or SwitchExpressionSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountStatements(SyntaxNode function)
    {
        var count = 0;
        foreach (var node in function.DescendantNodes(static node => node is not AnonymousFunctionExpressionSyntax
                                                                       and not LocalFunctionStatementSyntax))
        {
            if (node is StatementSyntax)
            {
                count++;
            }
        }

        return count;
    }

    private static bool HasAggressiveInlining(
        SyntaxNode function,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? methodImplType)
    {
        if (methodImplType is null
            || context.SemanticModel.GetDeclaredSymbol(function, context.CancellationToken) is not IMethodSymbol method)
        {
            return false;
        }

        foreach (var attribute in method.GetAttributes())
        {
            if (IsAggressiveInliningAttribute(attribute, methodImplType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAggressiveInliningAttribute(AttributeData attribute, INamedTypeSymbol methodImplType)
    {
        return attribute.AttributeClass is { } attributeClass
               && SymbolEqualityComparer.Default.Equals(attributeClass, methodImplType)
               && attribute.ConstructorArguments.Length is 1
               && TryGetFlags(attribute.ConstructorArguments[0].Value, out var flags)
               && (flags & AggressiveInliningFlag) is AggressiveInliningFlag;
    }

    private static bool TryGetFlags(object? value, out int flags)
    {
        if (value is int intValue)
        {
            flags = intValue;
            return true;
        }

        if (value is short shortValue)
        {
            flags = shortValue;
            return true;
        }

        flags = 0;
        return false;
    }

    internal static bool IsInterpolatedExceptionThrow(
        ThrowStatementSyntax throwStatement,
        SemanticModel semanticModel,
        INamedTypeSymbol? exceptionType,
        CancellationToken cancellationToken)
    {
        if (exceptionType is null
            || throwStatement.Expression is not BaseObjectCreationExpressionSyntax creation
            || creation.ArgumentList is null
            || semanticModel.GetTypeInfo(creation, cancellationToken).Type is not { } thrownType
            || !TypeSymbols.DerivesFrom(thrownType, exceptionType))
        {
            return false;
        }

        foreach (var argument in creation.ArgumentList.Arguments)
        {
            foreach (var node in argument.Expression.DescendantNodesAndSelf())
            {
                if (node is InterpolatedStringExpressionSyntax)
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static SyntaxNode? FindEnclosingFunction(SyntaxNode node)
    {
        return node.Ancestors().FirstOrDefault(static ancestor =>
            ancestor is BaseMethodDeclarationSyntax
                or AccessorDeclarationSyntax
                or LocalFunctionStatementSyntax);
    }

    private static bool HasNestedFunctionBoundary(SyntaxNode node, SyntaxNode function)
    {
        for (var current = node.Parent; current is not null && current != function; current = current.Parent)
        {
            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInExceptionHandler(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is CatchClauseSyntax or FinallyClauseSyntax)
            {
                return true;
            }

            if (current is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return false;
            }
        }

        return false;
    }
}
