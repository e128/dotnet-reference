using System;
using System.Linq;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraReceiverAssignmentsTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Find_IncludesAFieldAssignmentSibling()
    {
        var (model, root) = Parse("""
            class Item
            {
                public Item Field;
                public int Mark { get; set; }
                static void M()
                {
                    var item = new Item { Field = null, Mark = 2 };
                }
            }
            """);
        var anchor = AnchorAssignment(model, root, "Mark");

        var found = ReceiverAssignments.Find(anchor).ToList();

        Assert.Contains(found, static entry => entry.Target is IFieldReferenceOperation field
                                               && string.Equals(field.Field.Name, "Field", StringComparison.Ordinal));
        Assert.Contains(found, static entry => entry.Target is IPropertyReferenceOperation property
                                               && string.Equals(property.Property.Name, "Mark", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Find_KeepsTheInitializerSiblings_WhenTheCreationConvertsThroughAUserDefinedOperator()
    {
        var (model, root) = Parse("""
            class Item
            {
                public int Count { get; set; }
                public int Mark { get; set; }
            }

            class Wrapper
            {
                public static implicit operator Wrapper(Item item) => new Wrapper();
            }

            class C
            {
                static void M()
                {
                    Wrapper wrapper = null;
                    wrapper = new Item { Count = 1, Mark = 2 };
                }
            }
            """);
        var anchor = AnchorAssignment(model, root, "Mark");

        var found = ReceiverAssignments.Find(anchor).Select(static entry => entry.Value.ConstantValue.Value).ToList();

        Assert.Equal(2, found.Count);
        Assert.Contains(1, found);
        Assert.Contains(2, found);
    }

    private static ISimpleAssignmentOperation AnchorAssignment(SemanticModel model, SyntaxNode root, string name)
    {
        var syntax = Assert.Single(root.DescendantNodes().OfType<AssignmentExpressionSyntax>(),
            node => node.Left is IdentifierNameSyntax identifier
                    && string.Equals(identifier.Identifier.ValueText, name, StringComparison.Ordinal));
        return Assert.IsType<ISimpleAssignmentOperation>(
            model.GetOperation(syntax, TestContext.Current.CancellationToken),
            exactMatch: false);
    }

    private static (SemanticModel Model, SyntaxNode Root) Parse(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create("ReceiverExtraFixture", [tree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(cancellationToken), static issue => issue.Severity is DiagnosticSeverity.Error);
        return (compilation.GetSemanticModel(tree), tree.GetRoot(cancellationToken));
    }
}
