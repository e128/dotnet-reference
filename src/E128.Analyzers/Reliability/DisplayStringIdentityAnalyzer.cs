using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128376: Reports a <c lang="csharp">ToDisplayString</c> call on a type symbol whose text feeds a
///     string comparison. A display format change, a nullable annotation, or a generic spelling then
///     silently breaks the identity check, and no test fails.
/// </summary>
/// <remarks>
///     The receiver must implement <c lang="csharp">ITypeSymbol</c>. A namespace symbol stays silent.
///     The comparison sinks are <c lang="csharp">==</c> and <c lang="csharp">!=</c> against a constant
///     string, <c lang="csharp">string.Equals</c> with a constant string, <c lang="csharp">StartsWith</c>,
///     <c lang="csharp">HashSet&lt;string&gt;.Contains</c>, and a <c lang="csharp">switch</c> on the text.
///     A result stored in a local counts when the local reaches one of those sinks in the same block.
///     A result used only in message formatting, or passed to a method that does not compare it, stays silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DisplayStringIdentityAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128376";

    private const string TypeSymbolMetadataName = "Microsoft.CodeAnalysis.ITypeSymbol";

    private const string HashSetMetadataName = "System.Collections.Generic.HashSet`1";

    private const string ToDisplayStringName = "ToDisplayString";

    private const string EqualsName = "Equals";

    private const string StartsWithName = "StartsWith";

    private const string ContainsName = "Contains";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Symbol identity compared by display string",
        "Symbol identity is compared by display string; a format change silently breaks the check, so compare symbols",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "The text of ToDisplayString depends on the display format, nullable annotations, and generic " +
        "spelling. A comparison against a literal stops matching when any of them changes, and no test " +
        "fails. Resolve the symbol once with GetTypeByMetadataName and compare it with " +
        "SymbolEqualityComparer.Default.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        var typeSymbol = context.Compilation.GetTypeByMetadataName(TypeSymbolMetadataName);
        if (typeSymbol is null)
        {
            return;
        }

        var hashSet = context.Compilation.GetTypeByMetadataName(HashSetMetadataName);
        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, typeSymbol, hashSet),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol typeSymbol,
        INamedTypeSymbol? hashSet)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (GetReceiver(invocation) is not { } receiver)
        {
            return;
        }

        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (model.GetTypeInfo(receiver, token).Type is not { } receiverType
            || !TypeSymbols.Implements(receiverType, typeSymbol)
            || model.GetSymbolInfo(invocation, token).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, ToDisplayStringName, StringComparison.Ordinal)
            || !FeedsComparison(invocation, model, hashSet, token))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static ExpressionSyntax? GetReceiver(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access
                when string.Equals(access.Name.Identifier.ValueText, ToDisplayStringName, StringComparison.Ordinal)
                => access.Expression,
            MemberBindingExpressionSyntax binding
                when string.Equals(binding.Name.Identifier.ValueText, ToDisplayStringName, StringComparison.Ordinal)
                    && invocation.Parent is ConditionalAccessExpressionSyntax conditional
                    && conditional.WhenNotNull == invocation
                => conditional.Expression,
            _ => null,
        };
    }

    private static bool FeedsComparison(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol? hashSet,
        CancellationToken token)
    {
        var value = Outermost(invocation);
        if (IsComparisonSink(value, model, hashSet, token))
        {
            return true;
        }

        return value.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
               && LocalReachesComparison(declarator, model, hashSet, token);
    }

    private static ExpressionSyntax Outermost(ExpressionSyntax expression)
    {
        var current = expression;
        if (current.Parent is ConditionalAccessExpressionSyntax conditional && conditional.WhenNotNull == current)
        {
            current = conditional;
        }

        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current;
    }

    private static bool LocalReachesComparison(
        VariableDeclaratorSyntax declarator,
        SemanticModel model,
        INamedTypeSymbol? hashSet,
        CancellationToken token)
    {
        if (model.GetDeclaredSymbol(declarator, token) is not ILocalSymbol local)
        {
            return false;
        }

        var scope = declarator.Ancestors().FirstOrDefault(static node => node is BlockSyntax or SwitchSectionSyntax);
        if (scope is null)
        {
            return false;
        }

        foreach (var name in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (string.Equals(name.Identifier.ValueText, local.Name, StringComparison.Ordinal)
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name, token).Symbol, local)
                && IsComparisonSink(Outermost(name), model, hashSet, token))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsComparisonSink(
        ExpressionSyntax value,
        SemanticModel model,
        INamedTypeSymbol? hashSet,
        CancellationToken token)
    {
        switch (value.Parent)
        {
            case BinaryExpressionSyntax binary
                when binary.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression:
                return IsStringConstant(binary.Left == value ? binary.Right : binary.Left, model, token);
            case SwitchStatementSyntax switchStatement:
                return switchStatement.Expression == value;
            case SwitchExpressionSyntax switchExpression:
                return switchExpression.GoverningExpression == value;
            case ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax argumentCall } }:
                return IsComparingArgument(argumentCall, value, model, hashSet, token);
            case MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax receiverCall } access
                when access.Expression == value:
                return IsComparingReceiver(receiverCall, model, token);
            default:
                return false;
        }
    }

    private static bool IsComparingArgument(
        InvocationExpressionSyntax call,
        ExpressionSyntax value,
        SemanticModel model,
        INamedTypeSymbol? hashSet,
        CancellationToken token)
    {
        if (model.GetSymbolInfo(call, token).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        if (method.ContainingType.SpecialType is SpecialType.System_String
            && string.Equals(method.Name, EqualsName, StringComparison.Ordinal))
        {
            return HasOtherConstantString(call, value, model, token);
        }

        return string.Equals(method.Name, ContainsName, StringComparison.Ordinal)
               && TypeSymbols.MatchesOriginalDefinition(method.ContainingType, hashSet)
               && method.ContainingType.TypeArguments.Length is 1
               && method.ContainingType.TypeArguments[0].SpecialType is SpecialType.System_String;
    }

    private static bool IsComparingReceiver(
        InvocationExpressionSyntax call,
        SemanticModel model,
        CancellationToken token)
    {
        if (model.GetSymbolInfo(call, token).Symbol is not IMethodSymbol { ContainingType.SpecialType: SpecialType.System_String } method)
        {
            return false;
        }

        if (string.Equals(method.Name, StartsWithName, StringComparison.Ordinal))
        {
            return true;
        }

        return string.Equals(method.Name, EqualsName, StringComparison.Ordinal)
               && call.ArgumentList.Arguments.Any(argument => IsStringConstant(argument.Expression, model, token));
    }

    private static bool HasOtherConstantString(
        InvocationExpressionSyntax call,
        ExpressionSyntax value,
        SemanticModel model,
        CancellationToken token)
    {
        foreach (var argument in call.ArgumentList.Arguments)
        {
            if (argument.Expression != value && IsStringConstant(argument.Expression, model, token))
            {
                return true;
            }
        }

        return call.Expression is MemberAccessExpressionSyntax access
               && IsStringConstant(access.Expression, model, token);
    }

    private static bool IsStringConstant(ExpressionSyntax expression, SemanticModel model, CancellationToken token)
    {
        return model.GetConstantValue(expression, token).Value is string;
    }
}
