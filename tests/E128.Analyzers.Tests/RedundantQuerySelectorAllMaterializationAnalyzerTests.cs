using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RedundantQuerySelectorAllMaterializationAnalyzerTests
{
    private const string Stub = """
                                using System.Collections.Generic;
                                using System.Linq;
                                using AngleSharp.Dom;

                                namespace AngleSharp.Dom
                                {
                                    public interface IElement
                                    {
                                        string TextContent { get; }
                                        void Remove();
                                    }

                                    public interface INodeList : IEnumerable<IElement> { }
                                    public interface IHtmlCollection : INodeList { }
                                    public interface IDocument
                                    {
                                        INodeList QuerySelectorAll(string selector);
                                        IHtmlCollection GetElementsByTagName(string tagName);
                                    }
                                }
                                """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<RedundantQuerySelectorAllMaterializationAnalyzer>(Stub + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLoopRemovesElements()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var element in {|E128298:doc.QuerySelectorAll("p").ToList()|})
                                   {
                                       element.Remove();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopOnlyReads()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var element in doc.QuerySelectorAll("p").ToList())
                                   {
                                       _ = element.TextContent;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheListIsStoredFirst()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   var items = doc.QuerySelectorAll("p").ToList();
                                   foreach (var element in items)
                                   {
                                       element.Remove();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCollectionIsLive()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var element in doc.GetElementsByTagName("p").ToList())
                                   {
                                       element.Remove();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForANonAngleSharpQuery()
    {
        return AnalyzerTestRunner.VerifyAsync<RedundantQuerySelectorAllMaterializationAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class Source
                           {
                               public IEnumerable<object> QuerySelectorAll(string selector) => [];
                           }

                           class C
                           {
                               void M(Source source)
                               {
                                   foreach (var element in source.QuerySelectorAll("p").ToList())
                                   {
                                   }
                               }
                           }
                           """);
    }
}
