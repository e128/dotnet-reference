using System;
using System.Linq;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReceiverAssignmentsBranchCoverageTests
{
    private const string ReceiverFixture = """
                                           class Item
                                           {
                                               public Item Field;
                                               public static Item StaticField;
                                               public Item Property { get; set; }
                                               public static Item StaticProperty { get; set; }
                                               public Item this[int i] => this;
                                               public Item Make() => this;

                                               void M(Item first, Item second)
                                               {
                                                   var local = first;
                                                   var other = second;
                                                   Compare(EXPRESSIONS);
                                               }

                                               static void Compare(object first, object second) { }
                                           }
                                           """;

    [Theory]
    [InlineData("local, (Item)local", true)]
    [InlineData("local, other", false)]
    [InlineData("local, first", false)]
    [InlineData("first, first", true)]
    [InlineData("first, second", false)]
    [InlineData("first.Field, first.Field", true)]
    [InlineData("first.Field, second.Field", false)]
    [InlineData("first.Field, first.Property", false)]
    [InlineData("StaticField, Item.StaticField", true)]
    [InlineData("first.Property, first.Property", true)]
    [InlineData("first.Property, second.Property", false)]
    [InlineData("first.Property, first.Field", false)]
    [InlineData("StaticProperty, Item.StaticProperty", true)]
    [InlineData("first[0], first[0]", false)]
    [InlineData("first.Make(), first.Make()", false)]
    [InlineData("Field, this.Field", true)]
    [InlineData("this, first", false)]
    [Trait("Category", "CI")]
    public void SameReceiver_IdentifiesSupportedReferences(string expressions, bool expected)
    {
        var (model, root) = Parse(ReceiverFixture.Replace("EXPRESSIONS", expressions, StringComparison.Ordinal));
        var invocation = Assert.Single(root.DescendantNodes().OfType<InvocationExpressionSyntax>(),
            static call => call.Expression is IdentifierNameSyntax name
                           && string.Equals(name.Identifier.ValueText, "Compare", StringComparison.Ordinal));
        var operation = Assert.IsType<IInvocationOperation>(
            model.GetOperation(invocation, TestContext.Current.CancellationToken), exactMatch: false);

        Assert.Equal(expected, ReceiverAssignments.SameReceiver(operation.Arguments[0].Value, operation.Arguments[1].Value));
    }

    [Theory]
    [InlineData("var item = new Item { Count = 1 }; item.Count = 2; var other = new Item { Count = 8 }; other.Count = 9; item.Mark = 0;", 2)]
    [InlineData("var item = new Item { Count = 1 }; item.Mark = 0;", 1)]
    [InlineData("Item item = null; item = new Item { Count = 1, Mark = 0 }; item.Count = 3;", 3)]
    [InlineData("var item = new Item { Count = 1, Mark = 0 };", 1)]
    [InlineData("_ = new Item { Count = 1, Mark = 0 };", 1)]
    [Trait("Category", "CI")]
    public void Find_ReturnsOnlyTheLastAssignmentToTheSameReceiver(string body, int expected)
    {
        var (model, root) = Parse("""
                                  class Item
                                  {
                                      public int Count { get; set; }
                                      public int Mark { get; set; }
                                      static void M() { BODY }
                                  }
                                  """.Replace("BODY", body, StringComparison.Ordinal));
        var assignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .Select(node => model.GetOperation(node, TestContext.Current.CancellationToken))
            .OfType<ISimpleAssignmentOperation>();
        var anchor = Assert.Single(assignments, static item => IsAssignmentTo(item, "Mark"));
        var count = Assert.Single(ReceiverAssignments.Find(anchor), static item => IsAssignmentTo(item, "Count"));

        Assert.Equal(expected, count.Value.ConstantValue.Value);
    }

    private static bool IsAssignmentTo(ISimpleAssignmentOperation assignment, string propertyName)
    {
        return assignment.Target is IPropertyReferenceOperation property
               && string.Equals(property.Property.Name, propertyName, StringComparison.Ordinal);
    }

    private static (SemanticModel Model, SyntaxNode Root) Parse(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create("ReceiverFixture", [tree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(cancellationToken), static issue => issue.Severity is DiagnosticSeverity.Error);
        return (compilation.GetSemanticModel(tree), tree.GetRoot(cancellationToken));
    }
}
