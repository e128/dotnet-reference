using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class QuerySelectorAllMaterializationCodeFixTests
{
    private const string Stub = """
                                using System.Collections.Generic;
                                using System.Linq;
                                using AngleSharp.Dom;

                                namespace AngleSharp.Dom
                                {
                                    public interface IElement { }
                                    public interface INodeList : IEnumerable<IElement> { }
                                    public interface IHtmlCollection : INodeList { }
                                    public interface IHtmlAllCollection : IHtmlCollection { }
                                    public interface IDocument
                                    {
                                        INodeList QuerySelectorAll(string selector);
                                        IHtmlCollection GetElementsByTagName(string tagName);
                                        IHtmlAllCollection All { get; }
                                    }
                                }
                                """;

    [Fact]
    [Trait("Category", "CI")]
    public Task GetElementsByTagName_DirectForeach_FixAddsToList()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(IDocument doc)
                {
                    foreach (var el in {|E128076:doc.GetElementsByTagName("p")|})
                    {
                    }
                }
            }
            """,
            """
            class C
            {
                void M(IDocument doc)
                {
                    foreach (var el in doc.GetElementsByTagName("p").ToList())
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DocumentAll_DirectForeach_FixAddsToList()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(IDocument doc)
                {
                    foreach (var el in {|E128076:doc.All|})
                    {
                    }
                }
            }
            """,
            """
            class C
            {
                void M(IDocument doc)
                {
                    foreach (var el in doc.All.ToList())
                    {
                    }
                }
            }
            """);
    }

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<QuerySelectorAllMaterializationAnalyzer, QuerySelectorAllMaterializationCodeFixProvider>(
            Stub + "\n" + source,
            Stub + "\n" + fixedCode);
    }
}
