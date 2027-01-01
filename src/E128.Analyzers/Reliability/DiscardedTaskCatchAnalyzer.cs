using System;
using System.Collections.Concurrent;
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
///     E128483: Flags a discard assignment that drops a task when the called source method has
///     catch clauses that are all filtered or typed, so an exception outside them faults an
///     unobserved task.
/// </summary>
/// <remarks>
///     The rule follows a method that only returns another call's task. It stays silent on a callee
///     with a catch-all clause, a callee with no catch clause, a metadata callee, a method whose catch
///     clauses sit inside a lambda or local function, and a task that is stored, returned, passed, or
///     awaited. E128350 and E128318 own the expression statement form. No code fix applies, because
///     the caller chooses whether to observe the task or catch every exception in the callee.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DiscardedTaskCatchAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128483";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Discarded task callee catches only specific exceptions",
        "The discarded task can fault unobserved because the callee catches only specific exceptions. Observe the task or catch every exception in the callee.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A discard assignment drops the task that the call returns. The callee catches some " +
        "exceptions, so an exception outside its catch clauses faults an unobserved task. Observe " +
        "the task, or add a catch clause for System.Exception without a filter in the callee.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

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
            var state = new AnalysisState(MetadataTypes.Find(start.Compilation, "System.Exception"));
            start.RegisterSyntaxNodeAction(state.CollectMethod, SyntaxKind.MethodDeclaration);
            start.RegisterSyntaxNodeAction(state.CollectDiscard, SyntaxKind.SimpleAssignmentExpression);
            start.RegisterCompilationEndAction(state.Report);
        });
    }

    private sealed class AnalysisState
    {
        private readonly ImmutableArray<INamedTypeSymbol> _exceptionTypes;

        private readonly ConcurrentDictionary<ISymbol, MethodFacts> _facts =
            new(SymbolEqualityComparer.Default);

        private readonly ConcurrentBag<(Location Location, IMethodSymbol Method)> _pending = [];

        internal AnalysisState(ImmutableArray<INamedTypeSymbol> exceptionTypes)
        {
            _exceptionTypes = exceptionTypes;
        }

        internal void CollectMethod(SyntaxNodeAnalysisContext context)
        {
            var declaration = (MethodDeclarationSyntax)context.Node;
            if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not IMethodSymbol method)
            {
                return;
            }

            _facts[method.OriginalDefinition] = BuildFacts(declaration, context.SemanticModel, context.CancellationToken);
        }

        internal void CollectDiscard(SyntaxNodeAnalysisContext context)
        {
            var assignment = (AssignmentExpressionSyntax)context.Node;
            if (assignment.Left is not IdentifierNameSyntax { Identifier.ValueText: "_" }
                || context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol
                    is ILocalSymbol or IFieldSymbol or IParameterSymbol or IPropertySymbol)
            {
                return;
            }

            var right = ExpressionUnwrapper.Parentheses(assignment.Right);
            if (right is not InvocationExpressionSyntax invocation
                || !TaskTypes.IsTaskOrValueTask(context.SemanticModel.GetTypeInfo(invocation, context.CancellationToken).Type)
                || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
            {
                return;
            }

            _pending.Add((invocation.GetLocation(), method.OriginalDefinition));
        }

        internal void Report(CompilationAnalysisContext context)
        {
            foreach (var (location, method) in _pending)
            {
                if (CatchesOnlySpecificExceptions(method))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Rule, location));
                }
            }
        }

        private bool CatchesOnlySpecificExceptions(IMethodSymbol method)
        {
            var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            ISymbol? current = method;
            while (current is not null && visited.Add(current))
            {
                if (!_facts.TryGetValue(current, out var facts))
                {
                    return false;
                }

                if (facts.HasCatchAll)
                {
                    return false;
                }

                if (facts.HasCatch)
                {
                    return true;
                }

                current = facts.Forwarded;
            }

            return false;
        }

        private MethodFacts BuildFacts(
            MethodDeclarationSyntax declaration,
            SemanticModel semanticModel,
            CancellationToken cancellationToken)
        {
            var hasCatch = false;
            var hasCatchAll = false;
            foreach (var catchClause in OwnCatchClauses(declaration))
            {
                hasCatch = true;
                if (IsCatchAll(catchClause, semanticModel, cancellationToken))
                {
                    hasCatchAll = true;
                }
            }

            var forwarded = hasCatch
                ? null
                : GetForwardedMethod(declaration, semanticModel, cancellationToken);
            return new MethodFacts(hasCatch, hasCatchAll, forwarded?.OriginalDefinition);
        }

        private bool IsCatchAll(
            CatchClauseSyntax catchClause,
            SemanticModel semanticModel,
            CancellationToken cancellationToken)
        {
            if (catchClause.Filter is not null)
            {
                return false;
            }

            if (catchClause.Declaration is null)
            {
                return true;
            }

            var type = semanticModel.GetTypeInfo(catchClause.Declaration.Type, cancellationToken).Type;
            return MetadataTypes.Contains(_exceptionTypes, type)
                   || type is { SpecialType: SpecialType.System_Object };
        }

        private static IEnumerable<CatchClauseSyntax> OwnCatchClauses(MethodDeclarationSyntax declaration)
        {
            var body = (SyntaxNode?)declaration.Body ?? declaration.ExpressionBody;
            return body is null
                ? []
                : SyntaxBoundary.DescendantsOutsideNestedFunctions(body)
                    .OfType<TryStatementSyntax>()
                    .SelectMany(static tryStatement => tryStatement.Catches);
        }

        private static IMethodSymbol? GetForwardedMethod(
            MethodDeclarationSyntax declaration,
            SemanticModel semanticModel,
            CancellationToken cancellationToken)
        {
            var expression = declaration.ExpressionBody?.Expression;
            if (expression is null
                && declaration.Body is { Statements.Count: 1 } body
                && body.Statements[0] is ReturnStatementSyntax { Expression: { } returned })
            {
                expression = returned;
            }

            if (expression is null
                || ExpressionUnwrapper.Parentheses(expression) is not InvocationExpressionSyntax invocation)
            {
                return null;
            }

            return semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol as IMethodSymbol;
        }
    }

    private sealed class MethodFacts
    {
        internal MethodFacts(bool hasCatch, bool hasCatchAll, IMethodSymbol? forwarded)
        {
            HasCatch = hasCatch;
            HasCatchAll = hasCatchAll;
            Forwarded = forwarded;
        }

        internal bool HasCatch { get; }

        internal bool HasCatchAll { get; }

        internal IMethodSymbol? Forwarded { get; }
    }
}
