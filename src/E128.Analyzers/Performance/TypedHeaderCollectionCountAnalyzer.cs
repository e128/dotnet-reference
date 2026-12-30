using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128474: Reports an emptiness test on the <c lang="csharp">Count</c> of the typed
///     <c lang="csharp">HttpRequestHeaders.AcceptEncoding</c> or
///     <c lang="csharp">HttpContentHeaders.ContentEncoding</c> collection. The first read of either
///     property allocates its wrapper collection, and <c lang="csharp">Count</c> parses every stored value.
///     <c lang="csharp">HttpHeaders.NonValidated.TryGetValues</c> answers presence without either cost.
/// </summary>
/// <remarks>
///     The rule skips a member that reads the same typed property a second time, because that read
///     allocates the wrapper anyway. The rule offers no code fix: <c lang="csharp">Count</c> skips
///     values that fail to parse, while <c lang="csharp">TryGetValues</c> returns true for a present
///     header with only invalid values, so the rewrite can change the result.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypedHeaderCollectionCountAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128474";

    private const string AcceptEncodingName = "AcceptEncoding";

    private const string ContentEncodingName = "ContentEncoding";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Typed header collection read only to test for values",
        "Reading {0}.Count allocates the typed header collection; test for the header with NonValidated.TryGetValues",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "The typed AcceptEncoding and ContentEncoding properties allocate a wrapper collection on first read, " +
        "and Count parses every stored value. HttpHeaders.NonValidated.TryGetValues reports whether the header " +
        "is present without either cost. TryGetValues also returns true for a header that holds only invalid " +
        "values, so confirm that difference before you change the check.");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, [AcceptEncodingName, ContentEncodingName], start.CancellationToken))
            {
                return;
            }

            var types = new Types(start.Compilation);
            if (!types.HasSurface)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeBinary(operationContext, types),
                OperationKind.Binary);
            start.RegisterOperationAction(
                operationContext => AnalyzeIsPattern(operationContext, types),
                OperationKind.IsPattern);
        });
    }

    private static void AnalyzeBinary(OperationAnalysisContext context, Types types)
    {
        var binary = (IBinaryOperation)context.Operation;
        if (FindHeader(binary.LeftOperand, types) is { } leftHeader
            && IsEmptinessTest(binary.OperatorKind, binary.RightOperand.ConstantValue))
        {
            Report(context, leftHeader);
        }
        else if (FindHeader(binary.RightOperand, types) is { } rightHeader
                 && IsEmptinessTest(Mirror(binary.OperatorKind), binary.LeftOperand.ConstantValue))
        {
            Report(context, rightHeader);
        }
    }

    private static void AnalyzeIsPattern(OperationAnalysisContext context, Types types)
    {
        var isPattern = (IIsPatternOperation)context.Operation;
        if (FindHeader(isPattern.Value, types) is not { } header)
        {
            return;
        }

        var isEmptiness = isPattern.Pattern switch
        {
            IConstantPatternOperation constant => IsEmptinessTest(BinaryOperatorKind.Equals, constant.Value.ConstantValue),
            INegatedPatternOperation { Pattern: IConstantPatternOperation constant } =>
                IsEmptinessTest(BinaryOperatorKind.NotEquals, constant.Value.ConstantValue),
            IRelationalPatternOperation relational => IsEmptinessTest(relational.OperatorKind, relational.Value.ConstantValue),
            _ => false
        };

        if (!isEmptiness)
        {
            return;
        }

        Report(context, header);
    }

    private static IPropertySymbol? FindHeader(IOperation operand, Types types)
    {
        if (OperationUnwrapper.Conversions(operand) is not IPropertyReferenceOperation { Instance: { } instance } count
            || !string.Equals(count.Property.Name, "Count", StringComparison.Ordinal)
            || OperationUnwrapper.Conversions(instance) is not IPropertyReferenceOperation { Property: var header })
        {
            return null;
        }

        var isTarget = (string.Equals(header.Name, AcceptEncodingName, StringComparison.Ordinal)
                        && MetadataTypes.Contains(types.RequestHeaders, header.ContainingType))
                       || (string.Equals(header.Name, ContentEncodingName, StringComparison.Ordinal)
                           && MetadataTypes.Contains(types.ContentHeaders, header.ContainingType));

        return isTarget ? header : null;
    }

    /// <summary>
    ///     Returns the operator that keeps the comparison when its operands swap sides.
    /// </summary>
    private static BinaryOperatorKind Mirror(BinaryOperatorKind kind)
    {
        if (kind is BinaryOperatorKind.LessThan)
        {
            return BinaryOperatorKind.GreaterThan;
        }

        if (kind is BinaryOperatorKind.LessThanOrEqual)
        {
            return BinaryOperatorKind.GreaterThanOrEqual;
        }

        if (kind is BinaryOperatorKind.GreaterThan)
        {
            return BinaryOperatorKind.LessThan;
        }

        return kind is BinaryOperatorKind.GreaterThanOrEqual ? BinaryOperatorKind.LessThanOrEqual : kind;
    }

    /// <summary>
    ///     True when <c lang="csharp">Count</c> on the left of <paramref name="kind" /> against the
    ///     constant asks only whether the collection holds any value.
    /// </summary>
    private static bool IsEmptinessTest(BinaryOperatorKind kind, Optional<object?> constant)
    {
        if (constant is not { HasValue: true, Value: int value })
        {
            return false;
        }

        return (kind, value) switch
        {
            (BinaryOperatorKind.Equals, 0) => true,
            (BinaryOperatorKind.NotEquals, 0) => true,
            (BinaryOperatorKind.GreaterThan, 0) => true,
            (BinaryOperatorKind.LessThanOrEqual, 0) => true,
            (BinaryOperatorKind.GreaterThanOrEqual, 1) => true,
            (BinaryOperatorKind.LessThan, 1) => true,
            _ => false
        };
    }

    private static void Report(OperationAnalysisContext context, IPropertySymbol header)
    {
        var syntax = context.Operation.Syntax;
        if (ReadsHeaderElsewhere(syntax, header.Name))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, syntax.GetLocation(), header.Name));
    }

    /// <summary>
    ///     True when the enclosing member names the header property outside this test. The check
    ///     compares names only, so it can skip a report but never add one.
    /// </summary>
    private static bool ReadsHeaderElsewhere(SyntaxNode test, string headerName)
    {
        var member = test.Ancestors().First(static node =>
            node is BaseMethodDeclarationSyntax
                or BasePropertyDeclarationSyntax
                or BaseFieldDeclarationSyntax
                or CompilationUnitSyntax);

        var occurrences = member.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Count(identifier => string.Equals(identifier.Identifier.ValueText, headerName, StringComparison.Ordinal));

        return occurrences > 1;
    }

    private sealed class Types
    {
        internal Types(Compilation compilation)
        {
            RequestHeaders = MetadataTypes.Find(compilation, "System.Net.Http.Headers.HttpRequestHeaders");
            ContentHeaders = MetadataTypes.Find(compilation, "System.Net.Http.Headers.HttpContentHeaders");
            HasNonValidated = MetadataTypes.Find(compilation, "System.Net.Http.Headers.HttpHeaders")
                .Any(static headers => !headers.GetMembers("NonValidated").IsEmpty);
        }

        internal ImmutableArray<INamedTypeSymbol> RequestHeaders { get; }

        internal ImmutableArray<INamedTypeSymbol> ContentHeaders { get; }

        private bool HasNonValidated { get; }

        internal bool HasSurface => HasNonValidated && (!RequestHeaders.IsEmpty || !ContentHeaders.IsEmpty);
    }
}
