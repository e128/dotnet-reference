using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128468: Reports an instance field write that follows <c lang="csharp">SetResult</c> or
///     <c lang="csharp">SetException</c> on a <c lang="csharp">ManualResetValueTaskSourceCore</c> field
///     in the same statement list. The awaiting continuation can run inline inside the completion
///     call, so it can reuse the source before the write lands and a reuse flag set afterward races.
/// </summary>
/// <remarks>
///     The core must be an instance field of the containing type. The rule reads the statements after
///     the completion call in the same block and skips lambdas, local functions, static fields, the
///     core field itself, and writes that happen before completion. No code fix: reset and return
///     sequencing belongs in <c lang="csharp">GetResult</c> and a finally block.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValueTaskSourceWriteAfterCompletionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128468";

    private const string CoreMetadataName = "System.Threading.Tasks.Sources.ManualResetValueTaskSourceCore`1";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Field is written after the value task source completes",
        "Field '{0}' is written after '{1}', but the continuation can run inline before this write: update state before completing the source",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "SetResult and SetException can run the awaiting continuation on the calling thread before they return. " +
        "A field written afterward can be read, or the source reused, before the write lands. Write the field " +
        "before the completion call, or in GetResult.");

    private static readonly ImmutableHashSet<string> CompletionNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "SetException",
        "SetResult");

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
            var coreTypes = MetadataTypes.Find(start.Compilation, CoreMetadataName);
            if (coreTypes.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, coreTypes),
                SyntaxKind.ExpressionStatement);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> coreTypes)
    {
        var statement = (ExpressionStatementSyntax)context.Node;
        if (statement.Parent is not BlockSyntax block || CompletionAccess(statement) is not { } access)
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(statement.Expression, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !MetadataTypes.ContainsOriginalDefinition(coreTypes, method.ContainingType)
            || CurrentInstanceField(context, access.Expression) is not { IsReadOnly: false } core)
        {
            return;
        }

        var statementIndex = block.Statements.IndexOf(statement);
        foreach (var later in block.Statements.Skip(statementIndex + 1))
        {
            foreach (var node in SyntaxBoundary.DescendantsOutsideNestedFunctions(later, includeSelf: true))
            {
                if (WriteTarget(node) is { } target
                    && OtherInstanceField(context, target, core) is { } field)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rule,
                        target.GetLocation(),
                        field.Name,
                        method.Name));
                }
            }
        }
    }

    private static MemberAccessExpressionSyntax? CompletionAccess(ExpressionStatementSyntax statement)
    {
        return statement.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
               && CompletionNames.Contains(access.Name.Identifier.ValueText)
            ? access
            : null;
    }

    private static IFieldSymbol? OtherInstanceField(
        SyntaxNodeAnalysisContext context,
        ExpressionSyntax target,
        IFieldSymbol core)
    {
        return CurrentInstanceField(context, target) is { } field
               && SymbolEqualityComparer.Default.Equals(field.ContainingType, core.ContainingType)
               && !SymbolEqualityComparer.Default.Equals(field, core)
            ? field
            : null;
    }

    private static IFieldSymbol? CurrentInstanceField(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
    {
        return context.SemanticModel.GetOperation(expression, context.CancellationToken)
                   is IFieldReferenceOperation { Instance: { } instance } reference
               && DisposalSymbols.IsThis(instance)
            ? reference.Field
            : null;
    }

    private static ExpressionSyntax? WriteTarget(SyntaxNode node)
    {
        return node switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left,
            PrefixUnaryExpressionSyntax prefix when prefix.Kind() is SyntaxKind.PreIncrementExpression
                or SyntaxKind.PreDecrementExpression => prefix.Operand,
            PostfixUnaryExpressionSyntax postfix when postfix.Kind() is SyntaxKind.PostIncrementExpression
                or SyntaxKind.PostDecrementExpression => postfix.Operand,
            _ => null
        };
    }
}
