using System;
using System.Linq;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReceiverAssignmentsAnchorShapeTests
{
    private const string Template = """
                                    class Item
                                    {
                                        public int Count { get; set; }
                                        public int Mark { get; set; }
                                        public static int Shared { get; set; }
                                        public Item Field;
                                        public int this[int index] { get => index; set { } }
                                        static Item slot;
                                        static Item holder = new Item();
                                        MEMBERS
                                        static void Use(Item item) { }
                                        void M(Item other) { BODY }
                                    }
                                    """;

    [Theory]
    [InlineData("", "var item = new Item { Field = { Count = 1, Mark = 2 } };", "Mark", "Count=1|Mark=2")]
    [InlineData("", "Use(new Item { Count = 1, Mark = 2 });", "Mark", "Count=1|Mark=2")]
    [InlineData("static Item Holder = slot = new Item { Count = 1, Mark = 2 };", "", "Mark", "Count=1|Mark=2")]
    [InlineData("", "Field = null; Count = 1;", "Field", "")]
    [InlineData("", "Shared = 1;", "Shared", "")]
    [InlineData("static int v = (holder.Mark = 2);", "", "holder.Mark", "")]
    [Trait("Category", "CI")]
    public void Find_ReturnsOnlyTheSiblingsWhenNoBlockReceiverIsAvailable(
        string members, string body, string anchor, string expected)
    {
        Assert.Equal(expected, Run(members, body, anchor));
    }

    [Theory]
    [InlineData("var item = new Item(); Use(item); item.Field = null; other.Count = 5; item.Count = 1; item.Mark = 2;", "item.Mark", "Count=1")]
    [InlineData("var item = new Item(); item[0] = 4; item[1] = 5; item.Mark = 2;", "item.Mark", "this[]=4|this[]=5")]
    [InlineData("var item = new Item { [0] = 4, Mark = 2 };", "Mark", "Mark=2|this[]=4")]
    [Trait("Category", "CI")]
    public void Find_SkipsBlockStatementsThatAreNotMatchingPropertyAssignments(string body, string anchor, string expected)
    {
        Assert.Equal(expected, Run(string.Empty, body, anchor));
    }

    [Theory]
    [InlineData("var wrapped = (new Item { Count = 1, Mark = 2 });", "Mark", "Count=1|Mark=2")]
    [InlineData("object boxed = new Item { Count = 1, Mark = 2 };", "Mark", "Count=1|Mark=2")]
    [InlineData("object o = null; o = new Item { Count = 1, Mark = 2 }; ((Item)o).Count = 9;", "Mark", "Count=9|Mark=2")]
    [InlineData("var item = new Item { Count = 1, Mark = 2 }; item.Count = 7; other.Count = 8; Count = 9;", "Mark", "Count=7|Mark=2")]
    [InlineData("var item = new Item { Count = 1 }; item = new Item { Mark = 2 };", "Mark", "Count=1|Mark=2")]
    [Trait("Category", "CI")]
    public void Find_FollowsWrappedCreationsAndMatchesTheReceiverLocal(string body, string anchor, string expected)
    {
        Assert.Equal(expected, Run(string.Empty, body, anchor));
    }

    [Theory]
    [InlineData("var first = new Item { Count = 1 }; var second = new Item(); second = new Item { Count = 2, Mark = 3 };")]
    [InlineData("var first = new Item { Count = 1 }; Field = new Item { Count = 2, Mark = 3 };")]
    [Trait("Category", "CI")]
    public void Find_IgnoresEarlierInitializersOfOtherReceivers(string body)
    {
        Assert.Equal("Count=2|Mark=3", Run(string.Empty, body, "Mark"));
    }

    private static string Run(string members, string body, string anchor)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var source = new System.Text.StringBuilder(Template)
            .Replace("MEMBERS", members)
            .Replace("BODY", body)
            .ToString();
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create("AnchorFixture", [tree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(cancellationToken), static issue => issue.Severity is DiagnosticSeverity.Error);
        var model = compilation.GetSemanticModel(tree);
        var syntax = Assert.Single(
            tree.GetRoot(cancellationToken).DescendantNodes().OfType<AssignmentExpressionSyntax>(),
            node => string.Equals(node.Left.ToString(), anchor, StringComparison.Ordinal)
                    && model.GetOperation(node, cancellationToken) is ISimpleAssignmentOperation);
        var anchorOperation = Assert.IsType<ISimpleAssignmentOperation>(model.GetOperation(syntax, cancellationToken), exactMatch: false);

        return string.Join('|', ReceiverAssignments.Find(anchorOperation).Select(Describe).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }

    private static string Describe(ISimpleAssignmentOperation assignment)
    {
        var target = assignment.Target switch
        {
            IPropertyReferenceOperation { Property.IsIndexer: true } => "this[]",
            IPropertyReferenceOperation property => property.Property.Name,
            IFieldReferenceOperation field => field.Field.Name,
            _ => "?",
        };

        return target + "=" + assignment.Value.ConstantValue.Value;
    }
}
