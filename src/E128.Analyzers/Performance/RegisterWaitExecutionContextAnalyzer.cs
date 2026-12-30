using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128470: Reports <c lang="csharp">ThreadPool.RegisterWaitForSingleObject</c> outside a static field
///     initializer. The registration captures the caller <c lang="csharp">ExecutionContext</c> and keeps
///     it, with every <c lang="csharp">AsyncLocal</c> value and the request graph it holds, alive for the
///     whole wait. <c lang="csharp">UnsafeRegisterWaitForSingleObject</c> takes the same arguments and
///     skips the capture.
/// </summary>
/// <remarks>
///     Info severity and no code fix: the unsafe variant stops the callback from seeing culture,
///     principal, activity, and <c lang="csharp">AsyncLocal</c> state, so the rename changes behavior
///     that the analyzer cannot prove unused. A static field initializer runs once with no request
///     context, so it stays silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RegisterWaitExecutionContextAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128470";

    private const string ThreadPoolMetadataName = "System.Threading.ThreadPool";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "RegisterWaitForSingleObject captures the ExecutionContext",
        "'ThreadPool.RegisterWaitForSingleObject' keeps the caller ExecutionContext alive for the whole wait: use 'UnsafeRegisterWaitForSingleObject' when the callback reads no ambient state",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "RegisterWaitForSingleObject flows the caller ExecutionContext into the callback and holds it until the " +
        "registration ends, which pins AsyncLocal values and the objects they reference. " +
        "UnsafeRegisterWaitForSingleObject has the same signature without the capture. Switch only when the " +
        "callback does not read culture, principal, activity, or AsyncLocal state.");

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
            if (!MetadataTypes.HasMethod(start.Compilation, ThreadPoolMetadataName, "UnsafeRegisterWaitForSingleObject"))
            {
                return;
            }

            MetadataTypes.RegisterForType(start, ThreadPoolMetadataName, Analyze, SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, INamedTypeSymbol threadPool)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!string.Equals(InvocationNames.GetName(invocation), "RegisterWaitForSingleObject", StringComparison.Ordinal)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, threadPool)
            || IsInsideStaticFieldInitializer(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsInsideStaticFieldInitializer(SyntaxNode node)
    {
        return node.FirstAncestorOrSelf<FieldDeclarationSyntax>() is { } field
               && field.Modifiers.Any(SyntaxKind.StaticKeyword);
    }
}
