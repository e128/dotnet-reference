using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraRemoteQueryTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<RemoteQueryInterpolationAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUriRelativeOverloadInterpolatesTheRelativeUri()
    {
        return VerifyAsync("""
            using System;
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    return client.GetAsync({|E128382:new Uri(new Uri("https://api.example.test/"), $"search?q={query}")|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenHttpClientReceivesAJoinedSelect()
    {
        return VerifyAsync("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                public static Task<HttpResponseMessage> Find(HttpClient client, List<(string Field, string Value)> filters)
                {
                    return client.GetAsync(string.Join(" AND ", filters.Select(x => $"{x.Field}='{x.Value}'")));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRefitArgumentIsANonJoinInvocation()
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
                public static Task<string> Find(IRemoteQuery client, string secret)
                {
                    return client.Query("Id", secret.Trim());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenJoinedSelectReturnsNonInterpolatedValues()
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
                    var conditions = string.Join(" AND ", filters.Select(x => x.Value));
                    return client.Query("Id", conditions);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenJoinedSelectLastArgumentIsNotSelect()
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
                    var conditions = string.Join(" AND ", filters.Select(x => $"{x.Value}").ToArray());
                    return client.Query("Id", conditions);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenJoinedSelectUsesAMethodGroupAndABlockBody()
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
                private static string Mapper((string Field, string Value) item) => $"{item.Field}='{item.Value}'";

                public static Task<string> Find(IRemoteQuery client, List<(string Field, string Value)> filters)
                {
                    var mapped = string.Join(" AND ", filters.Select(Mapper));
                    var blocked = string.Join(" AND ", filters.Select(x =>
                    {
                        var value = $"{x.Value}";
                        return value;
                    }));
                    _ = client.Query("Id", mapped);
                    return client.Query("Id", blocked);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenJoinedSelectIsNotOnString()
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

            public sealed class StaticJoiner
            {
                public static string Join(string separator, IEnumerable<string> parts) => separator;
            }

            public sealed class InstanceJoiner
            {
                public string Join(string separator, IEnumerable<string> parts) => separator;
            }

            public static class Search
            {
                public static Task<string> Find(IRemoteQuery client, List<(string Field, string Value)> filters)
                {
                    var joined = StaticJoiner.Join(" AND ", filters.Select(x => $"{x.Value}"));
                    var instance = new InstanceJoiner().Join(" AND ", filters.Select(x => $"{x.Value}"));
                    _ = client.Query("Id", joined);
                    return client.Query("Id", instance);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInterpolatedStringIsConstantOrEscapedByName()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                private static string Sanitize(string value) => value;

                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    _ = client.GetAsync($"https://api.example.test/search?q=fixed");
                    return client.GetAsync($"https://api.example.test/search?q={Sanitize(query)}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenQueryLocalIsWrittenByRefOrIncremented()
    {
        return VerifyAsync("""
            using System.Net.Http;
            using System.Threading.Tasks;

            public static class Search
            {
                private static void Reset(ref string value) => value = string.Empty;

                public static Task<HttpResponseMessage> Find(HttpClient client, string query)
                {
                    var url = $"https://api.example.test/search?q={query}";
                    Reset(ref url);
                    var page = 0;
                    page++;
                    _ = client.GetAsync($"https://api.example.test/search?q={page}");
                    return client.GetAsync(url);
                }
            }
            """);
    }
}
