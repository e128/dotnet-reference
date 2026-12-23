using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Keeps every shipped console or web app AOT-compatible, as AGENTS.md (.NET Constraints) requires. An app is a
///     <c lang="csharp">src/</c> project with <c lang="csharp">OutputType</c> <c lang="csharp">Exe</c> or the Web SDK.
///     Each one must set <c lang="csharp">IsAotCompatible</c> to <c lang="csharp">true</c> in its project file.
/// </summary>
public sealed class AotCompatibilityTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void EveryShippedAppSetsIsAotCompatible()
    {
        var apps = AppProjects();
        var offenders = apps
            .Where(static project => !string.Equals(Property(project.Document, "IsAotCompatible"), "true", StringComparison.OrdinalIgnoreCase))
            .Select(static project => project.Relative)
            .ToImmutableArray();

        Assert.True(
            offenders.IsEmpty,
            "A shipped app does not set <IsAotCompatible>true</IsAotCompatible>: " + string.Join(", ", offenders));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void TheAppScanFindsTheCliAndWebProjects()
    {
        var names = AppProjects().Select(static project => Path.GetFileName(project.Relative)).ToImmutableArray();

        Assert.Contains("E128.Reference.Cli.csproj", names, StringComparer.Ordinal);
        Assert.Contains("E128.Reference.Web.csproj", names, StringComparer.Ordinal);
    }

    private static ImmutableArray<(string Relative, XDocument Document)> AppProjects()
    {
        return
        [
            .. Directory
                .EnumerateFiles(Path.Combine(RepositoryLayout.Root, "src"), "*.csproj", SearchOption.AllDirectories)
                .Select(static path => (Relative: Path.GetRelativePath(RepositoryLayout.Root, path), Document: XDocument.Load(path)))
                .Where(static project => IsApp(project.Document))
                .OrderBy(static project => project.Relative, StringComparer.Ordinal)
        ];
    }

    private static bool IsApp(XDocument document)
    {
        var sdk = document.Root?.Attribute("Sdk")?.Value ?? string.Empty;
        var outputType = Property(document, "OutputType") ?? string.Empty;
        return sdk.Equals("Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase)
            || outputType.Equals("Exe", StringComparison.OrdinalIgnoreCase)
            || outputType.Equals("WinExe", StringComparison.OrdinalIgnoreCase);
    }

    private static string? Property(XDocument document, string name)
    {
        return document.Descendants(name).LastOrDefault()?.Value.Trim();
    }
}
