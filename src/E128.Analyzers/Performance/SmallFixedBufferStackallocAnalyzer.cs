using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128341: A small fixed-size buffer is allocated on the heap. Ported from
///     ZeroAlloc.Analyzers ZA0301.
/// </summary>
/// <remarks>
///     A small byte array can use stack storage when its local uses support a span.
///     Preserve the array's zero initialization when converting to stack storage.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SmallFixedBufferStackallocAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128341";

    private const int MaximumStackBytes = 256;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Small fixed size buffer allocated on the heap",
        "Use stackalloc for a small fixed size buffer and preserve zero initialization",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Use a Span<byte> over stack storage. Clear the span before reading any byte that the code has not written.");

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
            var spanTypes = ImmutableArray.Create(
                start.Compilation.GetTypeByMetadataName("System.Span`1"),
                start.Compilation.GetTypeByMetadataName("System.ReadOnlySpan`1"));
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeArrayCreation(nodeContext, spanTypes),
                SyntaxKind.ArrayCreationExpression);
        });
    }

    private static void AnalyzeArrayCreation(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol?> spanTypes)
    {
        var creation = (ArrayCreationExpressionSyntax)context.Node;
        if (!IsSmallByteBuffer(creation)
            || creation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent is not VariableDeclarationSyntax
            {
                Variables.Count: 1,
                Parent: LocalDeclarationStatementSyntax { Parent: BlockSyntax block } declaration
            }
            || LoopContext.IsWithinLoopInSameFunction(declaration)
            || declaration.Ancestors().Any(static node => node is CatchClauseSyntax or FinallyClauseSyntax)
            || context.SemanticModel.GetEnclosingSymbol(declaration.SpanStart, context.CancellationToken)
                is not IMethodSymbol { IsAsync: false, IsIterator: false }
            || context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken) is not ILocalSymbol
            {
                Type: IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Byte, Rank: 1 },
                RefKind: RefKind.None
            } local
            || !CanUseSpan(block, local, context, spanTypes))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
    }

    private static bool IsSmallByteBuffer(ArrayCreationExpressionSyntax creation)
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

        return length is > 0 and <= MaximumStackBytes;
    }

    private static bool CanUseSpan(
        BlockSyntax block,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol?> spanTypes)
    {
        foreach (var identifier in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (RefersToLocal(identifier, local, context)
                && (SyntaxBoundary.IsInsideNestedFunction(identifier, block)
                    || identifier.FirstAncestorOrSelf<QueryExpressionSyntax>() is not null
                    || !SupportsSpan(identifier, local, context, spanTypes)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool RefersToLocal(IdentifierNameSyntax identifier, ILocalSymbol local, SyntaxNodeAnalysisContext context)
    {
        return string.Equals(identifier.Identifier.ValueText, local.Name, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
                   local);
    }

    private static bool SupportsSpan(
        IdentifierNameSyntax identifier,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol?> spanTypes)
    {
        ExpressionSyntax expression = identifier;
        while (expression.Parent is ParenthesizedExpressionSyntax parentheses)
        {
            expression = parentheses;
        }

        return expression.Parent switch
        {
            MemberAccessExpressionSyntax access when access.Expression == expression =>
                string.Equals(access.Name.Identifier.ValueText, "Length", StringComparison.Ordinal),
            ElementAccessExpressionSyntax element when element.Expression == expression =>
                IsByteValueAccess(element, context),
            ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax invocation } argument =>
                AcceptsSpan(argument, invocation, identifier, local, context, spanTypes),
            _ => false
        };
    }

    private static bool IsByteValueAccess(ElementAccessExpressionSyntax element, SyntaxNodeAnalysisContext context)
    {
        var arguments = element.ArgumentList.Arguments;
        if (arguments.Count is not 1
            || context.SemanticModel.GetTypeInfo(arguments[0].Expression, context.CancellationToken).ConvertedType?.SpecialType
                is not SpecialType.System_Int32)
        {
            return false;
        }

        foreach (var ancestor in element.Ancestors().TakeWhile(static node => node is not StatementSyntax))
        {
            if (ancestor is RefExpressionSyntax
                || ancestor.IsKind(SyntaxKind.AddressOfExpression)
                || ancestor.IsKind(SyntaxKind.MakeRefExpression)
                || (ancestor is ArgumentSyntax argument
                    && context.SemanticModel.GetOperation(argument, context.CancellationToken)
                        is not IArgumentOperation { Parameter.RefKind: RefKind.None }))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AcceptsSpan(
        ArgumentSyntax argument,
        InvocationExpressionSyntax invocation,
        IdentifierNameSyntax identifier,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol?> spanTypes)
    {
        var model = context.SemanticModel;
        if (model.GetOperation(argument, context.CancellationToken) is not IArgumentOperation
            {
                Parameter: { RefKind: RefKind.None, ScopedKind: ScopedKind.ScopedValue, Type: INamedTypeSymbol type }
            }
            || type.TypeArguments.Length is not 1
            || type.TypeArguments[0].SpecialType is not SpecialType.System_Byte
            || !IsFrameworkSpan(type, spanTypes)
            || model.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || invocation.DescendantNodes().OfType<IdentifierNameSyntax>().Any(other =>
                other != identifier && RefersToLocal(other, local, context)))
        {
            return false;
        }

        var replacement = SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName("global::System.Span<byte>"));
        var candidate = invocation.ReplaceNode(argument, argument.WithExpression(replacement));
        var rebound = model.GetSpeculativeSymbolInfo(invocation.SpanStart, candidate, SpeculativeBindingOption.BindAsExpression);
        return SymbolEqualityComparer.Default.Equals(method, rebound.Symbol);
    }

    private static bool IsFrameworkSpan(INamedTypeSymbol type, ImmutableArray<INamedTypeSymbol?> spanTypes)
    {
        return type.IsRefLikeType
               && spanTypes.Any(span => span is not null && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, span));
    }
}
