using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpBodyReadWithoutSizeBoundAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStringReadHasNoBound()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheByteArrayReadHasNoBound()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpContent content)
                               {
                                   _ = await {|E128227:content.ReadAsByteArrayAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheContentLengthGuardPassesThroughOnNull()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   if (response.Content.Headers.ContentLength > 4096)
                                   {
                                       throw new InvalidOperationException();
                                   }

                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLoadIntoBufferAsyncHasNoCap()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   await response.Content.LoadIntoBufferAsync();
                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheContentLengthCheckComesAfterTheRead()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                                   if (response.Content.Headers.ContentLength is not > 4096)
                                   {
                                       throw new InvalidOperationException();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheContentLengthCheckIsOnAnotherChain()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response, HttpResponseMessage other)
                               {
                                   if (other.Content.Headers.ContentLength is not > 4096)
                                   {
                                       throw new InvalidOperationException();
                                   }

                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenContentLengthIsCheckedFirst()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   if (response.Content.Headers.ContentLength is not > 4096)
                                   {
                                       throw new InvalidOperationException();
                                   }

                                   _ = await response.Content.ReadAsStringAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheNullBranchStopsOnOnlyOnePath()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response, bool stop)
                               {
                                   if (response.Content.Headers.ContentLength is null)
                                   {
                                       if (stop)
                                       {
                                           return;
                                       }
                                   }

                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALengthLocalIsCheckedWithANullSafePattern()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   long? length = response.Content.Headers.ContentLength;
                                   if (length is not > 4096)
                                   {
                                       throw new InvalidOperationException();
                                   }

                                   _ = await response.Content.ReadAsStringAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadIsGuardedByTheLengthComparison()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   if (response.Content.Headers.ContentLength <= 4096)
                                   {
                                       _ = await response.Content.ReadAsStringAsync();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyIsBufferedWithACapFirst()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response)
                               {
                                   await response.Content.LoadIntoBufferAsync(4096);
                                   _ = await response.Content.ReadAsStringAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyIsBufferedWithACapAndToken()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response, CancellationToken token)
                               {
                                   await response.Content.LoadIntoBufferAsync(4096, token);
                                   _ = await response.Content.ReadAsStringAsync(token);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLoadIntoBufferAsyncCarriesOnlyAToken()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpResponseMessage response, CancellationToken token)
                               {
                                   await response.Content.LoadIntoBufferAsync(token);
                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheClientCapIsSetOnAnUnrelatedClient()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               private readonly HttpClient _client = new() { MaxResponseContentBufferSize = 1 << 20 };

                               async Task M(HttpResponseMessage response)
                               {
                                   _ = await _client.SendAsync(new HttpRequestMessage());
                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheContentIsInMemory()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   var content = new StringContent("{}");
                                   _ = await content.ReadAsStringAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadIsNotOnHttpContent()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(StreamReader reader)
                               {
                                   _ = await reader.ReadToEndAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeDeclaresTheSameMethodName()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           class Fake
                           {
                               internal string ReadAsStringAsync() => string.Empty;
                           }

                           class C
                           {
                               void M(Fake fake)
                               {
                                   _ = fake.ReadAsStringAsync();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpBodyReadWithoutSizeBoundAnalyzer_ReportsHttpClientReads_WhenNoBound()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M(HttpClient client, HttpClient bounded, string url)
                               {
                                   _ = await {|E128227:client.GetStringAsync(url)|};
                                   _ = await {|E128227:client.GetByteArrayAsync(url)|};

                                   bounded.MaxResponseContentBufferSize = 1 << 20;
                                   _ = await bounded.GetStringAsync(url);
                                   _ = await bounded.GetByteArrayAsync(url);

                                   var initialized = new HttpClient { MaxResponseContentBufferSize = 1 << 20 };
                                   _ = await initialized.GetStringAsync(url);

                                   HttpClient targetTyped = new() { MaxResponseContentBufferSize = 1 << 20 };
                                   _ = await targetTyped.GetStringAsync(url);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpBodyReadWithoutSizeBoundAnalyzer_ReportsClientReads_WhenBoundIsSiblingLostOrGuarded()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               private readonly HttpClient _api = new();
                               private readonly HttpClient _other = new();

                               async Task M(HttpClient reassigned, string url)
                               {
                                   this._other.MaxResponseContentBufferSize = 1 << 20;
                                   _ = await {|E128227:this._api.GetStringAsync(url)|};
                                   _ = await this._other.GetStringAsync(url);

                                   var replaced = new HttpClient { MaxResponseContentBufferSize = 1 << 20 };
                                   replaced = new HttpClient();
                                   _ = await {|E128227:replaced.GetStringAsync(url)|};

                                   reassigned.MaxResponseContentBufferSize = 1 << 20;
                                   reassigned = new HttpClient();
                                   _ = await {|E128227:reassigned.GetStringAsync(url)|};

                                   try
                                   {
                                       reassigned.MaxResponseContentBufferSize = 1 << 20;
                                   }
                                   catch (InvalidOperationException)
                                   {
                                   }

                                   _ = await {|E128227:reassigned.GetStringAsync(url)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task HttpBodyReadWithoutSizeBoundAnalyzer_ExistingHttpContentCases_Unchanged()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpBodyReadWithoutSizeBoundAnalyzer>("""
                           using System;
                           using System.Net.Http;
                           using System.Threading.Tasks;

                           class C
                           {
                               private readonly HttpClient _client = new() { MaxResponseContentBufferSize = 1 << 20 };

                               async Task M(HttpResponseMessage response, HttpResponseMessage guarded, HttpClient client)
                               {
                                   _ = await {|E128227:_client.GetStringAsync("https://example.test")|};
                                   _ = await {|E128227:client.GetStringAsync("https://example.test")|};
                                   _ = await {|E128227:response.Content.ReadAsStringAsync()|};

                                   if (guarded.Content.Headers.ContentLength is not > 4096)
                                   {
                                       throw new InvalidOperationException();
                                   }

                                   _ = await guarded.Content.ReadAsStringAsync();

                                   var memory = new StringContent("{}");
                                   _ = await memory.ReadAsStringAsync();
                               }
                           }
                           """);
    }
}
