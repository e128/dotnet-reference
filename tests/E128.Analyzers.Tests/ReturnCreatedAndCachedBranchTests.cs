using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReturnCreatedAndCachedBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForEitherOrderAndAFileFactory()
    {
        return AnalyzerTestRunner.VerifyAsync<ReturnCreatedAndCachedAnalyzer>("""
            using System;
            using System.IO;
            sealed class C
            {
                private readonly Stream _cached = new MemoryStream();
                public Stream {|E128355:First|}(bool fresh)
                {
                    if (fresh) return new MemoryStream();
                    return _cached;
                }
                public Stream {|E128355:Second|}(bool fresh)
                {
                    if (fresh) return _cached;
                    return File.OpenRead(string.Empty);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAStaticMethodAnUnknownFactoryAndConstantBranches()
    {
        return AnalyzerTestRunner.VerifyAsync<ReturnCreatedAndCachedAnalyzer>("""
            using System;
            using System.IO;
            sealed class C
            {
                private static readonly Stream Shared = new MemoryStream();
                private readonly Stream _cached = new MemoryStream();
                public static Stream Static(bool fresh) => fresh ? new MemoryStream() : Shared;
                public Stream OtherFactory(bool fresh) => fresh ? Create() : _cached;
                public Stream Constant() => false ? new MemoryStream() : _cached;
                public Stream ThreeLeaves(bool first, bool second)
                    => first ? _cached : second ? new MemoryStream() : File.OpenRead(string.Empty);
                private static Stream Create() => new MemoryStream();
            }
            """);
    }
}
