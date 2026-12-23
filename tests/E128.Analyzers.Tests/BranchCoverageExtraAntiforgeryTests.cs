using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraAntiforgeryTests
{
    private const string OnlyHttpPost =
        """
        namespace Microsoft.AspNetCore.Mvc
        {
            public sealed class HttpPostAttribute : System.Attribute
            {
            }
        }
        """;

    private const string ValidateAndPut =
        """
        namespace Microsoft.AspNetCore.Mvc
        {
            public sealed class HttpPutAttribute : System.Attribute
            {
            }

            public sealed class ValidateAntiForgeryTokenAttribute : System.Attribute
            {
            }
        }
        """;

    private const string OnlyValidate =
        """
        namespace Microsoft.AspNetCore.Mvc
        {
            public sealed class ValidateAntiForgeryTokenAttribute : System.Attribute
            {
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new AntiforgeryValidationAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAConstructorWithTheVerbAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<AntiforgeryValidationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;

            class HomeController
            {
                [HttpPost]
                public HomeController() { }
            }
            """,
            options: new AnalyzerTestOptions { Sources = [TestStubs.AspNetCoreMvc] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAReadOnlyVerbWhenAnotherActionTriggersTheScan()
    {
        return AnalyzerTestRunner.VerifyAsync<AntiforgeryValidationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;

            class HomeController
            {
                [HttpPost]
                public void {|E128242:Save|}() { }

                [HttpGet]
                public void Index() { }
            }
            """,
            options: new AnalyzerTestOptions { Sources = [TestStubs.AspNetCoreMvc] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheValidateAttributeIsMissing()
    {
        return AnalyzerTestRunner.VerifyAsync<AntiforgeryValidationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;

            class HomeController
            {
                [HttpPost]
                public void Save() { }
            }
            """,
            options: new AnalyzerTestOptions { Sources = [OnlyHttpPost] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyPutAndValidateAttributesExist()
    {
        return AnalyzerTestRunner.VerifyAsync<AntiforgeryValidationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;

            class HomeController
            {
                [HttpPut]
                public void {|E128242:Save|}() { }
            }
            """,
            options: new AnalyzerTestOptions { Sources = [ValidateAndPut] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoStateChangingVerbExistsInMvc()
    {
        return AnalyzerTestRunner.VerifyAsync<AntiforgeryValidationAnalyzer>(
            """
            using Microsoft.AspNetCore.Mvc;

            class HttpPost
            {
            }

            class HomeController
            {
                public void Save() { }
            }
            """,
            options: new AnalyzerTestOptions { Sources = [OnlyValidate] });
    }
}
