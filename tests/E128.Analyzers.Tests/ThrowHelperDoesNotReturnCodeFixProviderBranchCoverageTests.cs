using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThrowHelperDoesNotReturnCodeFixProviderBranchCoverageTests
{
    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ThrowHelperWithoutDoesNotReturnAnalyzer, ThrowHelperDoesNotReturnCodeFixProvider>(
            source,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsPartial()
    {
        return VerifyNoFixAsync("""
            using System;

            partial class C
            {
                partial void M();

                partial void {|E128402:M|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodImplementsInterface()
    {
        return VerifyNoFixAsync("""
            using System;

            interface I
            {
                void M();
            }

            class C : I
            {
                public void {|E128402:M|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsExplicitInterfaceImplementation()
    {
        return VerifyNoFixAsync("""
            using System;

            interface I
            {
                void M();
            }

            class C : I
            {
                void I.{|E128402:M|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }
}
