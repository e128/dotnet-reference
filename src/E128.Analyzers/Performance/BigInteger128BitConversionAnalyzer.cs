using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BigInteger128BitConversionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128407";

    private const string BigIntegerMetadataName = "System.Numerics.BigInteger";
    private const string Int128MetadataName = "System.Int128";
    private const string UInt128MetadataName = "System.UInt128";

    private static readonly ImmutableHashSet<string> AllocatingStaticMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Pow",
        "DivRem",
        "Add",
        "Multiply",
        "Subtract",
        "Divide",
        "Remainder",
        "Negate",
        "Abs");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "BigInteger arithmetic in a 128-bit conversion",
        "BigInteger arithmetic in a 128-bit conversion allocates; use Int128 or UInt128 instead",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "BigInteger.Pow, DivRem, construction, and arithmetic allocate on the heap. " +
        "Int128 and UInt128 perform the same 128-bit arithmetic without allocations.");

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
            var bigInteger = start.Compilation.GetTypeByMetadataName(BigIntegerMetadataName);
            var int128 = start.Compilation.GetTypeByMetadataName(Int128MetadataName);
            var uint128 = start.Compilation.GetTypeByMetadataName(UInt128MetadataName);
            if (bigInteger is null || (int128 is null && uint128 is null))
            {
                return;
            }

            var types = new TargetTypes(bigInteger, int128, uint128);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, types),
                SyntaxKind.InvocationExpression);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeBinary(nodeContext, types),
                SyntaxKind.AddExpression,
                SyntaxKind.SubtractExpression,
                SyntaxKind.MultiplyExpression,
                SyntaxKind.DivideExpression,
                SyntaxKind.ModuloExpression);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeCreation(nodeContext, types),
                SyntaxKind.ObjectCreationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, TargetTypes types)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !method.IsStatic
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, types.BigInteger)
            || !AllocatingStaticMethods.Contains(method.Name)
            || !IsHotContext(invocation, context, types))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static void AnalyzeBinary(SyntaxNodeAnalysisContext context, TargetTypes types)
    {
        var binary = (BinaryExpressionSyntax)context.Node;
        if (!IsBigIntegerBinary(binary, context.SemanticModel, types, context.CancellationToken)
            || IsNestedInBigIntegerBinary(binary, context.SemanticModel, types, context.CancellationToken)
            || !IsHotContext(binary, context, types))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, binary.GetLocation()));
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context, TargetTypes types)
    {
        var creation = (ObjectCreationExpressionSyntax)context.Node;
        if (!MatchesType(
                context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type,
                types.BigInteger)
            || !IsHotContext(creation, context, types))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
    }

    private static bool IsBigIntegerBinary(
        BinaryExpressionSyntax binary,
        SemanticModel model,
        TargetTypes types,
        CancellationToken cancellationToken)
    {
        return MatchesType(model.GetTypeInfo(binary, cancellationToken).Type, types.BigInteger)
               || MatchesType(model.GetTypeInfo(binary.Left, cancellationToken).Type, types.BigInteger)
               || MatchesType(model.GetTypeInfo(binary.Right, cancellationToken).Type, types.BigInteger);
    }

    private static bool IsNestedInBigIntegerBinary(
        BinaryExpressionSyntax binary,
        SemanticModel model,
        TargetTypes types,
        CancellationToken cancellationToken)
    {
        SyntaxNode current = binary;
        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current.Parent is BinaryExpressionSyntax parent
               && IsBigIntegerBinary(parent, model, types, cancellationToken);
    }

    private static bool IsHotContext(
        SyntaxNode node,
        SyntaxNodeAnalysisContext context,
        TargetTypes types)
    {
        if (LoopContext.FindEnclosingLoopBody(node) is not null
            && !LoopContext.HasConstantBound(node, context.SemanticModel, context.CancellationToken))
        {
            return true;
        }

        return IsInConversionHelper(node, context.SemanticModel, types, context.CancellationToken);
    }

    private static bool IsInConversionHelper(
        SyntaxNode node,
        SemanticModel model,
        TargetTypes types,
        CancellationToken cancellationToken)
    {
        var function = node.FirstAncestorOrSelf<SyntaxNode>(static ancestor =>
            ancestor is BaseMethodDeclarationSyntax
                or AccessorDeclarationSyntax
                or LocalFunctionStatementSyntax
                or AnonymousFunctionExpressionSyntax);
        if (function is null or AnonymousFunctionExpressionSyntax
            || GetFunctionSymbol(function, model, cancellationToken) is not { } symbol)
        {
            return false;
        }

        return HasConversionName(symbol.Name)
               || MentionsConversionType(symbol, types)
               || Mentions128BitInBody(function);
    }

    private static IMethodSymbol? GetFunctionSymbol(
        SyntaxNode function,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return function switch
        {
            MethodDeclarationSyntax method => model.GetDeclaredSymbol(method, cancellationToken),
            ConstructorDeclarationSyntax constructor => model.GetDeclaredSymbol(constructor, cancellationToken),
            OperatorDeclarationSyntax operatorDeclaration => model.GetDeclaredSymbol(operatorDeclaration, cancellationToken),
            ConversionOperatorDeclarationSyntax conversion => model.GetDeclaredSymbol(conversion, cancellationToken),
            DestructorDeclarationSyntax destructor => model.GetDeclaredSymbol(destructor, cancellationToken),
            AccessorDeclarationSyntax accessor => model.GetDeclaredSymbol(accessor, cancellationToken),
            LocalFunctionStatementSyntax localFunction => model.GetDeclaredSymbol(localFunction, cancellationToken),
            _ => null
        };
    }

    private static bool HasConversionName(string name)
    {
        return name.StartsWith("To", StringComparison.Ordinal)
               || name.StartsWith("From", StringComparison.Ordinal)
               || name.StartsWith("Convert", StringComparison.Ordinal);
    }

    private static bool MentionsConversionType(IMethodSymbol symbol, TargetTypes types)
    {
        if (MentionsConversionType(symbol.ReturnType, types))
        {
            return true;
        }

        foreach (var parameter in symbol.Parameters)
        {
            if (MentionsConversionType(parameter.Type, types))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MentionsConversionType(ITypeSymbol? type, TargetTypes types)
    {
        if (type is null)
        {
            return false;
        }

        var unwrapped = TypeSymbols.UnwrapNullable(type);
        if (unwrapped.SpecialType is SpecialType.System_Decimal)
        {
            return true;
        }

        return MatchesType(unwrapped, types.BigInteger)
               || MatchesType(unwrapped, types.Int128)
               || MatchesType(unwrapped, types.UInt128)
               || TypeSymbols.IsNamed(unwrapped, "Guid", "System");
    }

    private static bool Mentions128BitInBody(SyntaxNode function)
    {
        foreach (var identifier in function.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (string.Equals(identifier.Identifier.ValueText, "Int128", StringComparison.Ordinal)
                || string.Equals(identifier.Identifier.ValueText, "UInt128", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesType(ITypeSymbol? type, INamedTypeSymbol? target)
    {
        return type is not null
               && target is not null
               && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, target);
    }

    private sealed class TargetTypes
    {
        internal TargetTypes(
            INamedTypeSymbol bigInteger,
            INamedTypeSymbol? int128,
            INamedTypeSymbol? uint128)
        {
            BigInteger = bigInteger;
            Int128 = int128;
            UInt128 = uint128;
        }

        internal INamedTypeSymbol BigInteger { get; }

        internal INamedTypeSymbol? Int128 { get; }

        internal INamedTypeSymbol? UInt128 { get; }
    }
}
