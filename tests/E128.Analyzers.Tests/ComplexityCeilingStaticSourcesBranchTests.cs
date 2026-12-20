using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;
using static E128.Analyzers.Tests.ComplexityCeilingTestHarness;

namespace E128.Analyzers.Tests;

public sealed class ComplexityCeilingStaticSourcesBranchTests
{
    private const string StaticFieldTemplate = """
        class C
        {
            private static readonly string[] Names = $INIT;

            void M(string[] items)
            {
                foreach (var item in items)
                {
                    foreach (var name in Names)
                    {
                        _ = item + name;
                    }
                }
            }
        }
        """;

    private const string ClaimTemplate = """
        using System.Collections.Generic;

        class Node
        {
            public List<Node> Children { get; } = new();
            public Node Parent { get; set; }
        }

        class C
        {
            void Walk(Node start, List<string> output)
            {
                var claimed = new $SET();
                var node = start;

                while (node != null)
                {
                    if (!claimed.Add($ARG))
                    {
                        $EXIT
                    }

                    foreach (var child in node.Children)
                    {
                        output.Add(child.ToString());
                    }

                    node = node.Parent;
                }
            }
        }
        $EXTRA
        """;

    private const string CustomSetClass = """
        class NodeLog
        {
            public bool Add(Node node) => node is not null;
        }
        """;

    private static string BuildClaim(string set, string arg, string exit, string extra = "")
    {
        return new System.Text.StringBuilder(ClaimTemplate)
            .Replace("$SET", set)
            .Replace("$ARG", arg)
            .Replace("$EXIT", exit)
            .Replace("$EXTRA", extra).ToString();
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Loop_Silent_WhenTheFixedStaticLengthIsTheLeftOperandOfTheBound()
    {
        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(
            """
            class C
            {
                private static readonly string[] Names = { "a", "b" };

                void M(string[] items)
                {
                    foreach (var item in items)
                    {
                        for (var i = 0; Names.Length > i; i++)
                        {
                            _ = item + Names[i];
                        }
                    }
                }
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("new string[] { \"a\", \"b\" }")]
    [InlineData("new[] { \"a\", \"b\" }")]
    [InlineData("[\"a\", \"b\"]")]
    public Task Loop_Silent_WhenTheStaticArrayInitializerListsItsElements(string initializer)
    {
        var code = StaticFieldTemplate.Replace("$INIT", initializer, StringComparison.Ordinal);

        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(code);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("continue;")]
    [InlineData("return;")]
    public Task Loop_Silent_WhenTheFailedAddLeavesTheIteration(string exit)
    {
        var code = BuildClaim("HashSet<Node>", "node", exit);

        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Loop_Silent_WhenTheClaimSetIsASortedSet()
    {
        var code = BuildClaim("SortedSet<Node>", "node", "break;");

        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Loop_Flagged_WhenTheFailedAddDoesNotLeaveTheIteration()
    {
        var code = BuildClaim("HashSet<Node>", "node", "output.Add(\"seen\");");

        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(code, Warning(23, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Loop_Flagged_WhenTheAddReceiverIsNotASet()
    {
        var code = BuildClaim("NodeLog", "node", "break;", CustomSetClass);

        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(code, Warning(23, 13));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Loop_Flagged_WhenTheClaimedValueIsAPropertyRead()
    {
        var code = BuildClaim("HashSet<Node>", "node.Parent", "break;");

        return AnalyzerTestRunner.VerifyAsync<ComplexityCeilingAnalyzer>(code, Warning(23, 13));
    }
}
