using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConcurrentDictionaryGetOrAddClosureAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128408";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "GetOrAdd factory lambda captures a per-call argument",
        "The GetOrAdd factory lambda captures a per-call argument and allocates a closure — use the GetOrAdd<TArg> overload with a static lambda",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A factory lambda that captures a local or parameter allocates a closure and a delegate on each call. " +
        "The GetOrAdd<TArg> overload passes the argument to a static lambda without those allocations.");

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
            var dictionaryType = start.Compilation.GetTypeByMetadataName(
                GetOrAddFactoryCapture.DictionaryMetadataName);
            var func2Type = start.Compilation.GetTypeByMetadataName(GetOrAddFactoryCapture.Func2MetadataName);
            var func3Type = start.Compilation.GetTypeByMetadataName(GetOrAddFactoryCapture.Func3MetadataName);
            if (dictionaryType is null
                || func2Type is null
                || func3Type is null
                || !GetOrAddFactoryCapture.HasStateOverload(dictionaryType, func3Type))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, dictionaryType, func2Type),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol dictionaryType,
        INamedTypeSymbol func2Type)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!GetOrAddFactoryCapture.TryMatch(
                invocation,
                context.SemanticModel,
                dictionaryType,
                func2Type,
                context.CancellationToken,
                out _,
                out var factory)
            || factory is null
            || GetOrAddFactoryCapture.GetCapturedReferences(
                    factory,
                    context.SemanticModel,
                    context.CancellationToken)
                .IsEmpty)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }
}
