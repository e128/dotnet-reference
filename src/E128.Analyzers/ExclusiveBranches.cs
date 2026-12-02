using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers;

internal static class ExclusiveBranches
{
    private const int ThenRegion = 1;
    private const int ElseRegion = 2;

    /// <summary>
    ///     True when one node sits in one branch and the other node sits in a different branch of the
    ///     same <c lang="csharp">if</c>, or in a different section of the same
    ///     <c lang="csharp">switch</c>, so the two never run in one pass of that statement. A
    ///     <c lang="csharp">goto case</c> or <c lang="csharp">goto default</c> that belongs to the switch, or a
    ///     <c lang="csharp">goto</c> whose label sits in another section, can run several sections in one pass.
    ///     A loop or a backward <c lang="csharp">goto</c> that re-enters the statement starts a new pass.
    /// </summary>
    internal static bool Are(SyntaxNode first, SyntaxNode second)
    {
        foreach (var scope in first.Ancestors().Where(static ancestor => ancestor is IfStatementSyntax or SwitchStatementSyntax))
        {
            var firstRegion = RegionOf(scope, first);
            var secondRegion = RegionOf(scope, second);

            if (firstRegion > 0 && secondRegion > 0 && firstRegion != secondRegion && !CanRunBothRegions(scope))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CanRunBothRegions(SyntaxNode scope)
    {
        return scope.DescendantNodes().OfType<GotoStatementSyntax>().Any(statement =>
            statement.IsKind(SyntaxKind.GotoStatement)
                ? CrossesRegions(scope, statement)
                : ReferenceEquals(scope, statement.Ancestors().OfType<SwitchStatementSyntax>().First()));
    }

    private static bool CrossesRegions(SyntaxNode scope, GotoStatementSyntax statement)
    {
        if (statement.Expression is not IdentifierNameSyntax target)
        {
            return false;
        }

        var owner = OwnerOf(statement);
        var label = scope.DescendantNodes().OfType<LabeledStatementSyntax>().FirstOrDefault(candidate =>
            string.Equals(candidate.Identifier.ValueText, target.Identifier.ValueText, StringComparison.Ordinal)
            && ReferenceEquals(OwnerOf(candidate), owner));

        if (label is null)
        {
            return false;
        }

        var gotoRegion = RegionOf(scope, statement);
        var labelRegion = RegionOf(scope, label);

        return gotoRegion > 0 && labelRegion > 0 && gotoRegion != labelRegion;
    }

    private static SyntaxNode? OwnerOf(SyntaxNode node)
    {
        return node.Ancestors().FirstOrDefault(static ancestor =>
            ancestor is AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax
                or AccessorDeclarationSyntax
                or MemberDeclarationSyntax);
    }

    private static int RegionOf(SyntaxNode scope, SyntaxNode node)
    {
        if (scope is IfStatementSyntax ifStatement)
        {
            if (ifStatement.Statement.Span.Contains(node.Span))
            {
                return ThenRegion;
            }

            return ifStatement.Else is { } elseClause && elseClause.Span.Contains(node.Span) ? ElseRegion : 0;
        }

        var sections = ((SwitchStatementSyntax)scope).Sections;

        for (var i = 0; i < sections.Count; i++)
        {
            if (sections[i].Span.Contains(node.Span))
            {
                return i + 1;
            }
        }

        return 0;
    }
}
