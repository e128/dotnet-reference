using System.Collections.Immutable;
using CsCheck;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NameSuffixesPropertyTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void UppercaseBoundary_AlwaysMatches()
    {
        Gen.String.Sample(static tail =>
            NameSuffixes.Matches("prefixB" + tail, ["B" + tail]));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void LowercaseBoundary_NeverMatches()
    {
        Gen.String.Sample(static tail =>
            !NameSuffixes.Matches("prefixb" + tail, ["b" + tail]));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void NameShorterThanSuffix_NeverMatches()
    {
        Gen.String.Sample(static name =>
            !NameSuffixes.Matches(name, [name + "X"]));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void CaseInsensitiveTail_Matches()
    {
        ImmutableArray<string> suffixes = ["Bytes"];
        Gen.String.Sample(prefix =>
            NameSuffixes.Matches(prefix + "BYTES", suffixes));
    }
}
