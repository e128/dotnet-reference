using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128416: Reports an <c lang="csharp">IPAddress.TryParse</c> call whose out value is discarded
///     and whose result is consumed as a boolean. <c lang="csharp">IPAddress.IsValid</c> validates
///     without constructing an <c lang="csharp">IPAddress</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IpAddressIsValidAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128416";

    internal const string IpAddressMetadataName = "System.Net.IPAddress";

    internal const string TryParseName = "TryParse";

    internal const string TryParseUtf8Name = "TryParseUtf8";

    internal const string IsValidName = "IsValid";

    internal const string IsValidUtf8Name = "IsValidUtf8";

    private const int ArgumentCount = 2;

    private const int InputArgumentIndex = 0;

    private const int OutArgumentIndex = 1;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use IPAddress.IsValid instead of TryParse with a discarded result",
        "This TryParse call discards its result. Use IPAddress.{0} to validate without allocating.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "IPAddress.TryParse constructs an IPAddress instance that the caller throws away. " +
        "IsValid and IsValidUtf8 validate the input in place.");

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
            var types = MetadataTypes.Find(start.Compilation, IpAddressMetadataName);
            if (types.IsEmpty || !HasMember(types, IsValidName))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, types),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> types)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (TryMatch(invocation, context.SemanticModel, types, context.CancellationToken) is not { } match)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), match.RemedyName));
    }

    internal static IpMatch? TryMatch(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        ImmutableArray<INamedTypeSymbol> types,
        System.Threading.CancellationToken cancellationToken)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess
            || !IsTryParseName(memberAccess.Name.Identifier.ValueText, out var remedyName)
            || semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.Contains(types, method.ContainingType)
            || invocation.ArgumentList.Arguments.Count is not ArgumentCount
            || GetInput(invocation) is not { } input
            || !IsDiscardOut(invocation.ArgumentList.Arguments[OutArgumentIndex], semanticModel, cancellationToken)
            || !IsBooleanContext(invocation))
        {
            return null;
        }

        return new IpMatch(input, GetRemedyName(method, remedyName));
    }

    private static string GetRemedyName(IMethodSymbol method, string fallback)
    {
        return method.Parameters.Length is ArgumentCount
               && method.Parameters[0].Type is INamedTypeSymbol span
               && TypeSymbols.IsNamed(span, "ReadOnlySpan", "System")
               && span.TypeArguments.Length is 1
               && span.TypeArguments[0].SpecialType is SpecialType.System_Byte
            ? IsValidUtf8Name
            : fallback;
    }

    internal static bool HasRemedy(Compilation compilation, string remedyName)
    {
        var types = MetadataTypes.Find(compilation, IpAddressMetadataName);
        return HasMember(types, remedyName);
    }

    private static bool HasMember(ImmutableArray<INamedTypeSymbol> types, string memberName)
    {
        foreach (var type in types)
        {
            foreach (var member in type.GetMembers(memberName))
            {
                if (member is IMethodSymbol)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsTryParseName(string name, out string remedyName)
    {
        if (string.Equals(name, TryParseName, StringComparison.Ordinal))
        {
            remedyName = IsValidName;
            return true;
        }

        if (string.Equals(name, TryParseUtf8Name, StringComparison.Ordinal))
        {
            remedyName = IsValidUtf8Name;
            return true;
        }

        remedyName = string.Empty;
        return false;
    }

    private static ExpressionSyntax? GetInput(InvocationExpressionSyntax invocation)
    {
        var argument = invocation.ArgumentList.Arguments[InputArgumentIndex];
        return argument.RefKindKeyword.IsKind(SyntaxKind.None) ? argument.Expression : null;
    }

    private static bool IsDiscardOut(
        ArgumentSyntax argument,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        if (!argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword))
        {
            return false;
        }

        return argument.Expression switch
        {
            IdentifierNameSyntax identifier => string.Equals(identifier.Identifier.ValueText, "_", StringComparison.Ordinal)
                && semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is IDiscardSymbol,
            DeclarationExpressionSyntax { Designation: DiscardDesignationSyntax } => true,
            _ => false
        };
    }

    private static bool IsBooleanContext(InvocationExpressionSyntax invocation)
    {
        var current = (ExpressionSyntax)invocation;
        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current.Parent switch
        {
            IfStatementSyntax ifStatement => SyntaxFactory.AreEquivalent(ifStatement.Condition, current),
            WhileStatementSyntax whileStatement => SyntaxFactory.AreEquivalent(whileStatement.Condition, current),
            ConditionalExpressionSyntax conditional => SyntaxFactory.AreEquivalent(conditional.Condition, current),
            { } parent => IsBooleanParent(parent),
            _ => false
        };
    }

    private static bool IsBooleanParent(SyntaxNode parent)
    {
        return parent is PrefixUnaryExpressionSyntax
               or BinaryExpressionSyntax
               or ReturnStatementSyntax
               or ArrowExpressionClauseSyntax
               or ExpressionStatementSyntax;
    }

    internal sealed class IpMatch(ExpressionSyntax input, string remedyName)
    {
        public ExpressionSyntax Input { get; } = input;

        public string RemedyName { get; } = remedyName;
    }
}
