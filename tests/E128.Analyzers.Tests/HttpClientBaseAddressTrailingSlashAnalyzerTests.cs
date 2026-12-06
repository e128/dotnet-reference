using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HttpClientBaseAddressTrailingSlashAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePropertyAssignmentOmitsTheSlash()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientBaseAddressTrailingSlashAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               void M(HttpClient client)
                               {
                                   client.BaseAddress = {|E128277:new Uri("https://api.example.com/v1")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheObjectInitializerOmitsTheSlash()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientBaseAddressTrailingSlashAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               HttpClient M()
                               {
                                   return new HttpClient
                                   {
                                       BaseAddress = {|E128277:new Uri("https://api.example.com/v1")|}
                                   };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTargetTypedUriOmitsTheSlash()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientBaseAddressTrailingSlashAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               void M(HttpClient client)
                               {
                                   client.BaseAddress = {|E128277:new("https://api.example.com/v1")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheUriHasARootPath()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientBaseAddressTrailingSlashAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               void M(HttpClient client)
                               {
                                   client.BaseAddress = new Uri("https://api.example.com");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheUriPathEndsWithASlash()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientBaseAddressTrailingSlashAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               void M(HttpClient client)
                               {
                                   client.BaseAddress = new Uri("https://api.example.com/v1/");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheUriIsNotConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientBaseAddressTrailingSlashAnalyzer>("""
                           using System;
                           using System.Net.Http;

                           class C
                           {
                               void M(HttpClient client, string path)
                               {
                                   client.BaseAddress = new Uri(path);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenACustomTypeDefinesBaseAddress()
    {
        return AnalyzerTestRunner.VerifyAsync<HttpClientBaseAddressTrailingSlashAnalyzer>("""
                           using System;

                           class CustomClient
                           {
                               public Uri? BaseAddress { get; set; }
                           }

                           class C
                           {
                               void M(CustomClient client)
                               {
                                   client.BaseAddress = new Uri("https://api.example.com/v1");
                               }
                           }
                           """);
    }
}
