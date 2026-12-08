using System;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128306: Flags a <c lang="csharp">Lazy&lt;Task&gt;</c> creation and a blocking
///     <c lang="csharp">JoinableTaskFactory.Run</c> call inside a <c lang="csharp">Lazy&lt;T&gt;</c> value factory.
///     Equivalent to Microsoft.VisualStudio.Threading.Analyzers VSTHRD011.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LazyOfTaskInsteadOfAsyncLazyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128306";

    private const string LazyTypeName = "System.Lazy`1";

    private const string TaskTypeName = "System.Threading.Tasks.Task";

    private const string AsyncLazyTypeName = "Microsoft.VisualStudio.Threading.AsyncLazy`1";

    private const string JoinableTaskFactoryTypeName = "Microsoft.VisualStudio.Threading.JoinableTaskFactory";

    private const string RunMethodName = "Run";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Lazy value factory uses the first caller context",
        "Lazy<T> runs its value factory once, in the context of the first caller. Use AsyncLazy<T> so each caller awaits the value.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Lazy<T> runs the value factory once and inherits the context of the first caller. A factory that needs the main thread can deadlock a later caller that blocks it. A Lazy<Task<T>> shares one task across callers with different contexts. A blocking JoinableTaskFactory.Run call lets only the first caller help the main thread switch. Use AsyncLazy<T> with an async factory. Equivalent to VSTHRD011. The rule needs a Microsoft.VisualStudio.Threading reference.");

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
        if (XunitTestHelper.IsTestCompilation(context.Compilation, context.CancellationToken))
        {
            return;
        }

        var lazy = context.Compilation.GetTypeByMetadataName(LazyTypeName);
        if (lazy is null)
        {
            return;
        }

        var task = context.Compilation.GetTypeByMetadataName(TaskTypeName);
        var asyncLazy = context.Compilation.GetTypeByMetadataName(AsyncLazyTypeName);
        if (task is not null && asyncLazy is not null)
        {
            RegisterCreation(context, nodeContext => AnalyzeLazyOfTask(nodeContext, lazy, task));
        }

        var joinableTaskFactory = context.Compilation.GetTypeByMetadataName(JoinableTaskFactoryTypeName);
        if (joinableTaskFactory is not null)
        {
            RegisterCreation(context, nodeContext => AnalyzeValueFactory(nodeContext, lazy, joinableTaskFactory));
        }
    }

    private static void RegisterCreation(
        CompilationStartAnalysisContext context,
        Action<SyntaxNodeAnalysisContext> analyze)
    {
        context.RegisterSyntaxNodeAction(analyze, SyntaxKind.ObjectCreationExpression);
        context.RegisterSyntaxNodeAction(analyze, SyntaxKind.ImplicitObjectCreationExpression);
    }

    private static void AnalyzeLazyOfTask(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol lazy,
        INamedTypeSymbol task)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        if (!IsLazyCreation(creation, lazy, context, out var lazyType)
            || !TypeSymbols.DerivesFrom(lazyType.TypeArguments[0], task))
        {
            return;
        }

        var location = creation is ObjectCreationExpressionSyntax explicitCreation
            ? explicitCreation.Type.GetLocation()
            : creation.NewKeyword.GetLocation();

        context.ReportDiagnostic(Diagnostic.Create(Rule, location));
    }

    private static void AnalyzeValueFactory(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol lazy,
        INamedTypeSymbol joinableTaskFactory)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        if (creation.ArgumentList is not { } arguments
            || !IsLazyCreation(creation, lazy, context, out _))
        {
            return;
        }

        foreach (var argument in arguments.Arguments)
        {
            if (ExpressionUnwrapper.Parentheses(argument.Expression) is AnonymousFunctionExpressionSyntax factory)
            {
                ReportBlockingRuns(context, factory, joinableTaskFactory);
            }
        }
    }

    private static bool IsLazyCreation(
        BaseObjectCreationExpressionSyntax creation,
        INamedTypeSymbol lazy,
        SyntaxNodeAnalysisContext context,
        out INamedTypeSymbol lazyType)
    {
        if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type
                is INamedTypeSymbol { TypeArguments.Length: 1 } type
            && TypeSymbols.MatchesOriginalDefinition(type, lazy))
        {
            lazyType = type;
            return true;
        }

        lazyType = lazy;
        return false;
    }

    private static void ReportBlockingRuns(
        SyntaxNodeAnalysisContext context,
        AnonymousFunctionExpressionSyntax factory,
        INamedTypeSymbol joinableTaskFactory)
    {
        if (factory.Body is null)
        {
            return;
        }

        foreach (var node in factory.Body.DescendantNodesAndSelf(IsNotNestedFunction))
        {
            if (node is InvocationExpressionSyntax invocation
                && context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                    is IMethodSymbol method
                && string.Equals(method.Name, RunMethodName, StringComparison.Ordinal)
                && TypeSymbols.Matches(method.ContainingType, joinableTaskFactory))
            {
                var name = invocation.Expression is MemberAccessExpressionSyntax access
                    ? (SyntaxNode)access.Name
                    : invocation.Expression;

                context.ReportDiagnostic(Diagnostic.Create(Rule, name.GetLocation()));
            }
        }
    }

    private static bool IsNotNestedFunction(SyntaxNode node)
    {
        return node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }
}
