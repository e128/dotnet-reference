using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128226: Reports a <c lang="csharp">HashSet&lt;T&gt;</c> that a comparer constructor creates
///     and a later loop fills. The collection expression
///     <c lang="csharp">[with(StringComparer.X), .. items]</c> passes the comparer as an argument
///     and fills the set in one statement.
/// </summary>
/// <remarks>
///     The rule reads one method body. A collection initializer, a field declaration, a set that
///     escapes to another method, and a set with a call outside the read-only set keep the report
///     silent. The fix rewrites the declaration and the fill loop into the collection
///     expression. It registers only for a single loop whose body is the Add call with the
///     iteration variable, on a compiler of C# 15 or later. The report also stays silent
///     below C# 15, because the collection expression argument form is unavailable there.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ComparerSetConstructionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128226";

    internal const int MinimumLanguageVersion = 1500;

    private const string HashSetTypeName = "System.Collections.Generic.HashSet";

    private const string EqualityComparerTypeName = "System.Collections.Generic.IEqualityComparer";

    private static readonly ImmutableHashSet<string> ReadMemberNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Contains",
        "TryGetValue");

    private static readonly ImmutableHashSet<string> ReadPropertyNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Count");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Comparer set built by a loop",
        "Set '{0}' is created with a comparer and filled by a later loop. Build it with [with(comparer), .. items] instead.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true);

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
        context.RegisterSyntaxNodeAction(
            AnalyzeCreation,
            SyntaxKind.ObjectCreationExpression,
            SyntaxKind.ImplicitObjectCreationExpression);
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (!IsSupportedLanguage(creation)
            || creation.Initializer is not null
            || creation.ArgumentList is not { Arguments.Count: 1 } argumentList
            || !IsComparerHashSet(creation, model, cancellationToken)
            || !HasEqualityComparerArgument(argumentList.Arguments[0], model, cancellationToken)
            || LocalTargets.FromCreation(creation, model, cancellationToken) is not { } local
            || BlockScope.GetScope(creation) is not { } scope)
        {
            return;
        }

        if (!IsFilledByLoop(scope, local, model, cancellationToken)
            || !HasOnlyReadUses(scope, local, model, cancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation(), local.Name));
    }

    private static bool IsSupportedLanguage(SyntaxNode node)
    {
        return node.SyntaxTree.Options is CSharpParseOptions parseOptions
               && (int)parseOptions.LanguageVersion >= MinimumLanguageVersion;
    }

    private static bool IsComparerHashSet(
        BaseObjectCreationExpressionSyntax creation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetTypeInfo(creation, cancellationToken).Type is INamedTypeSymbol type
               && string.Equals(type.OriginalDefinition.ToDisplayString(), HashSetTypeName + "<T>", StringComparison.Ordinal);
    }

    private static bool HasEqualityComparerArgument(
        ArgumentSyntax argument,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetTypeInfo(argument.Expression, cancellationToken).Type is { } type
               && type.AllInterfaces.Any(static implemented =>
                   string.Equals(
                       implemented.OriginalDefinition.ToDisplayString(),
                       EqualityComparerTypeName + "<T>",
                       StringComparison.Ordinal));
    }

    /// <summary>
    ///     True when every <c lang="csharp">Add</c> call on the set sits inside a loop and no
    ///     <c lang="csharp">Add</c> call consumes its result. A set whose <c lang="csharp">Add</c>
    ///     result gates control flow is a dedup gate, not a fill loop, and the collection
    ///     expression cannot express it. A set with no loop has nothing to move into the
    ///     collection expression.
    /// </summary>
    private static bool IsFilledByLoop(
        SyntaxNode scope,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var addCount = 0;

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (!IsSetMember(invocation, local, "Add", model, cancellationToken))
            {
                continue;
            }

            if (!LoopContext.IsWithinLoopBeneath(invocation, scope))
            {
                return false;
            }

            if (!IsInsideLambda(invocation, scope) && ConsumesResult(invocation))
            {
                return false;
            }

            addCount++;
        }

        return addCount > 0;
    }

    /// <summary>
    ///     True when the <c lang="csharp">Add</c> result flows anywhere. A statement-level call
    ///     and an assignment to a discard leave the value dead.
    /// </summary>
    private static bool ConsumesResult(InvocationExpressionSyntax invocation)
    {
        return invocation.Parent switch
        {
            ExpressionStatementSyntax => false,
            AssignmentExpressionSyntax { Left: { } left } => IsDiscardTarget(left),
            _ => true
        };
    }

    private static bool IsDiscardTarget(ExpressionSyntax left)
    {
        return left is not IdentifierNameSyntax { Identifier.ValueText: "_" }
               && !left.IsKind(SyntaxKind.DeclarationExpression);
    }

    /// <summary>
    ///     True when a lambda sits between the node and the scope. A deferred Add inside a
    ///     lambda keeps the report, because the lambda may run after the loop.
    /// </summary>
    private static bool IsInsideLambda(SyntaxNode node, SyntaxNode scope)
    {
        for (var current = node.Parent; current is not null && current != scope; current = current.Parent)
        {
            if (current is LambdaExpressionSyntax)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     True when every use of the set is an <c lang="csharp">Add</c> call or a read. An escape
    ///     to another method, a return, or a store into another member keeps the report silent.
    /// </summary>
    private static bool HasOnlyReadUses(
        SyntaxNode scope,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var reference in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (reference.Parent is VariableDeclaratorSyntax
                || !SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(reference, cancellationToken).Symbol,
                    local))
            {
                continue;
            }

            if (reference.Parent is not MemberAccessExpressionSyntax access || access.Expression != reference)
            {
                return false;
            }

            var name = access.Name.Identifier.ValueText;
            var allowed = access.Parent is InvocationExpressionSyntax
                ? string.Equals(name, "Add", StringComparison.Ordinal) || ReadMemberNames.Contains(name)
                : ReadPropertyNames.Contains(name);

            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSetMember(
        InvocationExpressionSyntax invocation,
        ILocalSymbol local,
        string memberName,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return invocation.Expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, memberName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   model.GetSymbolInfo(access.Expression, cancellationToken).Symbol,
                   local);
    }
}
