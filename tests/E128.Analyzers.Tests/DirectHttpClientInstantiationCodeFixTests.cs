using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class DirectHttpClientInstantiationCodeFixTests
{
    private static readonly ReferenceAssemblies Net100WithHttp = TestReferences.Net100WithDependencyInjectionAndHttp;

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<DirectHttpClientInstantiationAnalyzer, DirectHttpClientInstantiationCodeFixProvider>(source, fixedCode, references: Net100WithHttp);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesNewHttpClient_WithFactoryCreateClient()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _httpClientFactory;

                public C(IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                }
                void M()
                {
                    var client = _httpClientFactory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReusesExistingFactory_WhenFieldExists()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory)
                {
                    _factory = factory;
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory)
                {
                    _factory = factory;
                }

                void M()
                {
                    var client = _factory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AddsConstructorParameter_WhenConstructorExists()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly string _name;

                public C(string name)
                {
                    _name = name;
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private readonly string _name;
                private readonly IHttpClientFactory _httpClientFactory;

                public C(string name, IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                    _name = name;
                }

                void M()
                {
                    var client = _httpClientFactory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_AddsTheHttpNamespace_WhenTheCreationIsFullyQualified()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M()
                {
                    var client = {|E128004:new System.Net.Http.HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;

            class C
            {
                private readonly global::System.Net.Http.IHttpClientFactory _httpClientFactory;

                public C(global::System.Net.Http.IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                }
                void M()
                {
                    var client = _httpClientFactory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInitializerIsPresent()
    {
        // The factory rewrite would drop BaseAddress, so the developer keeps the call.
        return VerifyNoFixAsync(
            """
            using System;
            using System.Net.Http;
            class C
            {
                void M()
                {
                    var client = {|E128004:new HttpClient() { Timeout = TimeSpan.FromSeconds(5) }|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInStaticMethod()
    {
        // The rewrite adds an instance field, which a static method cannot use.
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                static void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInAFieldInitializer()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly HttpClient _client = {|E128004:new HttpClient()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInAPropertyInitializer()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                public HttpClient Client { get; } = {|E128004:new HttpClient()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInAConstructorInitializer()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class B
            {
                public B(HttpClient client)
                {
                }
            }

            class C : B
            {
                public C()
                    : base({|E128004:new HttpClient()|})
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenTheNearestTypeIsAStruct()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class Outer
            {
                struct Inner
                {
                    void M()
                    {
                        var client = {|E128004:new HttpClient()|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenTheFactoryFieldNameIsTaken()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private int _httpClientFactory;

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReusesAFactoryFieldWrittenWithAQualifiedTypeName()
    {
        return CodeFixTestRunner.RunAsync<DirectHttpClientInstantiationAnalyzer, DirectHttpClientInstantiationCodeFixProvider>(
            """
            using System.Net.Http;
            class C
            {
                private readonly System.Net.Http.IHttpClientFactory _factory;

                public C(System.Net.Http.IHttpClientFactory factory)
                {
                    _factory = factory;
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private readonly System.Net.Http.IHttpClientFactory _factory;

                public C(System.Net.Http.IHttpClientFactory factory)
                {
                    _factory = factory;
                }

                void M()
                {
                    var client = _factory.CreateClient();
                }
            }
            """,
            references: Net100WithHttp);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenTheNearestTypeIsARecord()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class Outer
            {
                record Inner
                {
                    HttpClient M() => {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenANullableFactoryFieldTakesTheName()
    {
        return VerifyNoFixAsync(
            """
            #nullable enable
            using System.Net.Http;
            class C
            {
                private IHttpClientFactory? _httpClientFactory;

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenAnotherPartialDeclarationTakesTheName()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            partial class C
            {
                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }

            partial class C
            {
                private string _httpClientFactory = "";
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenTheTypeHasSeveralConstructors()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                public C()
                {
                }

                public C(int value)
                {
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenTheOnlyConstructorIsNotPublic()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class B
            {
                public B(int value)
                {
                }
            }

            class C : B
            {
                C()
                    : base(1)
                {
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenTheTypeHasAPrimaryConstructor()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C(int value)
            {
                int Value => value;

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInsideTheConstructorBody()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                public C()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_InitializesFactoryBeforeExistingConstructorCalls()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                public C()
                {
                    _ = CreateClient();
                }

                private HttpClient CreateClient() => {|E128004:new HttpClient()|};
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _httpClientFactory;
                public C(IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                    _ = CreateClient();
                }

                private HttpClient CreateClient() => _httpClientFactory.CreateClient();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenABaseConstructorCanCallTheOverride()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class Base
            {
                public Base() => Initialize();

                protected virtual void Initialize()
                {
                }
            }

            class Derived : Base
            {
                protected override void Initialize()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenAnExistingFactoryFieldIsAssignedAfterTheCall()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory)
                {
                    _ = CreateClient();
                    _factory = factory;
                }

                private HttpClient CreateClient() => {|E128004:new HttpClient()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReusesAnExistingFactory_WhenTheConstructorAssignsItAfterInertFieldAssignments()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;
                private readonly string _name;

                public C(IHttpClientFactory factory, string name)
                {
                    _name = name;
                    _factory = factory;
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;
                private readonly string _name;

                public C(IHttpClientFactory factory, string name)
                {
                    _name = name;
                    _factory = factory;
                }

                void M()
                {
                    var client = _factory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenAnExistingFactoryFieldHasNoAssigningConstructor()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory = default;

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenABaseConstructorCanReachAnInterfaceReimplementation()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Net.Http;
            class Base : IDisposable
            {
                public void Dispose()
                {
                }
            }

            class Derived : Base, IDisposable
            {
                public new void Dispose()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersFix_WhenTheBaseTypeHasNothingToDispatchToDerivedCode()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class Base
            {
            }

            sealed class Derived : Base
            {
                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;
            class Base
            {
            }

            sealed class Derived : Base
            {
                private readonly IHttpClientFactory _httpClientFactory;

                public Derived(IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                }
                void M()
                {
                    var client = _httpClientFactory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenADerivedClassCouldOverrideWhatTheBaseConstructorCalls()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            abstract class Base
            {
                protected Base() => Init();

                protected virtual void Init()
                {
                }
            }

            class Svc : Base
            {
                protected HttpClient Make() => {|E128004:new HttpClient()|};
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("int retries = 3")]
    [InlineData("params string[] tags")]
    public Task CodeFix_OffersNoFix_WhenTheConstructorEndsWithAnOptionalOrParamsParameter(string parameter)
    {
        return VerifyNoFixAsync(
            $$"""
            using System.Net.Http;
            class C
            {
                public C({{parameter}})
                {
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenAParameterShadowsTheNewFieldName()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                HttpClient Make(string _httpClientFactory) => {|E128004:new HttpClient()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenALocalShadowsTheExistingFactoryField()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory)
                {
                    _factory = factory;
                }

                HttpClient Make()
                {
                    var _factory = 1;
                    return {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheCreation_WhenItIsAMethodArgument()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                void Use(HttpClient client)
                {
                }

                void M()
                {
                    Use({|E128004:new HttpClient()|});
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _httpClientFactory;

                public C(IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                }
                void Use(HttpClient client)
                {
                }

                void M()
                {
                    Use(_httpClientFactory.CreateClient());
                }
            }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("other._factory = factory;")]
    [InlineData("_factory = Build();")]
    public Task CodeFix_OffersNoFix_WhenTheConstructorDoesNotAssignTheOwnFieldFromAParameter(string assignment)
    {
        return VerifyNoFixAsync(
            $$"""
            using System.Net.Http;
            class C
            {
                private IHttpClientFactory _factory;

                public C(IHttpClientFactory factory, C other)
                {
                    {{assignment}}
                }

                private static IHttpClientFactory Build() => null;

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenInsideAStaticLambda()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Net.Http;
            class C
            {
                void M()
                {
                    Func<HttpClient> create = static () => {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_IgnoresAStaticFactoryField_AndAddsAnInstanceField()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private static IHttpClientFactory _shared;
                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                private static IHttpClientFactory _shared;
                private readonly IHttpClientFactory _httpClientFactory;

                public C(IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                }
                void M()
                {
                    var client = _httpClientFactory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void GetFixAllProvider_ReturnsNull_BecauseTheFixAddsAMemberToTheType()
    {
        Assert.Null(new DirectHttpClientInstantiationCodeFixProvider().GetFixAllProvider());
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<DirectHttpClientInstantiationAnalyzer, DirectHttpClientInstantiationCodeFixProvider>(code, references: Net100WithHttp);
    }
}
