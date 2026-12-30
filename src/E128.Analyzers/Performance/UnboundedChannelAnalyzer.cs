using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128216: Reports a producer-consumer queue with no capacity bound: a
///     <c lang="csharp">Channel.CreateUnbounded</c> call, or a <c lang="csharp">BlockingCollection</c>
///     constructor that sets no <c lang="csharp">boundedCapacity</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnboundedChannelAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128216";

    private const string ChannelMetadataName = "System.Threading.Channels.Channel";
    private const string BlockingCollectionMetadataName = "System.Collections.Concurrent.BlockingCollection`1";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Unbounded channel can grow without limit",
        "'{0}' has no capacity bound: use '{1}' when producers can outrun consumers",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static startContext =>
        {
            MetadataTypes.RegisterForType(
                startContext,
                ChannelMetadataName,
                AnalyzeInvocation,
                SyntaxKind.InvocationExpression);
            MetadataTypes.RegisterForType(
                startContext,
                BlockingCollectionMetadataName,
                AnalyzeObjectCreation,
                SyntaxKind.ObjectCreationExpression,
                SyntaxKind.ImplicitObjectCreationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol channel)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !IsUnboundedFactory(access.Name.Identifier.ValueText))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, channel))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            "Channel." + method.Name,
            "Channel.CreateBounded"));
    }

    private static void AnalyzeObjectCreation(SyntaxNodeAnalysisContext context, INamedTypeSymbol blockingCollection)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol
                is not IMethodSymbol { MethodKind: MethodKind.Constructor } constructor
            || !SymbolEqualityComparer.Default.Equals(constructor.ContainingType.OriginalDefinition, blockingCollection)
            || !IsUnboundedConstructor(constructor))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            creation.GetLocation(),
            "BlockingCollection<T>",
            "the boundedCapacity constructor"));
    }

    private static bool IsUnboundedConstructor(IMethodSymbol constructor)
    {
        return constructor.Parameters.Length is 0
               || (constructor.Parameters.Length is 1
                   && constructor.Parameters[0].Type.SpecialType is not SpecialType.System_Int32);
    }

    private static bool IsUnboundedFactory(string methodName)
    {
        return string.Equals(methodName, "CreateUnbounded", StringComparison.Ordinal)
               || string.Equals(methodName, "CreateUnboundedPrioritized", StringComparison.Ordinal);
    }
}
