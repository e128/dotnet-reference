using System;
using System.Linq;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConstantStringValueSymbolShapeTests
{
    private const string Source = """
                                  class C
                                  {
                                      string Auto { get; } = "FAKE-auto";

                                      void M(string parameter)
                                      {
                                          string declared = "FAKE-declared";
                                          string unassigned;
                                          var viaMetadata = string.Empty;
                                          unassigned = parameter + declared + viaMetadata + Auto;
                                      }
                                  }
                                  """;

    [Fact]
    [Trait("Category", "CI")]
    public void HasReassignment_ReturnsTrue_WhenTheSymbolHasNoSourceDeclaration()
    {
        var (model, root) = Compile();

        Assert.True(ConstantStringValue.HasReassignment(
            Symbol(model, root, "string.Empty"), model, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initializer_ReturnsNull_WhenNoVariableDeclaratorCarriesAValue()
    {
        var (model, root) = Compile();
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.Null(ConstantStringValue.Initializer(Symbol(model, root, "string.Empty"), cancellationToken));
        Assert.Null(ConstantStringValue.Initializer(Symbol(model, root, "parameter"), cancellationToken));
        Assert.Null(ConstantStringValue.Initializer(Symbol(model, root, "Auto"), cancellationToken));
        Assert.Null(ConstantStringValue.Initializer(Symbol(model, root, "unassigned"), cancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initializer_ReturnsTheValueWrittenInSource()
    {
        var (model, root) = Compile();

        var initializer = ConstantStringValue.Initializer(
            Symbol(model, root, "declared"), TestContext.Current.CancellationToken);

        Assert.Equal("\"FAKE-declared\"", initializer?.ToString());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsHardcodedString_RejectsValuesWithoutASourceInitializer()
    {
        var (model, root) = Compile();
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.False(ConstantStringValue.IsHardcodedString(Identifier(root, "viaMetadata"), model, cancellationToken));
        Assert.False(ConstantStringValue.IsHardcodedString(Identifier(root, "Auto"), model, cancellationToken));
    }

    private static IdentifierNameSyntax Identifier(SyntaxNode root, string name)
    {
        return root.DescendantNodes().OfType<IdentifierNameSyntax>()
            .First(identifier => string.Equals(identifier.Identifier.ValueText, name, StringComparison.Ordinal));
    }

    private static ISymbol Symbol(SemanticModel model, SyntaxNode root, string name)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var nodes = root.DescendantNodes();
        var symbol = name switch
        {
            "string.Empty" => model.GetSymbolInfo(nodes.OfType<MemberAccessExpressionSyntax>().First(), cancellationToken).Symbol,
            "parameter" => model.GetDeclaredSymbol(nodes.OfType<ParameterSyntax>().Single(), cancellationToken),
            "Auto" => model.GetDeclaredSymbol(nodes.OfType<PropertyDeclarationSyntax>().Single(), cancellationToken),
            _ => model.GetDeclaredSymbol(
                nodes.OfType<VariableDeclaratorSyntax>().First(declarator =>
                    string.Equals(declarator.Identifier.ValueText, name, StringComparison.Ordinal)),
                cancellationToken),
        };

        return Assert.IsType<ISymbol>(symbol, exactMatch: false);
    }

    private static (SemanticModel Model, SyntaxNode Root) Compile()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(Source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "ConstantFixture",
            [tree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(cancellationToken), static issue => issue.Severity is DiagnosticSeverity.Error);
        return (compilation.GetSemanticModel(tree), tree.GetRoot(cancellationToken));
    }
}
