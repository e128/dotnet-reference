using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AssemblyGetTypesWithoutHandlerAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128397";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Assembly.GetTypes without a ReflectionTypeLoadException handler",
        "Assembly.GetTypes throws ReflectionTypeLoadException when one type fails to load, and this call has no handler; catch it and read its Types property",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Assembly.GetTypes throws ReflectionTypeLoadException when the loader cannot load one of the types, for " +
        "example when an optional dependency is missing. The exception carries the types that did load in its Types " +
        "property and the reasons in LoaderExceptions. A caller that scans an assembly that the application does not " +
        "control fails as a whole at startup instead of skipping the broken type. Catch the exception and read its " +
        "Types property.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["GetTypes"], start.CancellationToken))
            {
                return;
            }

            var assembly = FrameworkTypes.ResolveUnique(start.Compilation, "System.Reflection.Assembly");
            var loadException = FrameworkTypes.ResolveUnique(start.Compilation, "System.Reflection.ReflectionTypeLoadException");
            if (assembly is null || loadException is null)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, assembly, loadException),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        INamedTypeSymbol assembly,
        INamedTypeSymbol loadException)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var target = invocation.TargetMethod;
        var semanticModel = context.Operation.SemanticModel;
        if (semanticModel is null
            || !string.Equals(target.Name, "GetTypes", StringComparison.Ordinal)
            || target.Parameters.Length is not 0
            || !TypeHierarchy.DerivesFrom(target.ContainingType, assembly)
            || IsGuarded(invocation.Syntax, semanticModel, loadException, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            InvokedCall.GetLocation((InvocationExpressionSyntax)invocation.Syntax)));
    }

    private static bool IsGuarded(
        SyntaxNode call,
        SemanticModel model,
        INamedTypeSymbol loadException,
        CancellationToken cancellationToken)
    {
        var child = call;
        for (var node = call.Parent; node is not null; child = node, node = node.Parent)
        {
            if (node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or MemberDeclarationSyntax or AccessorDeclarationSyntax)
            {
                return false;
            }

            if (node is TryStatementSyntax tryStatement
                && ReferenceEquals(child, tryStatement.Block)
                && HasCoveringCatch(tryStatement, model, loadException, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasCoveringCatch(
        TryStatementSyntax tryStatement,
        SemanticModel model,
        INamedTypeSymbol loadException,
        CancellationToken cancellationToken)
    {
        foreach (var clause in tryStatement.Catches)
        {
            if (CoversLoadException(clause, model, loadException, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CoversLoadException(
        CatchClauseSyntax clause,
        SemanticModel model,
        INamedTypeSymbol loadException,
        CancellationToken cancellationToken)
    {
        if (clause.Filter is not null || EndsInBareThrow(clause))
        {
            return false;
        }

        if (clause.Declaration is null)
        {
            return true;
        }

        var type = model.GetTypeInfo(clause.Declaration.Type, cancellationToken).Type;
        if (SymbolEqualityComparer.Default.Equals(type, loadException))
        {
            return true;
        }

        return type is not null
               && TypeHierarchy.DerivesFrom(loadException, type as INamedTypeSymbol);
    }

    private static bool EndsInBareThrow(CatchClauseSyntax clause)
    {
        return clause.Block.Statements.LastOrDefault() is ThrowStatementSyntax { Expression: null };
    }
}
