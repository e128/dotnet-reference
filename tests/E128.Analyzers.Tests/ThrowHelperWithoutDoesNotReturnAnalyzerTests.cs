using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThrowHelperWithoutDoesNotReturnAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMethodOnlyThrows()
    {
        return AnalyzerTestRunner.VerifyAsync<ThrowHelperWithoutDoesNotReturnAnalyzer>("""
            using System;

            class C
            {
                void {|E128402:ThrowIt|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExpressionBodyThrows()
    {
        return AnalyzerTestRunner.VerifyAsync<ThrowHelperWithoutDoesNotReturnAnalyzer>("""
            using System;

            class C
            {
                void {|E128402:ThrowIt|}() => throw new InvalidOperationException("bad");
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenIfAndElseBothThrow()
    {
        return AnalyzerTestRunner.VerifyAsync<ThrowHelperWithoutDoesNotReturnAnalyzer>("""
            using System;

            class C
            {
                void {|E128402:ThrowIt|}(bool flag)
                {
                    if (flag)
                    {
                        throw new InvalidOperationException("bad");
                    }
                    else
                    {
                        throw new ArgumentException("bad");
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodAlreadyHasDoesNotReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<ThrowHelperWithoutDoesNotReturnAnalyzer>("""
            using System;
            using System.Diagnostics.CodeAnalysis;

            class C
            {
                [DoesNotReturn]
                void ThrowIt()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodCanReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<ThrowHelperWithoutDoesNotReturnAnalyzer>("""
            using System;

            class C
            {
                void ThrowIt(bool flag)
                {
                    if (flag)
                    {
                        return;
                    }

                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<ThrowHelperWithoutDoesNotReturnAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class C
            {
                async Task ThrowIt()
                {
                    await Task.Yield();
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTargetFrameworkLacksDoesNotReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<ThrowHelperWithoutDoesNotReturnAnalyzer>(
            """
            using System;

            class C
            {
                void ThrowIt()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
