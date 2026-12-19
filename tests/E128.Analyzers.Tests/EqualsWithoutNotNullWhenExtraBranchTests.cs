using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EqualsWithoutNotNullWhenExtraBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnExplicitImplementationIsNotAnEqualsMember()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            interface IChecker
            {
                bool Check(object? value);
            }

            class C : IChecker
            {
                bool IChecker.Check(object? value) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherInterfaceComesBeforeIEquatable()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System;

            class C : IDisposable, IEquatable<C>
            {
                public void Dispose() { }

                public bool Equals(C? {|E128393:other|}) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyTheEqualsThatImplementsTheDeclaredInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System;

            class D : IDisposable
            {
                public void Dispose() { }

                public bool Equals(D? candidate) => false;
            }

            class C : IEquatable<string>
            {
                public bool Equals(string? {|E128393:other|}) => false;

                public bool Equals(C? candidate) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOverrideChainSkipsObjectEquals()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            class Base
            {
                public new virtual bool Equals(object? other) => false;
            }

            class Derived : Base
            {
                public override bool Equals(object? other) => false;
            }
            """);
    }
}
