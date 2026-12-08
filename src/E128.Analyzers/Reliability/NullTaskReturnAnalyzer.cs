using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128321: Flags a <c lang="csharp">return</c> of a constant <see langword="null" /> from a
///     non-async method, local function, or lambda that returns <c lang="csharp">Task</c> or
///     <c lang="csharp">Task&lt;T&gt;</c>. E128-owned equivalent of VSTHRD114 from
///     Microsoft.VisualStudio.Threading.Analyzers 18.12.1.
/// </summary>
/// <remarks>
///     The rule reads each branch of a conditional and each arm of a switch expression. It skips
///     a return type that carries the nullable annotation, and it skips a variable that holds
///     null. The compiler warning CS8603 covers only a nullable-enabled context, so this rule
///     also covers oblivious code.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullTaskReturnAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128321";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid returning null from a Task-returning method",
        "This member returns null instead of a '{0}'. A caller that awaits the result throws NullReferenceException.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Return Task.CompletedTask or Task.FromResult instead of null. A non-async member that returns a null task fails when the caller awaits it.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeReturn, OperationKind.Return);
    }

    private static void AnalyzeReturn(OperationAnalysisContext context)
    {
        var returnOperation = (IReturnOperation)context.Operation;
        if (returnOperation.ReturnedValue is not { } returned
            || FindFunction(returnOperation, context.ContainingSymbol) is not { IsAsync: false, ReturnsByRef: false } function
            || function.ReturnType is not INamedTypeSymbol { NullableAnnotation: not NullableAnnotation.Annotated } returnType
            || !(TaskTypes.IsNonGenericTask(returnType) || TaskTypes.IsGenericTask(returnType)))
        {
            return;
        }

        var nullBranches = new List<IOperation>();
        CollectNullBranches(returned, nullBranches);
        foreach (var branch in nullBranches)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                branch.Syntax.GetLocation(),
                returnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }

    private static IMethodSymbol? FindFunction(IOperation operation, ISymbol containingSymbol)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            var function = current switch
            {
                IAnonymousFunctionOperation anonymous => anonymous.Symbol,
                ILocalFunctionOperation local => local.Symbol,
                _ => null,
            };
            if (function is not null)
            {
                return function;
            }
        }

        return containingSymbol as IMethodSymbol;
    }

    private static void CollectNullBranches(IOperation operation, List<IOperation> sink)
    {
        var current = operation;
        while (current is IConversionOperation { IsImplicit: true } conversion)
        {
            current = conversion.Operand;
        }

        if (current is IConditionalOperation conditional)
        {
            CollectNullBranches(conditional.WhenTrue, sink);
            if (conditional.WhenFalse is { } whenFalse)
            {
                CollectNullBranches(whenFalse, sink);
            }

            return;
        }

        if (current is ISwitchExpressionOperation switchExpression)
        {
            foreach (var arm in switchExpression.Arms)
            {
                CollectNullBranches(arm.Value, sink);
            }

            return;
        }

        if (!current.ConstantValue.HasValue || current.ConstantValue.Value is not null)
        {
            return;
        }

        sink.Add(current);
    }
}
