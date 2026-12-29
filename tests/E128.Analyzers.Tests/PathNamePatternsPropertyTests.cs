using CsCheck;
using E128.Analyzers.FileSystem;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PathNamePatternsPropertyTests
{
    private const int MaxPrefixLength = 7;

    private static readonly Gen<string> SafePrefix =
        Gen.Int.Select(static value => new string('a', value & MaxPrefixLength));

    [Fact]
    [Trait("Category", "CI")]
    public void PathSuffix_AlwaysMatches()
    {
        SafePrefix.Sample(static prefix =>
            PathNamePatterns.IsPathName(prefix + "path")
            && PathNamePatterns.IsPathName(prefix + "Path")
            && PathNamePatterns.IsPathName(prefix + "PATH"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void XPathExclusion_AlwaysWins()
    {
        SafePrefix.Sample(static prefix =>
            !PathNamePatterns.IsPathName(prefix + "xpath"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void UnrelatedName_NeverMatches()
    {
        SafePrefix.Sample(static prefix =>
            !PathNamePatterns.IsPathName(prefix + "name"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void CliName_AcceptsFileWord()
    {
        SafePrefix.Sample(static prefix =>
            !PathNamePatterns.IsPathName(prefix + "-file")
            && PathNamePatterns.IsPathCliName(prefix + "-file")
            && PathNamePatterns.IsPathCliName(prefix + "File")
            && (prefix.Length is 0 || !PathNamePatterns.IsPathCliName(prefix + "file")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Classify_DirectoryWinsOverFile()
    {
        SafePrefix.Sample(static prefix =>
            PathNamePatterns.Classify(prefix + "_dir_file") is PathNameKind.Directory);
    }
}
