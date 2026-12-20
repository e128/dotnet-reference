using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128255: An indexed loop computes an element-wise operation over spans one element at a
///     time. <c lang="csharp">TensorPrimitives</c> computes the block on the vector path.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class ManualSpanElementwiseAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128255";
    internal const string AddOperation = "Add";
    internal const string MultiplyOperation = "Multiply";
    internal const string ClampOperation = "Clamp";
    internal const string LeadingZeroCountOperation = "LeadingZeroCount";
    internal const string ConvertTruncatingOperation = "ConvertTruncating";
    internal const string DecrementOperation = "Decrement";
    internal const string IncrementOperation = "Increment";
    internal const string RemainderOperation = "Remainder";
    internal const string DivideOperation = "Divide";
    internal const string IsNaNOperation = "IsNaN";
    internal const string IsPow2Operation = "IsPow2";
    internal const string RoundOperation = "Round";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use TensorPrimitives instead of an element-wise loop",
        "The loop computes one element at a time. Use TensorPrimitives.{0}.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A TensorPrimitives element-wise call reads the spans in vector-width blocks. The loop " +
        "computes one element per iteration and carries the loop overhead on every step.");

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
            var elementwise = TryCreateContext(start.Compilation);
            if (elementwise is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                node => Analyze(node, elementwise),
                SyntaxKind.ForStatement);
        });
    }

    internal static ElementwiseContext? TryCreateContext(Compilation compilation)
    {
        var tensors = compilation.GetTypeByMetadataName("System.Numerics.Tensors.TensorPrimitives");
        var readOnlySpan = compilation.GetTypeByMetadataName("System.ReadOnlySpan`1");
        var span = compilation.GetTypeByMetadataName("System.Span`1");

        if (tensors is null || readOnlySpan is null || span is null)
        {
            return null;
        }

        return new ElementwiseContext(
            tensors,
            readOnlySpan,
            span,
            compilation.GetSpecialType(SpecialType.System_Boolean),
            compilation.GetTypeByMetadataName("System.MidpointRounding"));
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ElementwiseContext elementwise)
    {
        if (context.Node is not ForStatementSyntax forStatement
            || TryMatch(forStatement, context.SemanticModel, elementwise, context.CancellationToken) is not { } match)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, forStatement.GetLocation(), match.Operation));
    }

    internal sealed class ElementwiseContext
    {
        public ElementwiseContext(
            INamedTypeSymbol tensors,
            INamedTypeSymbol readOnlySpan,
            INamedTypeSymbol span,
            ITypeSymbol boolean,
            INamedTypeSymbol? midpointRounding)
        {
            Tensors = tensors;
            ReadOnlySpan = readOnlySpan;
            Span = span;
            Boolean = boolean;
            MidpointRounding = midpointRounding;
        }

        public INamedTypeSymbol Tensors { get; }

        public INamedTypeSymbol ReadOnlySpan { get; }

        public INamedTypeSymbol Span { get; }

        public ITypeSymbol Boolean { get; }

        public INamedTypeSymbol? MidpointRounding { get; }

        internal bool SupportsBinary(string operation, ITypeSymbol element)
        {
            var readOnlySpan = ReadOnlySpan.Construct(element);
            var span = Span.Construct(element);

            return Declares(operation, [element], [readOnlySpan, readOnlySpan, span]);
        }

        internal bool SupportsUnary(string operation, ITypeSymbol element)
        {
            var readOnlySpan = ReadOnlySpan.Construct(element);
            var span = Span.Construct(element);

            return Declares(operation, [element], [readOnlySpan, span]);
        }

        internal bool SupportsClamp(ITypeSymbol element)
        {
            var readOnlySpan = ReadOnlySpan.Construct(element);
            var span = Span.Construct(element);

            return Declares(ClampOperation, [element], [readOnlySpan, element, element, span]);
        }

        internal bool SupportsLeadingZeroCount(ITypeSymbol element)
        {
            var readOnlySpan = ReadOnlySpan.Construct(element);
            var span = Span.Construct(element);

            return Declares(LeadingZeroCountOperation, [element], [readOnlySpan, span]);
        }

        internal bool SupportsConvertTruncating(ITypeSymbol from, ITypeSymbol to)
        {
            var readOnlySpan = ReadOnlySpan.Construct(from);
            var span = Span.Construct(to);

            return Declares(ConvertTruncatingOperation, [from, to], [readOnlySpan, span]);
        }

        internal bool SupportsIsNaN(ITypeSymbol element)
        {
            return DeclaresIsBoolean(IsNaNOperation, element);
        }

        internal bool SupportsIsPow2(ITypeSymbol element)
        {
            return DeclaresIsBoolean(IsPow2Operation, element);
        }

        internal bool SupportsRound(ITypeSymbol element)
        {
            if (MidpointRounding is null)
            {
                return false;
            }

            var readOnlySpan = ReadOnlySpan.Construct(element);
            var span = Span.Construct(element);
            var int32 = Boolean.ContainingAssembly?.GetTypeByMetadataName("System.Int32");

            return int32 is not null
                   && Declares(
                       RoundOperation,
                       [element],
                       [readOnlySpan, int32, MidpointRounding, span]);
        }

        private bool DeclaresIsBoolean(string operation, ITypeSymbol element)
        {
            var readOnlySpan = ReadOnlySpan.Construct(element);
            var span = Span.Construct(Boolean);

            return Declares(operation, [element], [readOnlySpan, span]);
        }

        private bool Declares(
            string operation,
            ImmutableArray<ITypeSymbol> typeArguments,
            ImmutableArray<ITypeSymbol> parameterTypes)
        {
            foreach (var method in Tensors.GetMembers(operation).OfType<IMethodSymbol>())
            {
                if (MatchesSignature(method, typeArguments, parameterTypes))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesSignature(
            IMethodSymbol method,
            ImmutableArray<ITypeSymbol> typeArguments,
            ImmutableArray<ITypeSymbol> parameterTypes)
        {
            if (method.Parameters.Length != parameterTypes.Length)
            {
                return false;
            }

            var candidate = method.TypeParameters.Length is 0
                ? method
                : ConstructMethod(method, typeArguments);

            if (candidate is null || candidate.Parameters.Length != parameterTypes.Length)
            {
                return false;
            }

            return candidate.Parameters
                .Zip(
                    parameterTypes,
                    static (parameter, expected) => SymbolEqualityComparer.Default.Equals(parameter.Type, expected))
                .All(static matches => matches);
        }

        private static IMethodSymbol? ConstructMethod(IMethodSymbol method, ImmutableArray<ITypeSymbol> typeArguments)
        {
            return method.TypeParameters.Length == typeArguments.Length
                ? method.Construct([.. typeArguments])
                : null;
        }
    }

    internal enum ElementwiseShape
    {
        Binary = 0,

        Unary = 1,

        Clamp = 2,

        Round = 3
    }

    /// <summary>
    ///     A matched element-wise loop. <see cref="Shape" /> names the call form. Binary takes two
    ///     sources in operand order and <see cref="LengthDriverIndex" /> names the source that
    ///     drives the loop bound. Unary takes one source. Clamp takes one source plus two scalar
    ///     bounds in minimum and maximum order.
    /// </summary>
    internal sealed class ElementwiseMatch
    {
        public ElementwiseMatch(
            ElementwiseShape shape,
            string operation,
            ExpressionSyntax destination,
            ImmutableArray<ExpressionSyntax> sources,
            ImmutableArray<ExpressionSyntax> scalars,
            int lengthDriverIndex = 0)
        {
            Shape = shape;
            Operation = operation;
            Destination = destination;
            Sources = sources;
            Scalars = scalars;
            LengthDriverIndex = lengthDriverIndex;
        }

        public ElementwiseShape Shape { get; }

        public string Operation { get; }

        public ExpressionSyntax Destination { get; }

        public ImmutableArray<ExpressionSyntax> Sources { get; }

        public int LengthDriverIndex { get; }

        public ImmutableArray<ExpressionSyntax> Scalars { get; }
    }
}
