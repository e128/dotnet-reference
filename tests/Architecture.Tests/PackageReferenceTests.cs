using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Freezes the NuGet edges of every project. A new package reference needs an entry in this list,
///     so a dependency enters the repository as a reviewed edit and never as a silent addition. Every
///     pin stays in <c lang="csharp">Directory.Packages.props</c> with an exact version.
/// </summary>
public sealed partial class PackageReferenceTests
{
    private static readonly ImmutableArray<string> FrozenEdges =
    [
        "Architecture.Tests|Microsoft.Testing.Extensions.TrxReport",
        "Architecture.Tests|TngTech.ArchUnitNET.xUnitV3",
        "Architecture.Tests|xunit.v3.mtp-v2",
        "E128.Analyzers.CodeFixers|Microsoft.CodeAnalysis.Analyzers",
        "E128.Analyzers.CodeFixers|Microsoft.CodeAnalysis.CSharp.Workspaces",
        "E128.Analyzers.CodeFixers|Microsoft.CodeAnalysis.PublicApiAnalyzers",
        "E128.Analyzers.CodeFixers|PolySharp",
        "E128.Analyzers.Tests|CsCheck",
        "E128.Analyzers.Tests|Microsoft.CodeAnalysis.CSharp.Analyzer.Testing",
        "E128.Analyzers.Tests|Microsoft.CodeAnalysis.CSharp.CodeFix.Testing",
        "E128.Analyzers.Tests|Microsoft.Testing.Extensions.HangDump",
        "E128.Analyzers.Tests|Microsoft.Testing.Extensions.TrxReport",
        "E128.Analyzers.Tests|xunit.v3.mtp-v2",
        "E128.Analyzers.Union|Microsoft.CodeAnalysis.Analyzers",
        "E128.Analyzers.Union|Microsoft.CodeAnalysis.CSharp",
        "E128.Analyzers.Union|Microsoft.CodeAnalysis.PublicApiAnalyzers",
        "E128.Analyzers|Microsoft.CodeAnalysis.Analyzers",
        "E128.Analyzers|Microsoft.CodeAnalysis.CSharp",
        "E128.Analyzers|Microsoft.CodeAnalysis.PublicApiAnalyzers",
        "E128.Analyzers|PolySharp",
        "E128.Benchmarks|BenchmarkDotNet",
        "E128.Benchmarks|Microsoft.AspNetCore.Mvc.Testing",
        "E128.Benchmarks|Microsoft.CodeAnalysis.CSharp",
        "E128.Reference.Cli.Tests|Microsoft.Testing.Extensions.HangDump",
        "E128.Reference.Cli.Tests|Microsoft.Testing.Extensions.TrxReport",
        "E128.Reference.Cli.Tests|xunit.v3.mtp-v2",
        "E128.Reference.Cli|System.CommandLine",
        "E128.Reference.Core.Tests|Microsoft.Testing.Extensions.HangDump",
        "E128.Reference.Core.Tests|Microsoft.Testing.Extensions.TrxReport",
        "E128.Reference.Core.Tests|xunit.v3.mtp-v2",
        "E128.Reference.Tests|Microsoft.AspNetCore.Mvc.Testing",
        "E128.Reference.Tests|Microsoft.Testing.Extensions.HangDump",
        "E128.Reference.Tests|Microsoft.Testing.Extensions.TrxReport",
        "E128.Reference.Tests|xunit.v3.mtp-v2",
    ];

    [Fact]
    [Trait("Category", "CI")]
    public void ProjectToPackageEdgesStayFrozen()
    {
        var actual = EnumerateProjectFiles()
            .SelectMany(static project => Edges(project))
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();

        Assert.Equal(FrozenEdges, actual, StringComparer.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void EveryCentralPinIsAnExactVersion()
    {
        var props = XDocument.Load(Path.Combine(RepositoryLayout.Root, "Directory.Packages.props"));
        ImmutableArray<string> loose =
        [
            .. props.Descendants("PackageVersion")
                .Concat(props.Descendants("GlobalPackageReference"))
                .Select(static element => (
                    Name: (string?)element.Attribute("Include") ?? "unknown",
                    Version: (string?)element.Attribute("Version") ?? string.Empty))
                .Where(static pin => !ExactVersion.IsMatch(pin.Version))
                .Select(static pin => pin.Name + ": '" + pin.Version + "'"),
        ];

        Assert.True(loose.Length is 0, string.Join(Environment.NewLine, loose));
    }

    [GeneratedRegex(@"^\d+(?:\.\d+)+$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ExactVersion { get; }

    private static ImmutableArray<string> Edges(string project)
    {
        var name = Path.GetFileNameWithoutExtension(project);
        return
        [
            .. XDocument.Load(project)
                .Descendants("PackageReference")
                .Select(static element => (string?)element.Attribute("Include"))
                .Where(static reference => reference is not null)
                .Select(reference => name + "|" + reference),
        ];
    }

    private static ImmutableArray<string> EnumerateProjectFiles()
    {
        string[] roots = ["src", "tests", "benchmarks"];
        return
        [
            .. roots
                .Select(static directory => Path.Combine(RepositoryLayout.Root, directory))
                .Where(Directory.Exists)
                .SelectMany(static directory => Directory.EnumerateFiles(directory, "*.csproj", SearchOption.AllDirectories))
                .Where(static path => !path.Contains("/obj/", StringComparison.Ordinal)),
        ];
    }
}
