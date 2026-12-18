using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128135: A loop reduces the elements of a float or double sequence one at a time.
///     <c lang="csharp">TensorPrimitives</c> uses the vector path.
/// </summary>
/// <remarks>
///     The rule covers a sum loop, an average loop, and a min or max loop that keeps a neutral
///     initial value. A minimum or maximum loop whose accumulator starts at any other value keeps a
///     value that <c lang="csharp">TensorPrimitives</c> would replace, so the rule stays silent there.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class ManualSpanSumAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128135";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use TensorPrimitives instead of a reduction loop",
        "The loop reduces the elements one at a time. Use TensorPrimitives.{0}.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A TensorPrimitives reduction reads the span in vector-width blocks. The loop reduces one " +
        "element per iteration and carries a loop overhead on every step.");

    private static readonly ImmutableArray<SpanOperation> ReductionOperations =
    [
        SpanOperation.Sum,
        SpanOperation.Max,
        SpanOperation.Min,
        SpanOperation.Average
    ];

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
            var tensors = start.Compilation.GetTypeByMetadataName("System.Numerics.Tensors.TensorPrimitives");
            var readOnlySpan = start.Compilation.GetTypeByMetadataName("System.ReadOnlySpan`1");
            var span = start.Compilation.GetTypeByMetadataName("System.Span`1");

            if (tensors is null || readOnlySpan is null || span is null)
            {
                return;
            }

            var floatType = start.Compilation.GetSpecialType(SpecialType.System_Single);
            var doubleType = start.Compilation.GetSpecialType(SpecialType.System_Double);

            if (floatType.TypeKind is TypeKind.Error || doubleType.TypeKind is TypeKind.Error)
            {
                return;
            }

            var supported = CollectSupportedReductions(tensors, floatType, doubleType, readOnlySpan);

            if (supported.IsEmpty)
            {
                return;
            }

            var context2 = new SumContext(supported, readOnlySpan, span);

            start.RegisterSyntaxNodeAction(
                node => Analyze(node, context2),
                SyntaxKind.ForEachStatement);
        });
    }

    private static ImmutableArray<(ITypeSymbol Element, SpanOperation Operation)> CollectSupportedReductions(
        INamedTypeSymbol tensors,
        ITypeSymbol floatType,
        ITypeSymbol doubleType,
        INamedTypeSymbol readOnlySpan)
    {
        var supported = ImmutableArray.CreateBuilder<(ITypeSymbol Element, SpanOperation Operation)>();

        foreach (var element in new[] { floatType, doubleType })
        {
            foreach (var operation in ReductionOperations)
            {
                if (HasReduction(tensors, element, readOnlySpan, SpanOperationNames.TensorPrimitivesMember(operation)))
                {
                    supported.Add((element, operation));
                }
            }
        }

        return supported.ToImmutable();
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, SumContext sumContext)
    {
        if (context.Node is not ForEachStatementSyntax loop
            || !TryMatchLoop(loop, out var operation, out var accumulatorName))
        {
            return;
        }

        var model = context.SemanticModel;

        if (FindAccumulatorType(model, loop, accumulatorName, sumContext, context.CancellationToken) is not { } accumulatorType
            || !sumContext.Supports(accumulatorType, operation))
        {
            return;
        }

        if (operation is not SpanOperation.Sum
            && !HasNeutralInitializer(loop, accumulatorName, accumulatorType, operation, model, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(Rule, loop.GetLocation(), SpanOperationNames.TensorPrimitivesMember(operation)));
    }

    private static ITypeSymbol? FindAccumulatorType(
        SemanticModel model,
        ForEachStatementSyntax loop,
        string accumulatorName,
        SumContext sumContext,
        System.Threading.CancellationToken cancellationToken)
    {
        if (ManualBitCountAnalyzer.FindType(model, loop, accumulatorName, cancellationToken) is not { } accumulatorType)
        {
            return null;
        }

        if (accumulatorType.SpecialType is not (SpecialType.System_Single or SpecialType.System_Double))
        {
            return null;
        }

        return SpanElementType.GetElementType(
                model,
                loop.Expression,
                sumContext.Span,
                sumContext.ReadOnlySpan,
                cancellationToken) is { } elementType
               && SymbolEqualityComparer.Default.Equals(elementType, accumulatorType)
            ? accumulatorType
            : null;
    }

    /// <summary>
    ///     True when the accumulator starts at the value that the reduction leaves unchanged, so
    ///     the vector call computes the same result as the loop.
    /// </summary>
    private static bool HasNeutralInitializer(
        ForEachStatementSyntax loop,
        string accumulatorName,
        ITypeSymbol accumulatorType,
        SpanOperation operation,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        return FindAccumulatorDeclaration(loop, accumulatorName, model, cancellationToken) is { } declarator
               && IsNeutralValue(declarator, accumulatorType, operation, model, cancellationToken);
    }

    internal static VariableDeclaratorSyntax? FindAccumulatorDeclaration(
        ForEachStatementSyntax loop,
        string accumulatorName,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        if (loop.Parent is not BlockSyntax block)
        {
            return null;
        }

        var loopIndex = block.Statements.IndexOf(loop);

        for (var i = loopIndex - 1; i >= 0; i--)
        {
            if (block.Statements[i] is not LocalDeclarationStatementSyntax declaration
                || FindDeclarator(declaration, accumulatorName) is not { } declarator)
            {
                continue;
            }

            if (model.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol accumulator)
            {
                return null;
            }

            for (var j = i + 1; j < loopIndex; j++)
            {
                if (UsesLocal(block.Statements[j], accumulator, model, cancellationToken))
                {
                    return null;
                }
            }

            return declarator;
        }

        return null;
    }

    private static bool UsesLocal(
        StatementSyntax statement,
        ILocalSymbol accumulator,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        foreach (var identifier in statement.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    accumulator))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNeutralValue(
        VariableDeclaratorSyntax declarator,
        ITypeSymbol accumulatorType,
        SpanOperation operation,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        if (declarator.Initializer?.Value is not { } initializer)
        {
            return false;
        }

        if (operation is SpanOperation.Average)
        {
            return IsZeroNumber(initializer);
        }

        var expectedField = operation is SpanOperation.Max ? "MinValue" : "MaxValue";

        return model.GetSymbolInfo(initializer, cancellationToken).Symbol is IFieldSymbol field
               && string.Equals(field.Name, expectedField, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(field.ContainingType, accumulatorType);
    }

    private static VariableDeclaratorSyntax? FindDeclarator(
        LocalDeclarationStatementSyntax declaration,
        string name)
    {
        return declaration.Declaration.Variables
            .FirstOrDefault(variable => string.Equals(variable.Identifier.ValueText, name, StringComparison.Ordinal));
    }

    private static bool HasReduction(
        INamedTypeSymbol tensors,
        ITypeSymbol element,
        INamedTypeSymbol readOnlySpanDefinition,
        string name)
    {
        var readOnlySpan = readOnlySpanDefinition.Construct(element);

        return tensors.GetMembers(name)
            .OfType<IMethodSymbol>()
            .Where(static method => method.TypeParameters.Length <= 1)
            .Select(method => method.TypeParameters.Length is 1 ? method.Construct(element) : method)
            .Any(method => method.Parameters.Length is 1
                && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, readOnlySpan));
    }

    internal sealed class SumContext
    {
        private readonly ImmutableArray<(ITypeSymbol Element, SpanOperation Operation)> _supported;

        public SumContext(
            ImmutableArray<(ITypeSymbol Element, SpanOperation Operation)> supported,
            INamedTypeSymbol readOnlySpan,
            INamedTypeSymbol span)
        {
            _supported = supported;
            ReadOnlySpan = readOnlySpan;
            Span = span;
        }

        public INamedTypeSymbol ReadOnlySpan { get; }

        public INamedTypeSymbol Span { get; }

        internal bool Supports(ITypeSymbol element, SpanOperation operation)
        {
            foreach (var (candidate, candidateOperation) in _supported)
            {
                if (candidateOperation == operation
                    && SymbolEqualityComparer.Default.Equals(candidate, element))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
