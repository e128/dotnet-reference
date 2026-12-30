using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Runs E128420 against the real Microsoft.Extensions.Caching.Hybrid package. The inline stub in
///     <see cref="HybridCacheOptionsAnalyzerTests" /> sits outside the stub conformance check, so these
///     tests catch a rule that passes on the stub but misses the real overloads.
/// </summary>
public sealed class HybridCacheOptionsRealPackageTests
{
    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<HybridCacheOptionsAnalyzer>(
            $$"""
              using System.Threading.Tasks;
              using Microsoft.Extensions.Caching.Hybrid;
              class C
              {
                  async Task M(HybridCache cache)
                  {
                      {{body}}
                  }
              }
              """,
            options: new AnalyzerTestOptions { References = TestReferences.Net100WithHybridCache });
    }

    [Theory]
    [InlineData("var value = await {|E128420:cache.GetOrCreateAsync(\"k\", _ => ValueTask.FromResult(1))|};")]
    [InlineData("var value = await {|E128420:cache.GetOrCreateAsync(\"k\", 1, (state, _) => ValueTask.FromResult(state))|};")]
    [InlineData("var value = await {|E128420:cache.GetOrCreateAsync(\"k\", _ => ValueTask.FromResult(1), tags: null)|};")]
    [Trait("Category", "CI")]
    public Task CallWithoutEntryOptions_Fires(string body)
    {
        return VerifyAsync(body);
    }

    [Theory]
    [InlineData("var value = await cache.GetOrCreateAsync(\"k\", _ => ValueTask.FromResult(1), new HybridCacheEntryOptions());")]
    [InlineData("var value = await cache.GetOrCreateAsync(\"k\", 1, (state, _) => ValueTask.FromResult(state), new HybridCacheEntryOptions());")]
    [InlineData("var value = await cache.GetOrCreateAsync(\"k\", _ => ValueTask.FromResult(1), tags: null, options: new HybridCacheEntryOptions());")]
    [Trait("Category", "CI")]
    public Task CallWithEntryOptions_Silent(string body)
    {
        return VerifyAsync(body);
    }
}
