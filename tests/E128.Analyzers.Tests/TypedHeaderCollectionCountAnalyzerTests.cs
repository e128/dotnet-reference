using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TypedHeaderCollectionCountAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task AcceptEncodingCountComparisons_Fire()
    {
        return AnalyzerTestRunner.VerifyAsync<TypedHeaderCollectionCountAnalyzer>("""
            using System.Net.Http;

            static class C
            {
                static bool HasAny(HttpRequestMessage request) => {|E128474:request.Headers.AcceptEncoding.Count > 0|};

                static bool IsEmpty(HttpRequestMessage request) => {|E128474:0 == request.Headers.AcceptEncoding.Count|};

                static bool AtLeastOne(HttpRequestMessage request) => {|E128474:request.Headers.AcceptEncoding.Count >= 1|};

                static bool NoneLeft(HttpRequestMessage request) => {|E128474:1 > request.Headers.AcceptEncoding.Count|};

                static bool Positive(HttpRequestMessage request) => {|E128474:0 < request.Headers.AcceptEncoding.Count|};

                static bool OneOrMore(HttpRequestMessage request) => {|E128474:1 <= request.Headers.AcceptEncoding.Count|};

                static bool NotPositive(HttpRequestMessage request) => {|E128474:0 >= request.Headers.AcceptEncoding.Count|};

                static bool AtMostZero(HttpRequestMessage request) => {|E128474:request.Headers.AcceptEncoding.Count <= 0|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ContentEncodingCountComparisons_Fire()
    {
        return AnalyzerTestRunner.VerifyAsync<TypedHeaderCollectionCountAnalyzer>("""
            using System.Net.Http;

            static class C
            {
                static bool IsCompressed(HttpResponseMessage response) => {|E128474:response.Content.Headers.ContentEncoding.Count != 0|};

                static bool IsPlain(HttpContent content) => {|E128474:content.Headers.ContentEncoding.Count < 1|};

                static bool IsPlainPattern(HttpContent content) => {|E128474:content.Headers.ContentEncoding.Count is 0|};

                static bool IsCompressedPattern(HttpContent content) => {|E128474:content.Headers.ContentEncoding.Count is > 0|};

                static bool IsCompressedNegated(HttpContent content) => {|E128474:content.Headers.ContentEncoding.Count is not 0|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TypedValuesReadInSameMember_IsSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<TypedHeaderCollectionCountAnalyzer>("""
            #nullable enable
            using System.Net.Http;

            static class C
            {
                static string? First(HttpRequestMessage request)
                {
                    if (request.Headers.AcceptEncoding.Count > 0)
                    {
                        foreach (var value in request.Headers.AcceptEncoding)
                        {
                            return value.Value;
                        }
                    }

                    return null;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherComparisons_AreSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<TypedHeaderCollectionCountAnalyzer>("""
            using System.Net.Http;

            static class C
            {
                static bool Many(HttpRequestMessage request) => request.Headers.AcceptEncoding.Count > 1;

                static bool Exactly(HttpRequestMessage request) => request.Headers.AcceptEncoding.Count == 2;

                static bool Pattern(HttpContent content) => content.Headers.ContentEncoding.Count is 2;

                static bool Range(HttpContent content) => content.Headers.ContentEncoding.Count is 0 or 1;

                static bool UnrelatedPattern(HttpContent content) => content.Headers.ContentLength is 0;

                static bool LanguageCount(HttpRequestMessage request) => request.Headers.AcceptLanguage.Count > 0;

                static bool Sum(HttpRequestMessage request) => request.Headers.AcceptEncoding.Count + 1 > 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UserDefinedHeaders_AreSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<TypedHeaderCollectionCountAnalyzer>("""
            using System.Collections.Generic;

            sealed class Headers
            {
                public List<string> AcceptEncoding { get; } = new();
            }

            static class C
            {
                static bool HasAny(Headers headers) => headers.AcceptEncoding.Count > 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NetStandardWithoutNonValidated_IsSilent()
    {
        return AnalyzerTestRunner.VerifyAsync<TypedHeaderCollectionCountAnalyzer>(
            """
            using System.Net.Http;

            static class C
            {
                static bool HasAny(HttpRequestMessage request) => request.Headers.AcceptEncoding.Count > 0;
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
