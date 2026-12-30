using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AngleSharpCollectionsBranchCoverageTests
{
    private const string Stub = """
                                using System.Collections.Generic;
                                using AngleSharp.Dom;

                                namespace AngleSharp.Dom
                                {
                                    public interface IElement { }
                                    public interface INodeList : IEnumerable<IElement> { }
                                    public interface IHtmlAllCollection : INodeList { }
                                    public interface IDocument
                                    {
                                        INodeList GetElementsByTagNameNS(string ns, string tagName);
                                        INodeList GetElementsByClassName(string names);
                                        INodeList Children { get; }
                                        IHtmlAllCollection Everything { get; }
                                        IEnumerable<IElement> All { get; }
                                    }
                                }

                                namespace Other
                                {
                                    public interface IForeignDocument
                                    {
                                        AngleSharp.Dom.IHtmlAllCollection All { get; }
                                    }
                                }
                                """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<QuerySelectorAllMaterializationAnalyzer>(Stub + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetElementsByTagNameNSIsDirectInForeach()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in {|E128076:doc.GetElementsByTagNameNS("ns", "p")|})
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnAngleSharpMethodWithAnUnrelatedName()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in doc.GetElementsByClassName("a"))
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForANonAllAngleSharpProperty()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in doc.Everything)
                                   {
                                   }
                                   foreach (var el in doc.Children)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnAllPropertyWithAnotherCollectionType()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(IDocument doc)
                               {
                                   foreach (var el in doc.All)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnAllPropertyDeclaredOutsideAngleSharp()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(Other.IForeignDocument doc)
                               {
                                   foreach (var el in doc.All)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAFunctionPointerCallWithNoContainingType()
    {
        return AnalyzerTestRunner.VerifyAsync<QuerySelectorAllMaterializationAnalyzer>(
            """
            using System.Collections.Generic;

            unsafe class C
            {
                void M(delegate*<IEnumerable<int>> pointer)
                {
                    foreach (var item in pointer())
                    {
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions { AllowUnsafe = true });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForATypeInTheGlobalNamespace()
    {
        return AnalyzerTestRunner.VerifyAsync<QuerySelectorAllMaterializationAnalyzer>("""
                                                                                       using System.Collections.Generic;

                                                                                       class Source
                                                                                       {
                                                                                           public IEnumerable<int> GetElementsByTagName(string name) => [];
                                                                                       }

                                                                                       class C
                                                                                       {
                                                                                           void M(Source source)
                                                                                           {
                                                                                               foreach (var item in source.GetElementsByTagName("p"))
                                                                                               {
                                                                                               }
                                                                                           }
                                                                                       }
                                                                                       """);
    }
}
