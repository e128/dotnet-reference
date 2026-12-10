using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ControllerStaticMutableStateAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAControllerHasAMutableStaticField()
    {
        return AnalyzerTestRunner.VerifyAsync<ControllerStaticMutableStateAnalyzer>("""
                           namespace Microsoft.AspNetCore.Mvc
                           {
                               public class ControllerBase
                               {
                               }
                           }

                           class HomeController : Microsoft.AspNetCore.Mvc.ControllerBase
                           {
                               private static int {|E128343:_count|} = 0;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAHandlerHasAStaticMutableCollection()
    {
        return AnalyzerTestRunner.VerifyAsync<ControllerStaticMutableStateAnalyzer>("""
                           using System.Collections.Generic;

                           class TokenHandler
                           {
                               private static readonly List<string> {|E128343:_values|} = new();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFieldIsAnInstanceField()
    {
        return AnalyzerTestRunner.VerifyAsync<ControllerStaticMutableStateAnalyzer>("""
                           namespace Microsoft.AspNetCore.Mvc
                           {
                               public class ControllerBase
                               {
                               }
                           }

                           class HomeController : Microsoft.AspNetCore.Mvc.ControllerBase
                           {
                               private int _count;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStaticFieldIsReadOnlyAndImmutable()
    {
        return AnalyzerTestRunner.VerifyAsync<ControllerStaticMutableStateAnalyzer>("""
                           namespace Microsoft.AspNetCore.Mvc
                           {
                               public class ControllerBase
                               {
                               }
                           }

                           class HomeController : Microsoft.AspNetCore.Mvc.ControllerBase
                           {
                               private static readonly string _name = "home";
                           }
                           """);
    }
}
