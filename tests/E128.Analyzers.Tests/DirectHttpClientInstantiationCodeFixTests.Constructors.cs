using System.Threading.Tasks;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class DirectHttpClientInstantiationCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReusesAnExistingFactory_WhenAConstructorChainsToThis()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C()
                    : this(CreateFactory())
                {
                }

                public C(IHttpClientFactory factory)
                {
                    _factory = factory;
                }

                private static IHttpClientFactory CreateFactory() => null;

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

                public C()
                    : this(CreateFactory())
                {
                }

                public C(IHttpClientFactory factory)
                {
                    _factory = factory;
                }

                private static IHttpClientFactory CreateFactory() => null;

                void M()
                {
                    var client = _factory.CreateClient();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersNoFix_WhenTheOnlyConstructorIsExpressionBodied()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory) => _factory = factory;

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReusesAnExistingFactory_WhenTheConstructorAssignsThisField()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory)
                {
                    this._factory = factory;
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
                    this._factory = factory;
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
    public Task CodeFix_ReusesAnExistingFactory_WhenTheConstructorAssignsWithACoalesceThrow()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory)
                {
                    _factory = factory ?? throw new ArgumentNullException(nameof(factory));
                }

                void M()
                {
                    var client = {|E128004:new HttpClient()|};
                }
            }
            """,
            """
            using System;
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;

                public C(IHttpClientFactory factory)
                {
                    _factory = factory ?? throw new ArgumentNullException(nameof(factory));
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
    public Task CodeFix_OffersNoFix_WhenTheConstructorAssignsWithACoalesceFallback()
    {
        return VerifyNoFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;
                private readonly IHttpClientFactory _fallback;

                public C(IHttpClientFactory factory, IHttpClientFactory fallback)
                {
                    _fallback = fallback;
                    _factory = factory ?? _fallback;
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
    public Task CodeFix_ReusesAnExistingFactory_WhenTheConstructorHasInertLiteralAssignments()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                private readonly IHttpClientFactory _factory;
                private readonly int _retries;
                private readonly string _name;

                public C(IHttpClientFactory factory)
                {
                    _retries = 3;
                    _name = "worker";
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
                private readonly int _retries;
                private readonly string _name;

                public C(IHttpClientFactory factory)
                {
                    _retries = 3;
                    _name = "worker";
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
    public Task CodeFix_AddsConstructorAndField_WhenTheCreationIsInAnIndexer()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class C
            {
                public HttpClient this[int index] => {|E128004:new HttpClient()|};
            }
            """,
            """
            using System.Net.Http;
            class C
            {
                public HttpClient this[int index] => _httpClientFactory.CreateClient();

                private readonly IHttpClientFactory _httpClientFactory;

                public C(IHttpClientFactory httpClientFactory)
                {
                    _httpClientFactory = httpClientFactory;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_OffersFix_WhenTheBaseTypeHasAnOptionalParameterConstructor()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class Base
            {
                public Base(int value = 0)
                {
                }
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
                public Base(int value = 0)
                {
                }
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
    public Task CodeFix_OffersFix_WhenTheBaseTypeHasAParamsConstructor()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class Base
            {
                public Base(params int[] values)
                {
                }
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
                public Base(params int[] values)
                {
                }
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
    public Task CodeFix_OffersFix_WhenTheBaseTypeAlsoHasAnInaccessibleConstructor()
    {
        return VerifyFixAsync(
            """
            using System.Net.Http;
            class Base
            {
                private Base(string value)
                {
                }

                public Base()
                {
                }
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
                private Base(string value)
                {
                }

                public Base()
                {
                }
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

}
