using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128310: Flags an async lambda or async anonymous method whose target delegate returns void.
///     The compiler then builds an async void method, so an exception escapes the caller.
///     Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD101.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncLambdaVoidDelegateAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128310";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Async lambda converts to a void delegate",
        "The async lambda converts to a delegate that returns void, so the compiler builds an async void method. Use a delegate that returns Task, or make the body synchronous.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "The same async syntax builds a Task-returning delegate or an async void delegate, depending on the delegate " +
        "type that the context expects. An async void delegate cannot be awaited, and an exception that it throws " +
        "escapes to the synchronization context and can end the process.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeAnonymousFunction,
            SyntaxKind.SimpleLambdaExpression,
            SyntaxKind.ParenthesizedLambdaExpression,
            SyntaxKind.AnonymousMethodExpression);
    }

    private static void AnalyzeAnonymousFunction(SyntaxNodeAnalysisContext context)
    {
        var anonymous = (AnonymousFunctionExpressionSyntax)context.Node;
        if (!AnonymousFunctions.HasAsyncModifier(anonymous))
        {
            return;
        }

        if (context.SemanticModel.GetTypeInfo(anonymous, context.CancellationToken).ConvertedType
                is not INamedTypeSymbol { TypeKind: TypeKind.Delegate } delegateType
            || delegateType.DelegateInvokeMethod is not { ReturnsVoid: true })
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, anonymous.GetLocation()));
    }
}
