using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RemoteQueryInterpolationAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<RemoteQueryInterpolationAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHttpClientGetReceivesInterpolatedQuery()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    return client.GetAsync({|E128382:$"https://api.example.test/search?q={query}"|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHttpClientPostReceivesInterpolatedQuery()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query, HttpContent content)
                {
                    return client.PostAsync({|E128382:$"/search?q={query}"|}, content);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUriWrapsInterpolatedQuery()
    {
        return VerifyAsync("""
            using System;
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    return client.GetAsync({|E128382:new Uri($"https://api.example.test/search?q={query}")|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHttpRequestMessageReceivesInterpolatedQuery()
    {
        return VerifyAsync("""
            using System.Net.Http;

            public static class Search
            {
                public static HttpRequestMessage Create(string query)
                {
                    return new HttpRequestMessage(HttpMethod.Get, {|E128382:$"https://api.example.test/search?q={query}"|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenQueryIsHeldInUnreassignedLocal()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    var url = $"https://api.example.test/search?q={query}";
                    return client.GetAsync({|E128382:url|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQueryLocalIsReassigned()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    var url = $"https://api.example.test/search?q={query}";
                    url = "/health";
                    return client.GetAsync(url);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQueryLocalIsReassignedByDeconstruction()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    var url = $"https://api.example.test/search?q={query}";
                    (url, _) = ("/health", 0);
                    return client.GetAsync(url);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQueryLocalIsReassignedThroughARefAlias()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    var url = $"https://api.example.test/search?q={query}";
                    ref var alias = ref url;
                    alias = "/health";
                    return client.GetAsync(url);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenHoleIsEscaped()
    {
        return VerifyAsync("""
            using System;
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    return client.GetAsync($"https://api.example.test/search?q={Uri.EscapeDataString(query)}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHoleUsesEscapeUriString()
    {
        return VerifyAsync("""
            using System;
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    return client.GetAsync({|E128382:$"https://api.example.test/search?q={Uri.EscapeUriString(query)}"|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQueryIsConstantOrValueTypeOrNoQueryMarker()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, int page)
                {
                    _ = client.GetAsync($"https://api.example.test/search?q={page}");
                    _ = client.GetAsync("/search?q=constant");
                    return client.GetAsync($"https://api.example.test/items/{page}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenClientIsProjectType()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            public class HttpClient
            {
                public Task<string> GetAsync(string requestUri) => Task.FromResult(requestUri);
            }

            public static class Search
            {
                public static Task<string> Find(HttpClient client, string query)
                {
                    return client.GetAsync($"https://api.example.test/search?q={query}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUriIsHeldInLocal()
    {
        return VerifyAsync("""
            using System;
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    var uri = new Uri($"https://api.example.test/search?q={query}");
                    return client.GetAsync({|E128382:uri|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenHoleLocalHoldsAConstant()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client)
                {
                    var value = "fixed";
                    return client.GetAsync($"https://api.example.test/search?q={value}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRefitQueryPlaceholderGetsInterpolatedValue()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            namespace Refit
            {
                [AttributeUsage(AttributeTargets.Method)]
                public sealed class GetAttribute : Attribute
                {
                    public GetAttribute(string path) { }
                }
            }

            public interface IRemoteQuery
            {
                [Refit.Get("/query?q=SELECT+{fields}+WHERE+{conditions}")]
                Task<string> Query(string fields, string conditions);
            }

            public static class Search
            {
                public static Task<string> Find(IRemoteQuery client, string value)
                {
                    return client.Query("Id", {|E128382:$"Name='{value}'"|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRefitArgumentComesFromJoinedSelect()
    {
        return VerifyAsync("""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;

            namespace Refit
            {
                [AttributeUsage(AttributeTargets.Method)]
                public sealed class GetAttribute : Attribute
                {
                    public GetAttribute(string path) { }
                }
            }

            public interface IRemoteQuery
            {
                [Refit.Get("/query?q=SELECT+{fields}+WHERE+{conditions}")]
                Task<string> Query(string fields, string conditions);
            }

            public static class Search
            {
                public static Task<string> Find(IRemoteQuery client, List<(string Field, string Value)> filters)
                {
                    var conditions = string.Join(" AND ", filters.Select(x => $"{x.Field}='{x.Value}'"));
                    return client.Query("Id", {|E128382:conditions|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRefitPlaceholderIsInThePath()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            namespace Refit
            {
                [AttributeUsage(AttributeTargets.Method)]
                public sealed class GetAttribute : Attribute
                {
                    public GetAttribute(string path) { }
                }
            }

            public interface IRemoteQuery
            {
                [Refit.Get("/search/{fields}?limit=10")]
                Task<string> Query(string fields);
            }

            public static class Search
            {
                public static Task<string> Find(IRemoteQuery client, string value)
                {
                    return client.Query($"Name='{value}'");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptor_IsAWarningInTheSecurityCategory()
    {
        var descriptor = new RemoteQueryInterpolationAnalyzer().SupportedDiagnostics.Single();

        Assert.Equal("E128382", descriptor.Id);
        Assert.Equal("E128-Security", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
    }
}
