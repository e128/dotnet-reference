using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     A method whose body only strips conversions is a copy of an OperationUnwrapper method. The
///     copies went by many names, and each picked its own conversion filter. The name ban missed
///     every rename, so this gate reads the shape: a conversion loop that only reassigns, then a
///     return.
/// </summary>
public sealed class ConversionWalkTests
{
    private const string Owner = "OperationUnwrapper.cs";

    [Fact]
    [Trait("Category", "CI")]
    public void NoConversionWalkOutsideOperationUnwrapper()
    {
        var offenders = SourceSyntax.Parse("E128.Analyzers", TestContext.Current.CancellationToken)
            .Where(static source => !source.DisplayName.EndsWith(Owner, StringComparison.Ordinal))
            .SelectMany(static source => ConversionWalks(source.Root).Select(name => source.DisplayName + ": " + name))
            .ToArray();

        Assert.True(
            offenders.Length is 0,
            "Call an OperationUnwrapper method instead of a private conversion walk:" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ConversionWalks_FindsARenamedCopy()
    {
        var root = CSharpSyntaxTree.ParseText(
            """
            class C
            {
                private static IOperation StripCasts(IOperation o) { while (o is IConversionOperation c) o = c.Operand; return o; }
                internal static IOperation Peel(IOperation o) { var x = o; while (x is IConversionOperation { IsImplicit: true } c) { x = c.Operand; } return x; }
                private static bool Predicate(IOperation o) { while (o is IConversionOperation c) { if (!c.IsImplicit) { return false; } o = c.Operand; } return true; }
            }
            """,
            cancellationToken: TestContext.Current.CancellationToken).GetRoot(TestContext.Current.CancellationToken);

        Assert.Equal(["StripCasts", "Peel"], ConversionWalks(root));
    }

    private static List<string> ConversionWalks(SyntaxNode root)
    {
        var names = new List<string>(capacity: 2);
        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (method.Body is { Statements: { Count: >= 2 and <= 3 } statements }
                && statements[^1] is ReturnStatementSyntax
                && statements[^2] is WhileStatementSyntax loop
                && IsConversionTest(loop.Condition)
                && IsSingleAssignment(loop.Statement))
            {
                names.Add(method.Identifier.ValueText);
            }
        }

        return names;
    }

    private static bool IsConversionTest(ExpressionSyntax condition)
    {
        return condition is IsPatternExpressionSyntax pattern
               && pattern.Pattern.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
                   .Any(static name => string.Equals(name.Identifier.ValueText, "IConversionOperation", StringComparison.Ordinal));
    }

    private static bool IsSingleAssignment(StatementSyntax body)
    {
        var statement = body is BlockSyntax { Statements.Count: 1 } block ? block.Statements[0] : body;
        return statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax };
    }
}
