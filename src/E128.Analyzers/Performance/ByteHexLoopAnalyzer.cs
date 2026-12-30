using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128477: Reports a loop whose only statement appends one byte as hex with
///     <c lang="csharp">sb.Append(b.ToString("x2"))</c> or <c lang="csharp">sb.Append(b.ToString("X2"))</c>. Each
///     iteration allocates a two-character string. <c lang="csharp">Convert.ToHexStringLower</c> and
///     <c lang="csharp">Convert.ToHexString</c> encode the whole buffer in one vectorized call.
/// </summary>
/// <remarks>
///     The rule matches a <c lang="csharp">foreach</c> over the buffer and the indexed
///     <c lang="csharp">for (var i = 0; i &lt; source.Length; i++)</c> loop over the whole buffer. The buffer must
///     be a <c lang="csharp">byte[]</c>, a <c lang="csharp">Span&lt;byte&gt;</c>, or a
///     <c lang="csharp">ReadOnlySpan&lt;byte&gt;</c>. A loop with any other statement, such as a separator append,
///     stays silent. The lowercase form reports only when <c lang="csharp">Convert.ToHexStringLower</c> exists.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ByteHexLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128477";

    private const string LowerFormat = "x2";
    private const string UpperFormat = "X2";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use Convert.ToHexString instead of a per-byte hex loop",
        "This loop appends each byte with ToString(\"{0}\"). Append {1}(source) once instead.",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "A loop that appends byte.ToString(\"x2\") or byte.ToString(\"X2\") to a StringBuilder allocates one "
        + "string per byte. Convert.ToHexStringLower and Convert.ToHexString encode the whole buffer in one "
        + "vectorized call and produce the same characters.");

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
            var compilation = start.Compilation;
            var stringBuilder = MetadataTypes.Find(compilation, "System.Text.StringBuilder");
            if (stringBuilder.IsEmpty || !MetadataTypes.HasMethod(compilation, "System.Convert", "ToHexString"))
            {
                return;
            }

            var types = new HexTypes(
                stringBuilder,
                MetadataTypes.Find(compilation, "System.Span`1")
                    .AddRange(MetadataTypes.Find(compilation, "System.ReadOnlySpan`1")),
                MetadataTypes.HasMethod(compilation, "System.Convert", "ToHexStringLower"));

            start.RegisterSyntaxNodeAction(node => AnalyzeForEach(node, types), SyntaxKind.ForEachStatement);
            start.RegisterSyntaxNodeAction(node => AnalyzeFor(node, types), SyntaxKind.ForStatement);
        });
    }

    private static void AnalyzeForEach(SyntaxNodeAnalysisContext context, HexTypes types)
    {
        var loop = (ForEachStatementSyntax)context.Node;
        var model = context.SemanticModel;

        if (!TryMatchAppend(loop.Statement, model, types, context.CancellationToken, out var formatted, out var format)
            || formatted is not IdentifierNameSyntax element
            || model.GetDeclaredSymbol(loop, context.CancellationToken) is not ILocalSymbol { Type.SpecialType: SpecialType.System_Byte } local
            || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(element, context.CancellationToken).Symbol, local)
            || !IsByteBuffer(model.GetTypeInfo(loop.Expression, context.CancellationToken).Type, types))
        {
            return;
        }

        Report(context, loop.ForEachKeyword, format);
    }

    private static void AnalyzeFor(SyntaxNodeAnalysisContext context, HexTypes types)
    {
        var loop = (ForStatementSyntax)context.Node;
        var model = context.SemanticModel;

        if (!IndexedForLoop.TryMatch(loop, out var variable, out var boundOwner, out var body)
            || boundOwner is not IdentifierNameSyntax owner
            || !TryMatchAppend(body, model, types, context.CancellationToken, out var formatted, out var format)
            || formatted is not ElementAccessExpressionSyntax
            {
                Expression: IdentifierNameSyntax target,
                ArgumentList.Arguments: { Count: 1 } indexArguments
            }
            || indexArguments[0].Expression is not IdentifierNameSyntax index
            || !string.Equals(index.Identifier.ValueText, variable, StringComparison.Ordinal)
            || model.GetSymbolInfo(target, context.CancellationToken).Symbol is not { } buffer
            || !SymbolEqualityComparer.Default.Equals(buffer, model.GetSymbolInfo(owner, context.CancellationToken).Symbol)
            || !IsByteBuffer(model.GetTypeInfo(target, context.CancellationToken).Type, types))
        {
            return;
        }

        Report(context, loop.ForKeyword, format);
    }

    private static void Report(SyntaxNodeAnalysisContext context, SyntaxToken keyword, string format)
    {
        var replacement = string.Equals(format, LowerFormat, StringComparison.Ordinal)
            ? "Convert.ToHexStringLower"
            : "Convert.ToHexString";

        context.ReportDiagnostic(Diagnostic.Create(Rule, keyword.GetLocation(), format, replacement));
    }

    private static bool TryMatchAppend(
        StatementSyntax body,
        SemanticModel model,
        HexTypes types,
        System.Threading.CancellationToken cancellationToken,
        [NotNullWhen(true)] out ExpressionSyntax? formatted,
        out string format)
    {
        formatted = null;
        format = string.Empty;

        if (FindAppendedToString(body, model, types, cancellationToken) is not
            {
                Expression: MemberAccessExpressionSyntax { Expression: var receiver },
                ArgumentList.Arguments.Count: 1
            } toString
            || model.GetSymbolInfo(toString, cancellationToken).Symbol is not IMethodSymbol
            {
                ContainingType.SpecialType: SpecialType.System_Byte
            } toStringMethod
            || !string.Equals(toStringMethod.Name, nameof(ToString), StringComparison.Ordinal)
            || model.GetConstantValue(toString.ArgumentList.Arguments[0].Expression, cancellationToken) is not { HasValue: true, Value: string constant }
            || !IsSupportedFormat(constant, types))
        {
            return false;
        }

        formatted = receiver;
        format = constant;
        return true;
    }

    private static InvocationExpressionSyntax? FindAppendedToString(
        StatementSyntax body,
        SemanticModel model,
        HexTypes types,
        System.Threading.CancellationToken cancellationToken)
    {
        var statement = body is BlockSyntax { Statements.Count: 1 } block ? block.Statements[0] : body;

        return statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } append }
               && append.Expression is MemberAccessExpressionSyntax { Expression: var receiver }
               && IsStableBuilder(receiver, model, cancellationToken)
               && append.ArgumentList.Arguments[0].Expression is InvocationExpressionSyntax toString
               && model.GetSymbolInfo(append, cancellationToken).Symbol is IMethodSymbol appendMethod
               && string.Equals(appendMethod.Name, "Append", StringComparison.Ordinal)
               && MetadataTypes.Contains(types.StringBuilder, appendMethod.ContainingType)
            ? toString
            : null;
    }

    private static bool IsStableBuilder(ExpressionSyntax receiver, SemanticModel model, System.Threading.CancellationToken cancellationToken)
    {
        return receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }
               && model.GetSymbolInfo(receiver, cancellationToken).Symbol is ILocalSymbol or IParameterSymbol or IFieldSymbol;
    }

    private static bool IsSupportedFormat(string format, HexTypes types)
    {
        return string.Equals(format, UpperFormat, StringComparison.Ordinal)
               || (types.HasLowerHex && string.Equals(format, LowerFormat, StringComparison.Ordinal));
    }

    private static bool IsByteBuffer(ITypeSymbol? type, HexTypes types)
    {
        return type switch
        {
            IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Byte } => true,
            INamedTypeSymbol { TypeArguments.Length: 1 } span =>
                span.TypeArguments[0].SpecialType is SpecialType.System_Byte
                && MetadataTypes.ContainsOriginalDefinition(types.Spans, span),
            _ => false
        };
    }

    private sealed class HexTypes
    {
        public HexTypes(
            ImmutableArray<INamedTypeSymbol> stringBuilder,
            ImmutableArray<INamedTypeSymbol> spans,
            bool hasLowerHex)
        {
            StringBuilder = stringBuilder;
            Spans = spans;
            HasLowerHex = hasLowerHex;
        }

        public ImmutableArray<INamedTypeSymbol> StringBuilder { get; }

        public ImmutableArray<INamedTypeSymbol> Spans { get; }

        public bool HasLowerHex { get; }
    }
}
