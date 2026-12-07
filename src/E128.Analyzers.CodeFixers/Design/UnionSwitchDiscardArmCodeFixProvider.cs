using System.Collections.Immutable;
using System.Composition;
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
        ["E128220"];

    /// <inheritdoc />
    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (FindSwitch(root, diagnostic.Location) is not { } target)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null)
        {
            return;
        }

        var caseTypes = CaseTypes(GoverningType(model, target, context.CancellationToken), model.Compilation);
        if (caseTypes.IsEmpty)
        {
            return;
        }

        var newRoot = BuildRoot(root, target, caseTypes, model, context.CancellationToken);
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

    private static (DiscardPatternSyntax Pattern, SwitchExpressionSyntax? Expression, SwitchStatementSyntax? Statement)? FindSwitch(
        SyntaxNode root,
        Location location)
    {
        if (root.FindNode(location.SourceSpan, getInnermostNodeForTie: true) is not DiscardPatternSyntax pattern
            || pattern.Parent is SwitchExpressionArmSyntax { WhenClause: not null }
                or CasePatternSwitchLabelSyntax { WhenClause: not null })
        {
            return null;
        }

        var expressionSwitch = pattern.FirstAncestorOrSelf<SwitchExpressionSyntax>();
        var statementSwitch = pattern.FirstAncestorOrSelf<SwitchStatementSyntax>();
        if (expressionSwitch is null && statementSwitch is null)
        {
            return null;
        }

        return (pattern, expressionSwitch, statementSwitch);
    }

    private static SyntaxNode? BuildRoot(
        SyntaxNode root,
        (DiscardPatternSyntax Pattern, SwitchExpressionSyntax? Expression, SwitchStatementSyntax? Statement) target,
        ImmutableArray<ITypeSymbol> caseTypes,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var missing = MissingCaseTypes(caseTypes, target.Expression, target.Statement, model, cancellationToken);

        return target.Expression is not null
            ? WithMissingArms(root, target.Expression, target.Pattern, missing, model)
            : WithMissingLabels(root, target.Pattern, missing, model);
    }

    private static ITypeSymbol? GoverningType(
        SemanticModel model,
        (DiscardPatternSyntax Pattern, SwitchExpressionSyntax? Expression, SwitchStatementSyntax? Statement) target,
        CancellationToken cancellationToken)
    {
        var receiver = target.Expression?.GoverningExpression ?? target.Statement?.Expression;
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
    ///     returns empty on a host that lacks it. A closed hierarchy lists the leaves declared in
    ///     this compilation, because the closed modifier forbids a leaf elsewhere.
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

        return type is INamedTypeSymbol named && ClosedHierarchy.IsClosed(named)
            ? ClosedLeaves(named, compilation)
            : [];
    }

    private static ImmutableArray<ITypeSymbol> ClosedLeaves(INamedTypeSymbol closed, Compilation compilation)
    {
        var all = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        CollectTypes(compilation.Assembly.GlobalNamespace, all);
        var types = all.ToImmutable();

        var leave = ImmutableArray.CreateBuilder<ITypeSymbol>();
        foreach (var candidate in types)
        {
            if (SymbolEqualityComparer.Default.Equals(candidate, closed) || !DerivesFrom(candidate, closed))
            {
                continue;
            }

            if (!HasDerivedType(candidate, types))
            {
                leave.Add(candidate);
            }
        }

        return leave.ToImmutable();
    }

    private static void CollectTypes(INamespaceOrTypeSymbol scope, ImmutableArray<INamedTypeSymbol>.Builder types)
    {
        foreach (var member in scope.GetMembers())
        {
            if (member is INamespaceSymbol @namespace)
            {
                CollectTypes(@namespace, types);
            }
            else if (member is INamedTypeSymbol type)
            {
                types.Add(type);
                CollectTypes(type, types);
            }
        }
    }

    private static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasDerivedType(INamedTypeSymbol type, ImmutableArray<INamedTypeSymbol> all)
    {
        foreach (var candidate in all)
        {
            if (DerivesFrom(candidate, type))
            {
                return true;
            }
        }

        return false;
    }

    private static ImmutableArray<ITypeSymbol> MissingCaseTypes(
        ImmutableArray<ITypeSymbol> caseTypes,
        SwitchExpressionSyntax? expressionSwitch,
        SwitchStatementSyntax? statementSwitch,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var covered = CoveredTypes(expressionSwitch, statementSwitch, model, cancellationToken);
        var missing = ImmutableArray.CreateBuilder<ITypeSymbol>();

        foreach (var caseType in caseTypes)
        {
            if (!covered.Contains(caseType))
            {
                missing.Add(caseType);
            }
        }

        return missing.ToImmutable();
    }

    private static ImmutableHashSet<ITypeSymbol> CoveredTypes(
        SwitchExpressionSyntax? expressionSwitch,
        SwitchStatementSyntax? statementSwitch,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var covered = ImmutableHashSet.CreateBuilder<ITypeSymbol>(SymbolEqualityComparer.Default);

        if (expressionSwitch is not null)
        {
            foreach (var arm in expressionSwitch.Arms)
            {
                AddPatternType(arm.Pattern, covered, model, cancellationToken);
            }
        }

        if (statementSwitch is not null)
        {
            AddLabelTypes(statementSwitch, covered, model, cancellationToken);
        }

        return covered.ToImmutable();
    }

    private static void AddLabelTypes(
        SwitchStatementSyntax switchStatement,
        ImmutableHashSet<ITypeSymbol>.Builder covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var section in switchStatement.Sections)
        {
            foreach (var label in section.Labels)
            {
                if (label is CasePatternSwitchLabelSyntax typed)
                {
                    AddPatternType(typed.Pattern, covered, model, cancellationToken);
                }
                else if (label is CaseSwitchLabelSyntax constant
                         && model.GetTypeInfo(constant.Value, cancellationToken).Type is { } type)
                {
                    _ = covered.Add(type);
                }
            }
        }
    }

    private static void AddPatternType(
        PatternSyntax pattern,
        ImmutableHashSet<ITypeSymbol>.Builder covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var type = pattern switch
        {
            ConstantPatternSyntax constant => model.GetTypeInfo(constant.Expression, cancellationToken).Type,
            DeclarationPatternSyntax declaration => model.GetTypeInfo(declaration.Type, cancellationToken).Type,
            TypePatternSyntax typePattern => model.GetTypeInfo(typePattern.Type, cancellationToken).Type,
            _ => null
        };

        if (type is null)
        {
            return;
        }

        _ = covered.Add(type);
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
            var arm = CreateArm(caseType, discardArm, model, pattern.SpanStart);
            if (arm is null)
            {
                return null;
            }

            arms = arms.Insert(index, arm);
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
            if (typeName.Length is 0)
            {
                return null;
            }

            var label = SyntaxFactory.CaseSwitchLabel(SyntaxFactory.ParseExpression(typeName)).WithLeadingTrivia(discardLabel.GetLeadingTrivia());
            labels = labels.Insert(index, label);
            index++;
        }

        return root.ReplaceNode(section, section.WithLabels(labels));
    }

    private static SwitchExpressionArmSyntax? CreateArm(
        ITypeSymbol caseType,
        SwitchExpressionArmSyntax discardArm,
        SemanticModel model,
        int position)
    {
        var typeName = caseType.ToMinimalDisplayString(model, position);
        if (typeName.Length is 0)
        {
            return null;
        }

        return SyntaxFactory.SwitchExpressionArm(
                SyntaxFactory.ConstantPattern(SyntaxFactory.ParseExpression(typeName)),
                discardArm.Expression.WithoutTrivia())
            .WithLeadingTrivia(discardArm.GetLeadingTrivia());
    }

    private static ConstantPatternSyntax NullPattern(DiscardPatternSyntax pattern)
    {
        return SyntaxFactory.ConstantPattern(
                SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression))
            .WithTriviaFrom(pattern);
    }
}
