using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class QuerySelectorAllMaterializationAnalyzerTests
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

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<QuerySelectorAllMaterializationAnalyzer>(Stub + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQuerySelectorAllIsDirectInForeach()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in doc.QuerySelectorAll("p"))
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQuerySelectorAllRunsThroughLinq()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in doc.QuerySelectorAll("p").Where(e => e != null))
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQuerySelectorAllIsMaterializedWithToList()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in doc.QuerySelectorAll("p").ToList())
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQuerySelectorAllIsMaterializedWithToArray()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in doc.QuerySelectorAll("p").ToArray())
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForANonAngleSharpQuerySelectorAll()
    {
        return AnalyzerTestRunner.VerifyAsync<QuerySelectorAllMaterializationAnalyzer>("""
                           namespace MyApp
                           {
                               public class MyDocument
                               {
                                   public System.Collections.Generic.IEnumerable<object> QuerySelectorAll(string selector)
                                       => System.Array.Empty<object>();
                               }
                           }
                           class C
                           {
                               void M(MyApp.MyDocument doc)
                               {
                                   foreach (var el in doc.QuerySelectorAll("p"))
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAVariableAssignedFromQuerySelectorAll()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   var items = doc.QuerySelectorAll("div");
                                   foreach (var el in items)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetElementsByTagNameIsDirectInForeach()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in {|E128076:doc.GetElementsByTagName("p")|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDocumentAllIsDirectInForeach()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in {|E128076:doc.All|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAVariableAssignedFromGetElementsByTagName()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   var items = {|E128076:doc.GetElementsByTagName("div")|};
                                   foreach (var el in items)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALiveCollectionIsMaterialized()
    {
        return VerifyAsync("""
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
}
