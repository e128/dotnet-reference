using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128341: A small fixed-size buffer is allocated on the heap. Ported from
///     ZeroAlloc.Analyzers ZA0301.
/// </summary>
/// <remarks>
///     A constant byte array of 256 bytes or fewer belongs on the stack. The rule reads a
///     local declaration whose initializer is the array creation and which never escapes
///     the member. E128109 owns the safety limits of the stack allocation.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SmallFixedBufferStackallocAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128341";

    private const int MaximumStackBytes = 256;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Small fixed size buffer allocated on the heap",
        "Use stackalloc for a small fixed size buffer",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A stackalloc buffer of this size adds no heap allocation and leaves scope automatically.");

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
        if (!IsSmallByteBuffer(creation)
            || creation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent?.Parent is not LocalDeclarationStatementSyntax declaration
            || context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken) is not ILocalSymbol local
            || Escapes(declaration, local, context))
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

    private static bool Escapes(
        LocalDeclarationStatementSyntax declaration,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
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

            if (node is IdentifierNameSyntax identifier && IsReadOfLocal(identifier, local, context) && EscapesUse(identifier, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsReadOfLocal(
        IdentifierNameSyntax identifier,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        return SymbolEqualityComparer.Default.Equals(
            context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
            local);
    }

    private static bool EscapesUse(IdentifierNameSyntax identifier, SyntaxNodeAnalysisContext context)
    {
        if (IsArrayOnlyAdapterReceiver(identifier))
        {
            return true;
        }

        var argument = identifier.Ancestors().OfType<ArgumentSyntax>().FirstOrDefault();
        if (argument?.Parent is not BaseArgumentListSyntax argumentList
            || argumentList.Parent is not InvocationExpressionSyntax invocation)
        {
            return false;
        }

        var index = argumentList.Arguments.IndexOf(argument);
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || index < 0
            || index >= method.Parameters.Length)
        {
            return true;
        }

        return !IsSpanLike(method.Parameters[index].Type);
    }

    private static bool IsArrayOnlyAdapterReceiver(IdentifierNameSyntax identifier)
    {
        if (identifier.Parent is not MemberAccessExpressionSyntax access
            || access.Expression != identifier)
        {
            return false;
        }

        var name = access.Name.Identifier.ValueText;
        return string.Equals(name, "AsSpan", StringComparison.Ordinal)
               || string.Equals(name, "AsMemory", StringComparison.Ordinal);
    }

    private static bool IsSpanLike(ITypeSymbol type)
    {
        return type is INamedTypeSymbol named
               && (string.Equals(named.Name, "Span", StringComparison.Ordinal)
                   || string.Equals(named.Name, "ReadOnlySpan", StringComparison.Ordinal)
                   || string.Equals(named.Name, "Memory", StringComparison.Ordinal)
                   || string.Equals(named.Name, "ReadOnlyMemory", StringComparison.Ordinal));
    }
}
