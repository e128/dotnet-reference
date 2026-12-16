using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EqualsWithoutNotNullWhenAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenObjectEqualsOverrideLacksAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            class C
            {
                public override bool Equals(object? {|E128393:obj|}) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenIEquatableImplementationLacksAttribute()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System;

            class C : IEquatable<C>
            {
                public bool Equals(C? {|E128393:other|}) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNotNullWhenHasWrongValue()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System.Diagnostics.CodeAnalysis;

            class C
            {
                public override bool Equals([NotNullWhen(false)] object? {|E128393:obj|}) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNotNullWhenTrue()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System.Diagnostics.CodeAnalysis;

            class C
            {
                public override bool Equals([NotNullWhen(true)] object? obj) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenParameterIsNonNullable()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            class C
            {
                public override bool Equals(object obj) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExplicitIEquatableImplementation()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System;

            class C : IEquatable<C>
            {
                bool IEquatable<C>.Equals(C? {|E128393:other|}) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenContainingTypeIsValueType()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            struct S
            {
                public override bool Equals(object? obj) => false;

                public override int GetHashCode() => 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenParameterIsNullableValueType()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System;

            class C : IEquatable<int?>
            {
                public bool Equals(int? other) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRecordSynthesizesEquals()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            record C(string Name);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDerivedOverrideHidesBaseOverride()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            class Base
            {
                public override bool Equals(object? {|E128393:obj|}) => false;
            }

            class Derived : Base
            {
                public override bool Equals(object? {|E128393:obj|}) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTypeImplementsIEquatableAndAnotherInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System;

            class C : IEquatable<C>, IDisposable
            {
                public bool Equals(C? {|E128393:other|}) => false;
                public void Dispose() { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOtherAttributePrecedesNotNullWhenTrue()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            using System.Diagnostics.CodeAnalysis;

            class C
            {
                public override bool Equals([MaybeNull, NotNullWhen(true)] object? obj) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodHasAnotherEqualsShape()
    {
        return AnalyzerTestRunner.VerifyAsync<EqualsWithoutNotNullWhenAnalyzer>("""
            #nullable enable

            class C
            {
                public static bool Equals(object? left, object? right) => false;

                public bool Equals(string? text) => false;
            }
            """);
    }
}
