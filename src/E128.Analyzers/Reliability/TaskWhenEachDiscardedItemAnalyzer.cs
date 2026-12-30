using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128464: Reports an <c lang="csharp">await foreach</c> over <c lang="csharp">Task.WhenEach</c> whose
///     iteration variable is never read. The enumeration yields a faulted or canceled task without
///     throwing, so a loop that skips the variable never observes the failure.
/// </summary>
/// <remarks>
///     The rule needs a direct <c lang="csharp">Task.WhenEach</c> call as the loop source. It stays silent
///     when the input tasks can be observed somewhere else: a field, a property, a parameter, or a local
///     that the method reads outside the <c lang="csharp">WhenEach</c> call. No code fix: awaiting the
///     variable changes where the method stops when a task fails.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TaskWhenEachDiscardedItemAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128464";

    private const string TaskMetadataName = "System.Threading.Tasks.Task";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Task.WhenEach item is never observed",
        "The loop never reads the completed task from 'Task.WhenEach', so a faulted or canceled task goes unobserved: await the item or read its result",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Task.WhenEach yields each task as it completes and does not throw when a task faults. " +
        "A loop that skips the iteration variable drops the exception. Await the variable, or observe " +
        "the input tasks elsewhere in the method.");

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
            var taskTypes = MetadataTypes.Find(start.Compilation, TaskMetadataName);
            if (taskTypes.IsEmpty || !MetadataTypes.HasMethod(start.Compilation, TaskMetadataName, "WhenEach"))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, taskTypes),
                SyntaxKind.ForEachStatement);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> taskTypes)
    {
        var loop = (ForEachStatementSyntax)context.Node;
        if (!loop.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)
            || loop.Expression is not InvocationExpressionSyntax call
            || context.SemanticModel.GetSymbolInfo(call, context.CancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, "WhenEach", StringComparison.Ordinal)
            || !MetadataTypes.Contains(taskTypes, method.ContainingType))
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(loop, context.CancellationToken) is not { } local
            || IsRead(context.SemanticModel, loop.Statement, local, context.CancellationToken))
        {
            return;
        }

        if (InputsMayBeObserved(context.SemanticModel, loop, call, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, loop.Identifier.GetLocation()));
    }

    private static bool IsRead(SemanticModel model, SyntaxNode scope, ISymbol local, CancellationToken cancellationToken)
    {
        return scope.DescendantNodes().OfType<IdentifierNameSyntax>().Any(identifier =>
            string.Equals(identifier.Identifier.ValueText, local.Name, StringComparison.Ordinal)
            && SymbolEqualityComparer.Default.Equals(
                model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                local));
    }

    private static bool InputsMayBeObserved(
        SemanticModel model,
        ForEachStatementSyntax loop,
        InvocationExpressionSyntax call,
        CancellationToken cancellationToken)
    {
        var scope = (SyntaxNode?)loop.FirstAncestorOrSelf<MemberDeclarationSyntax>() ?? loop;
        foreach (var identifier in call.ArgumentList.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            var symbol = model.GetSymbolInfo(identifier, cancellationToken).Symbol;
            if (ContainsInputTask(GetValueType(symbol))
                && (symbol is not ILocalSymbol taskLocal
                    || IsReadOutside(model, scope, call.ArgumentList, taskLocal, cancellationToken)))
            {
                return true;
            }
        }

        return false;
    }

    private static ITypeSymbol? GetValueType(ISymbol? symbol)
    {
        return symbol switch
        {
            ILocalSymbol local => local.Type,
            IParameterSymbol parameter => parameter.Type,
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null
        };
    }

    private static bool IsReadOutside(
        SemanticModel model,
        SyntaxNode scope,
        SyntaxNode excluded,
        ISymbol local,
        CancellationToken cancellationToken)
    {
        return scope.DescendantNodes().OfType<IdentifierNameSyntax>().Any(identifier =>
            !excluded.Span.Contains(identifier.Span)
            && string.Equals(identifier.Identifier.ValueText, local.Name, StringComparison.Ordinal)
            && SymbolEqualityComparer.Default.Equals(
                model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                local));
    }

    private static bool ContainsInputTask(ITypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        var pending = new Stack<ITypeSymbol>();
        pending.Push(type);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is IArrayTypeSymbol array)
            {
                pending.Push(array.ElementType);
            }

            if (current is not INamedTypeSymbol named)
            {
                continue;
            }

            if (TaskTypes.IsTaskOrTaskOfT(named))
            {
                return true;
            }

            foreach (var argument in named.TypeArguments)
            {
                pending.Push(argument);
            }
        }

        return false;
    }
}
