using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Design;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ImplicitStateMachineCodeFixProvider))]
[Shared]
public sealed class ImplicitStateMachineCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Replace the flag cluster with a state enum";
    private const int MinimumClusterMembers = 2;

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ImplicitStateMachineAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var semanticModel = await context.Document
            .GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);

        if (semanticModel is null
            || !TryBuildUpdatedType(
                root,
                semanticModel,
                diagnostic,
                context.CancellationToken,
                out _))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(ImplicitStateMachineCodeFixProvider),
            cancellationToken => ApplyFixAsync(context.Document, diagnostic, cancellationToken));
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        Diagnostic diagnostic,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);

        if (root is null
            || semanticModel is null
            || !TryBuildUpdatedType(root, semanticModel, diagnostic, cancellationToken, out var updated))
        {
            return document;
        }

        var type = FindType(root, diagnostic);
        return type is null
            ? document
            : document.WithSyntaxRoot(root.ReplaceNode(type, updated));
    }

    private static bool TryBuildUpdatedType(
        SyntaxNode root,
        SemanticModel semanticModel,
        Diagnostic diagnostic,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out TypeDeclarationSyntax? updated)
    {
        updated = null;

        if (!TryReadDiagnostic(diagnostic, out var memberNames)
            || TryGetTypeSymbol(root, semanticModel, diagnostic, cancellationToken) is not { } target
            || !IsSupportedType(target.Type, target.Symbol)
            || !TryResolveMembers(target.Symbol, memberNames, out var members)
            || TryResolveCoWrite(root, semanticModel, diagnostic, members, cancellationToken) is null
            || !TryBuildEnum(target.Symbol, members, out var enumName, out var enumMembers))
        {
            return false;
        }

        var indent = target.Type.Members.Count is 0
            ? "    "
            : FixSyntax.MemberIndentation(target.Type.Members[0]);
        var rewritten = RewriteAllCoWrites(target.Type, semanticModel, members, cancellationToken);
        var method = SyntaxFactory.ParseMemberDeclaration(
            BuildTransitionMethod(enumName, members, indent));
        var enumDeclaration = SyntaxFactory.ParseMemberDeclaration(
            BuildEnum(enumName, enumMembers, indent));

        if (method is null || enumDeclaration is null)
        {
            return false;
        }

        updated = FixSyntax.InsertFieldAsFirstMember(
            FixSyntax.InsertFieldAsFirstMember(rewritten, method),
            enumDeclaration);
        return true;
    }

    private static bool TryReadDiagnostic(Diagnostic diagnostic, out string[] memberNames)
    {
        memberNames = [];

        if (!diagnostic.Properties.TryGetValue("kind", out var kind)
            || !string.Equals(kind, "bool-cluster", StringComparison.Ordinal)
            || !diagnostic.Properties.TryGetValue("members", out var names)
            || names is null
            || names.Length is 0)
        {
            return false;
        }

        memberNames = names.Split(',');
        return memberNames.Length >= MinimumClusterMembers;
    }

    private static (TypeDeclarationSyntax Type, INamedTypeSymbol Symbol)? TryGetTypeSymbol(
        SyntaxNode root,
        SemanticModel semanticModel,
        Diagnostic diagnostic,
        CancellationToken cancellationToken)
    {
        if (FindType(root, diagnostic) is not { } type
            || semanticModel.GetDeclaredSymbol(type, cancellationToken) is not { } symbol)
        {
            return null;
        }

        return (type, symbol);
    }

    private static TypeDeclarationSyntax? FindType(SyntaxNode root, Diagnostic diagnostic)
    {
        return root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
            .FirstAncestorOrSelf<TypeDeclarationSyntax>();
    }

    private static bool IsSupportedType(TypeDeclarationSyntax type, INamedTypeSymbol typeSymbol)
    {
        return type.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax
               && !type.Modifiers.Any(SyntaxKind.PartialKeyword)
               && !typeSymbol.IsGenericType
               && !typeSymbol.IsRecord;
    }

    private static bool TryResolveMembers(
        INamedTypeSymbol typeSymbol,
        string[] memberNames,
        out List<ISymbol> members)
    {
        members = [];

        foreach (var name in memberNames)
        {
            if (FindMember(typeSymbol, name) is not { } member || !IsBoolean(member))
            {
                return false;
            }

            members.Add(member);
        }

        return true;
    }

    private static ISymbol? FindMember(INamedTypeSymbol typeSymbol, string name)
    {
        var candidates = typeSymbol.GetMembers(name);
        if (candidates.Length is not 1)
        {
            return null;
        }

        return candidates[0] switch
        {
            IFieldSymbol field => field,
            IPropertySymbol { SetMethod: not null } property => property,
            _ => null
        };
    }

    private static bool IsBoolean(ISymbol member)
    {
        return member switch
        {
            IFieldSymbol field => field.Type.SpecialType is SpecialType.System_Boolean,
            IPropertySymbol property => property.Type.SpecialType is SpecialType.System_Boolean,
            _ => false
        };
    }

    private static (BlockSyntax Block, StatementSyntax First, StatementSyntax Last,
        List<(ISymbol Member, bool Value)> Assigned)? TryResolveCoWrite(
        SyntaxNode root,
        SemanticModel semanticModel,
        Diagnostic diagnostic,
        List<ISymbol> members,
        CancellationToken cancellationToken)
    {
        if (diagnostic.AdditionalLocations.Count is 0)
        {
            return null;
        }

        var statement = root.FindNode(
                diagnostic.AdditionalLocations[0].SourceSpan,
                getInnermostNodeForTie: true)
            .FirstAncestorOrSelf<ExpressionStatementSyntax>();

        if (statement?.Parent is not BlockSyntax block)
        {
            return null;
        }

        var index = block.Statements.IndexOf(statement);
        if (index < 0)
        {
            return null;
        }

        var assigned = new List<(ISymbol Member, bool Value)>();
        var start = index;
        var end = index;

        for (var current = index; current >= 0; current--)
        {
            if (!TryReadAssignment(block.Statements[current], semanticModel, members, cancellationToken, out var item))
            {
                break;
            }

            assigned.Insert(0, item);
            start = current;
        }

        for (var current = index + 1; current < block.Statements.Count; current++)
        {
            if (!TryReadAssignment(block.Statements[current], semanticModel, members, cancellationToken, out var item))
            {
                break;
            }

            assigned.Add(item);
            end = current;
        }

        return IsCoWrite(assigned)
            ? (block, block.Statements[start], block.Statements[end], assigned)
            : null;
    }

    private static bool IsCoWrite(List<(ISymbol Member, bool Value)> assigned)
    {
        var distinct = assigned.Select(static item => item.Member.Name).Distinct(StringComparer.Ordinal).Count();
        var trueCount = assigned.Count(static item => item.Value);

        return distinct >= MinimumClusterMembers && trueCount <= 1;
    }

    private static bool TryReadAssignment(
        StatementSyntax statement,
        SemanticModel semanticModel,
        List<ISymbol> members,
        CancellationToken cancellationToken,
        out (ISymbol Member, bool Value) assigned)
    {
        assigned = default;

        if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax literalAssignment }
            || !literalAssignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
            || literalAssignment.Right is not LiteralExpressionSyntax literal
            || !literal.IsKind(SyntaxKind.TrueLiteralExpression)
               && !literal.IsKind(SyntaxKind.FalseLiteralExpression)
            || semanticModel.GetSymbolInfo(literalAssignment.Left, cancellationToken).Symbol is not { } target)
        {
            return false;
        }

        foreach (var member in members)
        {
            if (SymbolEqualityComparer.Default.Equals(member, target))
            {
                assigned = (member, literal.IsKind(SyntaxKind.TrueLiteralExpression));
                return true;
            }
        }

        return false;
    }

    private static bool TryBuildEnum(
        INamedTypeSymbol typeSymbol,
        List<ISymbol> members,
        out string enumName,
        out string[] enumMembers)
    {
        var name = typeSymbol.Name + "State";
        enumName = name;
        enumMembers = [];

        if (members.Exists(member => string.Equals(member.Name, name, StringComparison.Ordinal)))
        {
            return false;
        }

        var names = new List<string> { "None" };

        foreach (var member in members)
        {
            var stateName = StripStatePrefix(member.Name);
            if (string.Equals(stateName, "None", StringComparison.Ordinal)
                || names.Contains(stateName, StringComparer.Ordinal))
            {
                return false;
            }

            names.Add(stateName);
        }

        enumMembers = [.. names];
        return true;
    }

    private static string StripStatePrefix(string name)
    {
        var candidate = name.TrimStart('_');

        foreach (var prefix in new[] { "Is", "Has", "Can", "Should" })
        {
            if (candidate.Length > prefix.Length
                && candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && char.IsUpper(candidate[prefix.Length]))
            {
                return candidate.Substring(prefix.Length);
            }
        }

        return candidate;
    }

    private static TypeDeclarationSyntax RewriteAllCoWrites(
        TypeDeclarationSyntax type,
        SemanticModel semanticModel,
        List<ISymbol> members,
        CancellationToken cancellationToken)
    {
        var edits = new List<(BlockSyntax Block, int First, int Last, string StateName)>();

        foreach (var block in type.DescendantNodes().OfType<BlockSyntax>())
        {
            if (!SyntaxBoundary.IsInsideNestedFunction(block, type))
            {
                CollectCoWriteRuns(block, semanticModel, members, edits, cancellationToken);
            }
        }

        var enumName = type.Identifier.ValueText + "State";
        var originals = new List<BlockSyntax>();
        var rewritten = new List<BlockSyntax>();

        foreach (var group in edits.GroupBy(static edit => edit.Block))
        {
            originals.Add(group.Key);
            rewritten.Add(RewriteBlock(group.Key, [.. group], enumName));
        }

        return type.ReplaceNodes(
            originals,
            (original, _) => FindReplacement(originals, rewritten, original));
    }

    private static SyntaxNode FindReplacement(
        List<BlockSyntax> originals,
        List<BlockSyntax> rewritten,
        SyntaxNode original)
    {
        for (var i = 0; i < originals.Count; i++)
        {
            if (ReferenceEquals(originals[i], original))
            {
                return rewritten[i];
            }
        }

        return original;
    }

    private static void CollectCoWriteRuns(
        BlockSyntax block,
        SemanticModel semanticModel,
        List<ISymbol> members,
        List<(BlockSyntax Block, int First, int Last, string StateName)> edits,
        CancellationToken cancellationToken)
    {
        for (var i = 0; i < block.Statements.Count;)
        {
            if (!TryReadAssignment(block.Statements[i], semanticModel, members, cancellationToken, out _))
            {
                i++;
                continue;
            }

            var start = i;
            var assigned = new List<(ISymbol Member, bool Value)>();

            while (i < block.Statements.Count
                   && TryReadAssignment(block.Statements[i], semanticModel, members, cancellationToken, out var next))
            {
                assigned.Add(next);
                i++;
            }

            if (IsCoWrite(assigned))
            {
                edits.Add((block, start, i - 1, ResolveStateName(assigned)));
            }
        }
    }

    private static string ResolveStateName(List<(ISymbol Member, bool Value)> assigned)
    {
        string? stateName = null;
        var trueCount = 0;

        foreach (var (member, value) in assigned)
        {
            if (value)
            {
                trueCount++;
                stateName = StripStatePrefix(member.Name);
            }
        }

        return trueCount is 1 && stateName is not null ? stateName : "None";
    }

    private static BlockSyntax RewriteBlock(
        BlockSyntax block,
        (BlockSyntax Block, int First, int Last, string StateName)[] edits,
        string enumName)
    {
        var ordered = edits.OrderBy(static edit => edit.First).ToArray();
        var updated = new List<StatementSyntax>(block.Statements.Count);
        var index = 0;
        var editIndex = 0;

        while (index < block.Statements.Count)
        {
            if (editIndex < ordered.Length && ordered[editIndex].First == index)
            {
                updated.Add(SyntaxFactory.ParseStatement($"TransitionTo({enumName}.{ordered[editIndex].StateName});")
                    .WithLeadingTrivia(block.Statements[ordered[editIndex].First].GetLeadingTrivia())
                    .WithTrailingTrivia(block.Statements[ordered[editIndex].Last].GetTrailingTrivia()));
                index = ordered[editIndex].Last + 1;
                editIndex++;
                continue;
            }

            updated.Add(block.Statements[index]);
            index++;
        }

        return block.WithStatements(SyntaxFactory.List(updated));
    }

    private static string BuildEnum(string enumName, string[] members, string indent)
    {
        var lines = new List<string> { $"private enum {enumName}", "{" };

        for (var i = 0; i < members.Length; i++)
        {
            lines.Add(i == members.Length - 1 ? $"    {members[i]}" : $"    {members[i]},");
        }

        lines.Add("}");
        return IndentAfterFirst(lines, indent);
    }

    private static string BuildTransitionMethod(string enumName, List<ISymbol> members, string indent)
    {
        var lines = new List<string> { $"private void TransitionTo({enumName} state)", "{" };

        foreach (var member in members)
        {
            lines.Add($"    {member.Name} = state == {enumName}.{StripStatePrefix(member.Name)};");
        }

        lines.Add("}");
        return IndentAfterFirst(lines, indent);
    }

    private static string IndentAfterFirst(List<string> lines, string indent)
    {
        for (var i = 1; i < lines.Count; i++)
        {
            lines[i] = indent + lines[i];
        }

        return string.Join("\n", lines);
    }
}
