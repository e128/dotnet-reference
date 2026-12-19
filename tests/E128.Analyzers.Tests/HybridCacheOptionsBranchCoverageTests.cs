using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HybridCacheOptionsBranchCoverageTests
{
    private const string Stub = """
                                namespace Microsoft.Extensions.Caching.Hybrid
                                {
                                    public sealed class HybridCacheEntryOptions
                                    {
                                    }

                                    public class HybridCache
                                    {
                                        public System.Threading.Tasks.ValueTask<T> GetOrCreateAsync<T>(
                                            string key,
                                            System.Func<System.Threading.CancellationToken, System.Threading.Tasks.ValueTask<T>> factory,
                                            HybridCacheEntryOptions options = null,
                                            System.Threading.CancellationToken cancellationToken = default)
                                        {
                                            return default;
                                        }

                                        public System.Threading.Tasks.ValueTask<T> GetOrCreateAsync<T>(string key, params object[] extras)
                                        {
                                            return default;
                                        }
                                    }
                                }
                                """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<HybridCacheOptionsAnalyzer>(
            "using Microsoft.Extensions.Caching.Hybrid;\n\n" + Stub + "\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Reports_WhenOnlyANamedCancellationTokenIsPassed()
    {
        return VerifyAsync("""
                           class C
                           {
                               async System.Threading.Tasks.Task M(HybridCache cache)
                               {
                                   var token = System.Threading.CancellationToken.None;
                                   var value = await {|E128420:cache.GetOrCreateAsync<int>(
                                       "k",
                                       _ => new System.Threading.Tasks.ValueTask<int>(1),
                                       cancellationToken: token)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Silent_WhenOptionsArePassedByName()
    {
        return VerifyAsync("""
                           class C
                           {
                               async System.Threading.Tasks.Task M(HybridCache cache)
                               {
                                   var token = System.Threading.CancellationToken.None;
                                   var value = await cache.GetOrCreateAsync<int>(
                                       "k",
                                       _ => new System.Threading.Tasks.ValueTask<int>(1),
                                       cancellationToken: token,
                                       options: new HybridCacheEntryOptions());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AnalyzeInvocation_Reports_WhenArgumentsExceedTheParameterList()
    {
        return VerifyAsync("""
                           class C
                           {
                               async System.Threading.Tasks.Task M(HybridCache cache)
                               {
                                   var value = await {|E128420:cache.GetOrCreateAsync<int>("k", 1, 2)|};
                               }
                           }
                           """);
    }
}
