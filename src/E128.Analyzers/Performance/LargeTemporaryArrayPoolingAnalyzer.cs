using System;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128345: A large temporary array is allocated per call. Ported from
///     ZeroAlloc.Analyzers ZA0302.
/// </summary>
/// <remarks>
///     A constant byte array of 4 KB or more puts pressure on the large object heap when a
///     call allocates it. A pooled buffer avoids the allocation. E128070, E128110, and
///     E128270 own the rent bound, the zeroing, and the return.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LargeTemporaryArrayPoolingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128345";

    private const int MinimumPoolBytes = 4096;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Large temporary array allocated per call",
        "Pool a large temporary array and return it in a finally block",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "ArrayPool avoids a large allocation on every call. Zero the buffer before the return.");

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
        context.RegisterSyntaxNodeAction(AnalyzeArrayCreation, SyntaxKind.ArrayCreationExpression);
    }

    private static void AnalyzeArrayCreation(SyntaxNodeAnalysisContext context)
    {
        var creation = (ArrayCreationExpressionSyntax)context.Node;
        if (!IsLargeByteBuffer(creation)
            || creation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent?.Parent is not LocalDeclarationStatementSyntax declaration
            || Escapes(declaration))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
    }

    private static bool IsLargeByteBuffer(ArrayCreationExpressionSyntax creation)
    {
        if (creation.Type.ElementType is not PredefinedTypeSyntax predefined
            || !predefined.Keyword.IsKind(SyntaxKind.ByteKeyword)
            || creation.Initializer is not null
            || creation.Type.RankSpecifiers.Count is not 1
            || creation.Type.RankSpecifiers[0].Sizes.Count is not 1
            || creation.Type.RankSpecifiers[0].Sizes[0] is not LiteralExpressionSyntax size
            || !size.IsKind(SyntaxKind.NumericLiteralExpression)
            || !int.TryParse(
                size.Token.ValueText,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var length))
        {
            return false;
        }

        return length >= MinimumPoolBytes;
    }

    private static bool Escapes(LocalDeclarationStatementSyntax declaration)
    {
        if (declaration.Parent is not BlockSyntax block)
        {
            return true;
        }

        foreach (var node in block.DescendantNodes())
        {
            if (node is ReturnStatementSyntax or ArrowExpressionClauseSyntax)
            {
                return true;
            }
        }

        return false;
    }
}
