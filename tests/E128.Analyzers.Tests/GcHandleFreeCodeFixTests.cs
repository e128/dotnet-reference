using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GcHandleFreeCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<GcHandleFreeAnalyzer, GcHandleFreeCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<GcHandleFreeAnalyzer, GcHandleFreeCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_WrapsTheAllocAndFreesInFinally()
    {
        return VerifyFixAsync(
            """
            using System.Runtime.InteropServices;
            class C
            {
                void M(object payload)
                {
                    var handle = {|E128189:GCHandle.Alloc(payload)|};
                    payload.GetHashCode();
                }
            }
            """,
            """
            using System.Runtime.InteropServices;
            class C
            {
                void M(object payload)
                {
                    var handle = GCHandle.Alloc(payload);
                    try
                    {
                        payload.GetHashCode();
                    }
                    finally
                    {
                        handle.Free();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAGotoCrossesTheWrappedRegion()
    {
        return VerifyNoFixAsync("""
                                using System.Runtime.InteropServices;
                                class C
                                {
                                    void M(object payload, bool jump)
                                    {
                                        var handle = {|E128189:GCHandle.Alloc(payload)|};
                                        if (jump)
                                        {
                                            goto skip;
                                        }

                                        payload.GetHashCode();
                                        skip:
                                        payload.GetHashCode();
                                    }
                                }
                                """);
    }
}
