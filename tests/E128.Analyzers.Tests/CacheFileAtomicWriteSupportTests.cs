using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CacheFileAtomicWriteSupportTests
{
    private const string BareCorlib = """
        namespace System
        {
            public class Object { }
            public class ValueType { }
            public class String { }
            public struct Void { }
            public struct Boolean { }
            public struct Int32 { }
        }

        """;

    private static CSharpCompilation CompileWithoutReferences(string source)
    {
        return CSharpCompilation.Create(
            "Bare",
            [CSharpSyntaxTree.ParseText(BareCorlib + source, cancellationToken: TestContext.Current.CancellationToken)],
            [],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static async Task<(SemanticModel Model, SyntaxNode Root)> BindAsync(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "Bound",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var root = await tree.GetRootAsync(cancellationToken);
        return (compilation.GetSemanticModel(tree), root);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task HasAtomicMoveApi_ReturnsTrue_ForTheFrameworkFileType()
    {
        var (model, _) = await BindAsync("class C { }");

        Assert.True(CacheFileAtomicWriteSupport.HasAtomicMoveApi(model.Compilation));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void HasAtomicMoveApi_ReturnsFalse_WhenFileIsMissing()
    {
        var compilation = CompileWithoutReferences("class C { }");

        Assert.False(CacheFileAtomicWriteSupport.HasAtomicMoveApi(compilation));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void HasAtomicMoveApi_ReturnsFalse_WhenFileInfoIsMissing()
    {
        var compilation = CompileWithoutReferences(
            "namespace System.IO { public static class File { public static void Move(string a, string b, Boolean c) { } } }");

        Assert.False(CacheFileAtomicWriteSupport.HasAtomicMoveApi(compilation));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void HasAtomicMoveApi_ReturnsFalse_WhenPathIsMissing()
    {
        var compilation = CompileWithoutReferences(
            "namespace System.IO { public static class File { public static void Move(string a, string b, Boolean c) { } } public class FileInfo { } }");

        Assert.False(CacheFileAtomicWriteSupport.HasAtomicMoveApi(compilation));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void HasAtomicMoveApi_ReturnsFalse_WhenMoveHasNoOverwriteOverload()
    {
        var compilation = CompileWithoutReferences(
            "namespace System.IO { public static class File { public static void Move(string a, string b) { } public static void Move(string a, string b, Int32 c) { } } public class FileInfo { } public static class Path { } }");

        Assert.False(CacheFileAtomicWriteSupport.HasAtomicMoveApi(compilation));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void HasAtomicMoveApi_ReturnsTrue_WhenMoveTakesABooleanOverwrite()
    {
        var compilation = CompileWithoutReferences(
            "namespace System.IO { public static class File { public static void Move(string a, string b, Boolean c) { } } public class FileInfo { } public static class Path { } }");

        Assert.True(CacheFileAtomicWriteSupport.HasAtomicMoveApi(compilation));
    }

    [Theory]
    [InlineData("path", true)]
    [InlineData("this", true)]
    [InlineData("(path)", true)]
    [InlineData("this._path", true)]
    [InlineData("(this._holder).Path", true)]
    [InlineData("Directory.Name.Path", true)]
    [InlineData("Combine(path)", false)]
    [InlineData("paths[0]", false)]
    [InlineData("a.B()", false)]
    [InlineData("\"literal\"", false)]
    [Trait("Category", "CI")]
    public void IsSimplePathExpression_ClassifiesTheExpressionShape(string expression, bool expected)
    {
        var parsed = SyntaxFactory.ParseExpression(expression);

        Assert.Equal(expected, CacheFileAtomicWriteSupport.IsSimplePathExpression(parsed));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void GetStatements_ReturnsTheStatementsOfABlockAndASwitchSection()
    {
        var method = ParseMethod("void M(int x) { var a = 1; switch (x) { case 1: var b = 2; break; } }");
        var block = method.Body!;
        var section = block.DescendantNodes().OfType<SwitchSectionSyntax>().Single();

        Assert.Equal(2, CacheFileAtomicWriteSupport.GetStatements(block).Count);
        Assert.Equal(2, CacheFileAtomicWriteSupport.GetStatements(section).Count);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void GetStatements_ReturnsAnEmptyListForOtherParents()
    {
        var method = ParseMethod("void M() { }");

        Assert.Empty(CacheFileAtomicWriteSupport.GetStatements(method));
        Assert.Empty(CacheFileAtomicWriteSupport.GetStatements(null));
    }

    [Theory]
    [InlineData("void M() { try { } catch { } }", true)]
    [InlineData("void M(string p) { var t = File.ReadAllText(p); }", true)]
    [InlineData("void M(string p) { File.WriteAllText(p, \"x\"); }", false)]
    [InlineData("void M(string p) { Missing.ReadAllText(p); }", false)]
    [InlineData("void M(string p) { p.ToString(); }", false)]
    [Trait("Category", "CI")]
    public async Task HasReadOrCatch_DetectsACatchOrAFileRead(string body, bool expected)
    {
        var (model, root) = await BindAsync("using System.IO; class C { " + body + " }");
        var member = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();

        Assert.Equal(
            expected,
            CacheFileAtomicWriteSupport.HasReadOrCatch(member, model, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task IsOnlySerializeUse_ReturnsTrue_WhenTheStreamFeedsASerializeCall()
    {
        var (model, root) = await BindAsync("""
            using System.IO;
            using System.Text.Json;
            class C
            {
                void M(object value)
                {
                    using var stream = File.Create("x");
                    JsonSerializer.Serialize(stream, value);
                }
            }
            """);
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();
        var declarator = method.DescendantNodes().OfType<VariableDeclaratorSyntax>().Single();

        Assert.True(CacheFileAtomicWriteSupport.IsOnlySerializeUse(
            method, declarator, model, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task IsOnlySerializeUse_ReturnsFalse_WhenNoSerializeCallUsesTheStream()
    {
        var (model, root) = await BindAsync("""
            using System.IO;
            using System.Text.Json;
            class C
            {
                void M(object value)
                {
                    using var stream = File.Create("x");
                    using var other = File.Create("y");
                    JsonSerializer.Serialize(other, value);
                    stream.Flush();
                }
            }
            """);
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();
        var declarator = method.DescendantNodes().OfType<VariableDeclaratorSyntax>().First();

        Assert.False(CacheFileAtomicWriteSupport.IsOnlySerializeUse(
            method, declarator, model, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task IsOnlySerializeUse_ReturnsFalse_WhenTheDeclaratorIsNotALocal()
    {
        var (model, root) = await BindAsync("""
            using System.IO;
            class C
            {
                private Stream _field = Stream.Null;
            }
            """);
        var declarator = root.DescendantNodes().OfType<VariableDeclaratorSyntax>().Single();

        Assert.False(CacheFileAtomicWriteSupport.IsOnlySerializeUse(
            root, declarator, model, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task HasLaterReference_ReportsWhetherALaterStatementUsesTheStream()
    {
        var (model, root) = await BindAsync("""
            using System.IO;
            class C
            {
                void M()
                {
                    var stream = Stream.Null;
                    var first = 1;
                    stream.Flush();
                }
            }
            """);
        var cancellationToken = TestContext.Current.CancellationToken;
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();
        var statements = method.Body!.Statements;
        var declarator = method.DescendantNodes().OfType<VariableDeclaratorSyntax>().First();
        var stream = model.GetDeclaredSymbol(declarator, cancellationToken) as ILocalSymbol;
        Assert.NotNull(stream);

        Assert.True(CacheFileAtomicWriteSupport.HasLaterReference(statements, 1, stream, model, cancellationToken));
        Assert.False(CacheFileAtomicWriteSupport.HasLaterReference(statements, statements.Count, stream, model, cancellationToken));
        Assert.True(CacheFileAtomicWriteSupport.HasLaterReference(statements, 1, null, model, cancellationToken));
        var firstDeclarator = method.DescendantNodes().OfType<VariableDeclaratorSyntax>().Last();
        var first = model.GetDeclaredSymbol(firstDeclarator, cancellationToken) as ILocalSymbol;
        Assert.NotNull(first);
        Assert.False(CacheFileAtomicWriteSupport.HasLaterReference(statements, 2, first, model, cancellationToken));
    }

    [Theory]
    [InlineData("class C { void M() { var a = 1; } }", false)]
    [InlineData("class C { void M() { var a = 1; // note\n } }", true)]
    [InlineData("class C { void M() { /* note */ var a = 1; } }", true)]
    [InlineData("class C { void M() {\n#if DEBUG\n var a = 1;\n#endif\n } }", true)]
    [Trait("Category", "CI")]
    public void HasDirectiveOrComment_DetectsCommentsAndDirectives(string source, bool expected)
    {
        var root = CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken);
        var method = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();

        Assert.Equal(expected, CacheFileAtomicWriteSupport.HasDirectiveOrComment(method));
    }

    private static MethodDeclarationSyntax ParseMethod(string declaration)
    {
        return CSharpSyntaxTree.ParseText("class C { " + declaration + " }", cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Single();
    }
}
