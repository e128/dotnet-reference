using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ThrowHelperDoesNotReturnCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ThrowHelperWithoutDoesNotReturnAnalyzer, ThrowHelperDoesNotReturnCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsFullyQualifiedAttributeWhenUsingIsMissing()
    {
        return VerifyFixAsync(
            """
            using System;

            class C
            {
                void {|E128402:ThrowIt|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """,
            """
            using System;

            class C
            {
                [System.Diagnostics.CodeAnalysis.DoesNotReturn]
                void ThrowIt()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesShortAttributeNameWhenUsingExists()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Diagnostics.CodeAnalysis;

            class C
            {
                void {|E128402:ThrowIt|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """,
            """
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
    public Task Fix_InsertsBeforeExistingAttributeAndKeepsDocComment()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Diagnostics.CodeAnalysis;

            class C
            {
                /// <summary>Throws.</summary>
                [Obsolete("remove")]
                void {|E128402:ThrowIt|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """,
            """
            using System;
            using System.Diagnostics.CodeAnalysis;

            class C
            {
                /// <summary>Throws.</summary>
                [DoesNotReturn]
                [Obsolete("remove")]
                void ThrowIt()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsOverride()
    {
        return CodeFixTestRunner.NoFixAsync<ThrowHelperWithoutDoesNotReturnAnalyzer, ThrowHelperDoesNotReturnCodeFixProvider>("""
            using System;

            class Base
            {
                public virtual void M()
                {
                }
            }

            class Derived : Base
            {
                public override void {|E128402:M|}()
                {
                    throw new InvalidOperationException("bad");
                }
            }
            """);
    }
}
