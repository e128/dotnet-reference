using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Design;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnionSwitchDiscardArmCodeFixProvider))]
[Shared]
public sealed class UnionSwitchDiscardArmCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Replace the discard arm with a null arm (SS019 expects a default label)";

    private static readonly PropertyInfo? UnionCaseTypesProperty =
        typeof(ITypeSymbol).GetProperty("UnionCaseTypes", BindingFlags.Public | BindingFlags.Instance);

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [UnionRuleIds.UnionSwitchDiscardArm];

    /// <inheritdoc />
    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (FindDiscard(root, diagnostic.Location) is not { } discard || SwitchOf(discard) is not { } switchNode)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null)
        {
            return;
        }

        var caseTypes = CaseTypes(GoverningType(model, switchNode, context.CancellationToken), model.Compilation);
        if (caseTypes.IsEmpty
            || !TryGetMissingCaseTypes(caseTypes, switchNode, model, context.CancellationToken, out var missing))
        {
            return;
        }

        var newRoot = switchNode is SwitchExpressionSyntax switchExpression
            ? WithMissingArms(root, switchExpression, discard, missing, model)
            : WithMissingLabels(root, discard, missing, model);
        if (newRoot is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(UnionSwitchDiscardArmCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static DiscardPatternSyntax? FindDiscard(SyntaxNode root, Location location)
    {
        if (root.FindNode(location.SourceSpan, getInnermostNodeForTie: true) is not DiscardPatternSyntax pattern
            || pattern.Parent is SwitchExpressionArmSyntax { WhenClause: not null }
                or CasePatternSwitchLabelSyntax { WhenClause: not null })
        {
            return null;
        }

        return pattern;
    }

    private static SyntaxNode? SwitchOf(DiscardPatternSyntax pattern)
    {
        return pattern.Parent switch
        {
            SwitchExpressionArmSyntax { Parent: SwitchExpressionSyntax switchExpression } => switchExpression,
            CasePatternSwitchLabelSyntax { Parent: SwitchSectionSyntax { Parent: SwitchStatementSyntax switchStatement } } =>
                switchStatement,
            _ => null
        };
    }

    private static ITypeSymbol? GoverningType(
        SemanticModel model,
        SyntaxNode switchNode,
        CancellationToken cancellationToken)
    {
        var receiver = switchNode switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression.GoverningExpression,
            SwitchStatementSyntax switchStatement => switchStatement.Expression,
            _ => null
        };

        if (receiver is null)
        {
            return null;
        }

        var type = model.GetTypeInfo(receiver, cancellationToken).Type;
        return type is null ? null : TypeSymbols.UnwrapNullable(type);
    }

    /// <summary>
    ///     The case list for a union comes from the compiler, which exposes it on
    ///     <c lang="csharp">ITypeSymbol.UnionCaseTypes</c>. The fixer assembly compiles against the
    ///     5.9 band, where that member does not exist, so the read goes through reflection and
    ///     returns empty on a host that lacks it. A closed hierarchy lists the direct descendants
    ///     of the closed type, declared in this compilation, because the closed modifier forbids a
    ///     direct descendant elsewhere. A descendant that is itself closed gives way to its own
    ///     direct descendants. A descendant that is not closed is a case type, even when it has
    ///     further derived types.
    /// </summary>
    private static ImmutableArray<ITypeSymbol> CaseTypes(ITypeSymbol? type, Compilation compilation)
    {
        if (type is null)
        {
            return [];
        }

        if (type.IsUnion)
        {
            return UnionCaseTypesProperty?.GetValue(type) is ImmutableArray<ITypeSymbol> cases ? cases : [];
        }

        return type is INamedTypeSymbol named && !named.IsGenericType && ClosedHierarchy.IsClosed(named)
            ? ClosedCases(named, compilation)
            : [];
    }

    private static ImmutableArray<ITypeSymbol> ClosedCases(INamedTypeSymbol closed, Compilation compilation)
    {
        var derivedByBase = new Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        CollectDerivedTypes(compilation.Assembly.GlobalNamespace, derivedByBase);

        var cases = ImmutableArray.CreateBuilder<ITypeSymbol>();
        return TryExpandClosed(closed, derivedByBase, cases) ? cases.ToImmutable() : [];
    }

    private static bool TryExpandClosed(
        INamedTypeSymbol closed,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> derivedByBase,
        ImmutableArray<ITypeSymbol>.Builder cases)
    {
        if (!derivedByBase.TryGetValue(closed, out var children))
        {
            return true;
        }

        foreach (var child in children)
        {
            if (child.IsGenericType)
            {
                return false;
            }

            if (!ClosedHierarchy.IsClosed(child))
            {
                cases.Add(child);
            }
            else if (!TryExpandClosed(child, derivedByBase, cases))
            {
                return false;
            }
        }

        return true;
    }

    private static void CollectDerivedTypes(
        INamespaceOrTypeSymbol scope,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> derivedByBase)
    {
        foreach (var member in scope.GetMembers())
        {
            if (member is INamespaceSymbol @namespace)
            {
                CollectDerivedTypes(@namespace, derivedByBase);
            }
            else if (member is INamedTypeSymbol type)
            {
                AddDerived(type, derivedByBase);
                CollectDerivedTypes(type, derivedByBase);
            }
        }
    }

    private static void AddDerived(
        INamedTypeSymbol type,
        Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> derivedByBase)
    {
        if (type.BaseType is not { } baseType)
        {
            return;
        }

        var key = baseType.OriginalDefinition;
        if (!derivedByBase.TryGetValue(key, out var children))
        {
            children = [];
            derivedByBase[key] = children;
        }

        children.Add(type);
    }

    private static bool TryGetMissingCaseTypes(
        ImmutableArray<ITypeSymbol> caseTypes,
        SyntaxNode switchNode,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ImmutableArray<ITypeSymbol> missing)
    {
        missing = [];
        var covered = new List<ITypeSymbol>();
        if (!TryCollectCovered(switchNode, covered, model, cancellationToken))
        {
            return false;
        }

        missing = [.. caseTypes.Where(caseType => !covered.Exists(armType => IsSubsumedBy(caseType, armType)))];
        return true;
    }

    private static bool IsSubsumedBy(ITypeSymbol caseType, ITypeSymbol armType)
    {
        for (var current = caseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, armType))
            {
                return true;
            }
        }

        return caseType.AllInterfaces.Any(@interface => SymbolEqualityComparer.Default.Equals(@interface, armType));
    }

    private static bool TryCollectCovered(
        SyntaxNode switchNode,
        List<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        switch (switchNode)
        {
            case SwitchExpressionSyntax switchExpression:
                return switchExpression.Arms.All(arm =>
                    arm.WhenClause is not null || TryAddPattern(arm.Pattern, covered, model, cancellationToken));
            case SwitchStatementSyntax switchStatement:
                return switchStatement.Sections
                    .SelectMany(static section => section.Labels)
                    .All(label => TryAddLabel(label, covered, model, cancellationToken));
            default:
                return false;
        }
    }

    private static bool TryAddLabel(
        SwitchLabelSyntax label,
        List<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return label switch
        {
            CasePatternSwitchLabelSyntax typed =>
                typed.WhenClause is not null || TryAddPattern(typed.Pattern, covered, model, cancellationToken),
            CaseSwitchLabelSyntax constant => TryAddConstant(constant.Value, covered, model, cancellationToken),
            _ => true
        };
    }

    private static bool TryAddPattern(
        PatternSyntax pattern,
        List<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        switch (pattern)
        {
            case DiscardPatternSyntax:
                return true;
            case ParenthesizedPatternSyntax parenthesized:
                return TryAddPattern(parenthesized.Pattern, covered, model, cancellationToken);
            case BinaryPatternSyntax binary when binary.IsKind(SyntaxKind.OrPattern):
                return TryAddPattern(binary.Left, covered, model, cancellationToken)
                       && TryAddPattern(binary.Right, covered, model, cancellationToken);
            case TypePatternSyntax typePattern:
                return TryAddType(typePattern.Type, covered, model, cancellationToken);
            case DeclarationPatternSyntax declaration:
                return TryAddType(declaration.Type, covered, model, cancellationToken);
            case ConstantPatternSyntax constant:
                return TryAddConstant(constant.Expression, covered, model, cancellationToken);
            default:
                return false;
        }
    }

    private static bool TryAddType(
        TypeSyntax type,
        List<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetTypeInfo(type, cancellationToken).Type is not { } symbol)
        {
            return true;
        }

        covered.Add(symbol);
        return true;
    }

    private static bool TryAddConstant(
        ExpressionSyntax expression,
        List<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(expression, cancellationToken).Symbol is not ITypeSymbol symbol)
        {
            return true;
        }

        covered.Add(symbol);
        return true;
    }

    private static SyntaxNode? WithMissingArms(
        SyntaxNode root,
        SwitchExpressionSyntax switchExpression,
        DiscardPatternSyntax pattern,
        ImmutableArray<ITypeSymbol> missing,
        SemanticModel model)
    {
        if (pattern.Parent is not SwitchExpressionArmSyntax discardArm)
        {
            return null;
        }

        var arms = switchExpression.Arms;
        var index = arms.IndexOf(discardArm);
        arms = arms.Replace(discardArm, discardArm.WithPattern(NullPattern(pattern)));

        foreach (var caseType in missing)
        {
            arms = arms.Insert(index, CreateArm(caseType, discardArm, model, pattern.SpanStart));
            index++;
        }

        return root.ReplaceNode(switchExpression, switchExpression.WithArms(arms));
    }

    private static SyntaxNode? WithMissingLabels(
        SyntaxNode root,
        DiscardPatternSyntax pattern,
        ImmutableArray<ITypeSymbol> missing,
        SemanticModel model)
    {
        if (pattern.Parent is not CasePatternSwitchLabelSyntax discardLabel
            || discardLabel.Parent is not SwitchSectionSyntax section)
        {
            return null;
        }

        var labels = section.Labels;
        var index = labels.IndexOf(discardLabel);
        labels = labels.Replace(discardLabel, discardLabel.WithPattern(NullPattern(pattern)));

        foreach (var caseType in missing)
        {
            var typeName = caseType.ToMinimalDisplayString(model, pattern.SpanStart);
            var label = SyntaxFactory.CaseSwitchLabel(SyntaxFactory.ParseExpression(typeName))
                .WithLeadingTrivia(Indentation(discardLabel));
            labels = labels.Insert(index, label);
            index++;
        }

        return root.ReplaceNode(section, section.WithLabels(labels));
    }

    private static SwitchExpressionArmSyntax CreateArm(
        ITypeSymbol caseType,
        SwitchExpressionArmSyntax discardArm,
        SemanticModel model,
        int position)
    {
        var typeName = caseType.ToMinimalDisplayString(model, position);

        return SyntaxFactory.SwitchExpressionArm(
                SyntaxFactory.ConstantPattern(SyntaxFactory.ParseExpression(typeName)),
                discardArm.Expression.WithoutTrivia())
            .WithLeadingTrivia(Indentation(discardArm));
    }

    private static SyntaxTriviaList Indentation(SyntaxNode node)
    {
        var whitespace = new List<SyntaxTrivia>();
        foreach (var trivia in node.GetLeadingTrivia().Reverse())
        {
            if (!trivia.IsKind(SyntaxKind.WhitespaceTrivia))
            {
                break;
            }

            whitespace.Insert(0, trivia);
        }

        return SyntaxFactory.TriviaList(whitespace);
    }

    private static ConstantPatternSyntax NullPattern(DiscardPatternSyntax pattern)
    {
        return SyntaxFactory.ConstantPattern(
                SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression))
            .WithTriviaFrom(pattern);
    }
}
