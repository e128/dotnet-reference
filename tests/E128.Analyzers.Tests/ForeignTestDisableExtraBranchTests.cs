using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ForeignTestDisableExtraBranchTests
{
    private const string Frameworks = """
        namespace NUnit.Framework
        {
            using System;

            public sealed class TestAttribute : Attribute
            {
            }

            public sealed class IgnoreAttribute : Attribute
            {
                public IgnoreAttribute()
                {
                }

                public IgnoreAttribute(string reason)
                {
                }

                public IgnoreAttribute(int ticket)
                {
                }
            }
        }
        """;

    private const string Preamble = "using NUnit.Framework;\n\n" + Frameworks + "\n";

    private static readonly AnalyzerTestOptions NoCompilerDiagnostics =
        new() { CompilerDiagnostics = CompilerDiagnostics.None };

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenIgnoreResolvesToAUserDefinedAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTestDisableAnalyzer>(
            Frameworks + """


            namespace Local
            {
                using System;

                public sealed class IgnoreAttribute : Attribute
                {
                }

                public class T
                {
                    [NUnit.Framework.Test]
                    [Ignore]
                    public void A() { }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenIgnoreSitsOnATypeOrAProperty()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTestDisableAnalyzer>(
            Preamble + """

            [Ignore("later")]
            public class T
            {
                [Ignore]
                public int Value { get; set; }

                [Test]
                public void A() { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheIgnoreReasonIsNotAStringConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTestDisableAnalyzer>(
            Preamble + """

            public class T
            {
                private static readonly string Reason = "later";

                [Test]
                [Ignore(7)]
                public void A() { }

                [Test]
                [Ignore(null)]
                public void B() { }

                [Test]
                [Ignore(Reason)]
                public void C() { }
            }
            """,
            options: NoCompilerDiagnostics);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOtherAttributesPrecedeTheTestAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTestDisableAnalyzer>(
            Preamble + """

            public class T
            {
                [Missing]
                [System.Obsolete]
                [Test]
                [{|E128237:Ignore|}]
                public void A() { }

                [System.Obsolete, Test]
                [{|E128237:Ignore("flaky")|}]
                public void B() { }
            }
            """,
            options: NoCompilerDiagnostics);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NestedDirectivesInsideIfFalseKeepTheRegionOpen()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTestDisableAnalyzer>("""
            public class T
            {
            #if false
                {|E128237:[Fact]
                public void A() { }|}

                public void Helper() { }

                [System.Obsolete]
                public void Plain() { }
            #region Disabled
                {|E128237:[System.Obsolete, Theory]
                public void B(int x) { }|}
            #endregion
            #if SOMETHING
                {|E128237:[Fact]
                public void C() { }|}
            #endif
                {|E128237:[Test]
                public void D() { }|}
            #endif
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentAfterTheOuterEndifClosesTheRegion()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTestDisableAnalyzer>("""
            public class T
            {
            #if false
            #if SOMETHING
                public void Inner() { }
            #endif
            #endif
            #if DEBUG
                [Fact]
                public void Later() { }
            #endif
            }
            """);
    }
}
