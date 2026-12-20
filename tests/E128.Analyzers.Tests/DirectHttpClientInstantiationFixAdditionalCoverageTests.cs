using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DirectHttpClientInstantiationFixAdditionalCoverageTests
{
    private const string FactoryStub = """
        namespace System.Net.Http
        {
            internal interface IHttpClientFactory { }
        }
        """;

    private static readonly CodeFixTestOptions Options = CodeFixTestRunner.StrictWarnings with
    {
        Sources = [FactoryStub],
    };

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<DirectHttpClientInstantiationAnalyzer, DirectHttpClientInstantiationCodeFixProvider>(
            source,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenASealedDerivedClassImplementsAnInterface()
    {
        return VerifyNoFixAsync("""
            using System.Net.Http;
            internal class Base { }
            internal interface IExample { int Value { get; } }
            internal sealed class C : Base, IExample
            {
                public int Value => 1;
                public HttpClient Create() => {|E128004:new HttpClient()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenASealedDerivedClassOverridesAMember()
    {
        return VerifyNoFixAsync("""
            using System.Net.Http;
            internal class Base { public virtual int Value => 1; }
            internal sealed class C : Base
            {
                public override int Value => 2;
                public HttpClient Create() => {|E128004:new HttpClient()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAStaticLocalFunctionCreatesTheClient()
    {
        return VerifyNoFixAsync("""
            using System.Net.Http;
            class C
            {
                HttpClient Create()
                {
                    static HttpClient Make() => {|E128004:new HttpClient()|};
                    return Make();
                }
            }
            """);
    }
}
