using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using E128.Analyzers.Reliability;

namespace PackageAlign;

internal static class SelfTests
{
    private const int ExpectedConditionedPins = 2;

    internal static ToolResult Run()
    {
        var failures = new List<string>();
        var passed = CatalogTests(failures)
            + FindingTests(failures)
            + RewriteTests(failures);

        var output = new StringBuilder();
        output.Append("self-test: ").Append(passed.ToString(CultureInfo.InvariantCulture))
            .Append(" passed, ").Append(failures.Count.ToString(CultureInfo.InvariantCulture))
            .AppendLine(" failed");
        foreach (var failure in CollectionsMarshal.AsSpan(failures))
        {
            output.Append("FAIL: ").AppendLine(failure);
        }

        return new ToolResult(failures.Count is 0 ? 0 : 1, output.ToString(), string.Empty);
    }

    private static int CatalogTests(List<string> failures)
    {
        var passed = 0;
        Record(CorePackageTrain.Contains("Microsoft.Extensions.Hosting"), "Extensions family", failures, ref passed);
        Record(CorePackageTrain.Contains("System.Text.Json"), "System family", failures, ref passed);
        Record(!CorePackageTrain.Contains("Microsoft.Extensions.AI"), "independent package excluded", failures, ref passed);
        Record(!CorePackageTrain.Contains("System.CommandLine"), "out-of-catalog System package excluded", failures, ref passed);
        Record(!CorePackageTrain.Contains("Newtonsoft.Json"), "other package excluded", failures, ref passed);
        Record(CorePackageTrain.TryParseVersion("10.0.15", out _), "three-part version", failures, ref passed);
        Record(!CorePackageTrain.TryParseVersion("10.0.0-preview.1", out _), "prerelease excluded", failures, ref passed);
        Record(!CorePackageTrain.TryParseVersion("10.0", out _), "two-part version excluded", failures, ref passed);
        Record(!CorePackageTrain.TryParseVersion("4.7.0", out _), "line before five excluded", failures, ref passed);
        return passed;
    }

    private static int FindingTests(List<string> failures)
    {
        var passed = 0;
        var entries = ImmutableArray.Create(
            new PackageVersionEntry("Microsoft.Extensions.Hosting", "10.0.14", 1, string.Empty),
            new PackageVersionEntry("Microsoft.Extensions.Logging", "10.0.15", 2, string.Empty),
            new PackageVersionEntry("Microsoft.AspNetCore.Mvc.Core", "11.0.0", 3, string.Empty),
            new PackageVersionEntry("System.Text.Json", "9.0.4", 4, string.Empty),
            new PackageVersionEntry("Newtonsoft.Json", "13.0.3", 5, string.Empty));

        var findings = AlignmentFinder.Find(entries, []);
        Record(findings.Length is 1, "one patch finding", failures, ref passed);
        Record(string.Equals(findings[0].Major, "10", StringComparison.Ordinal), "finding major", failures, ref passed);
        Record(string.Equals(findings[0].TargetVersion, "10.0.15", StringComparison.Ordinal), "finding target", failures, ref passed);

        var independent = ImmutableArray.Create(
            new PackageVersionEntry("Microsoft.Extensions.Hosting", "10.0.15", 1, string.Empty),
            new PackageVersionEntry("Microsoft.Extensions.AI", "10.0.1", 2, string.Empty),
            new PackageVersionEntry("System.CommandLine", "10.0.2", 3, string.Empty));
        Record(AlignmentFinder.Find(independent, []).Length is 0, "independent packages stay silent", failures, ref passed);

        var conditioned = ImmutableArray.Create(
            new PackageVersionEntry("Microsoft.Extensions.Hosting", "10.0.14", 1, "'$(TargetFramework)' == 'net10.0'"),
            new PackageVersionEntry("Microsoft.Extensions.Logging", "10.0.15", 2, "'$(TargetFramework)' == 'net10.0'"),
            new PackageVersionEntry("Microsoft.Extensions.Options", "10.0.1", 3, "'$(TargetFramework)' == 'net9.0'"));
        var conditionedFindings = AlignmentFinder.Find(conditioned, []);
        Record(conditionedFindings.Length is 1, "condition chain groups pins", failures, ref passed);
        Record(conditionedFindings[0].Packages.Length is ExpectedConditionedPins, "condition group keeps two pins", failures, ref passed);

        var duplicates = ImmutableArray.Create("Microsoft.Extensions.Hosting");
        var duplicateEntries = ImmutableArray.Create(
            new PackageVersionEntry("Microsoft.Extensions.Hosting", "10.0.14", 1, string.Empty),
            new PackageVersionEntry("Microsoft.Extensions.Hosting", "10.0.15", 2, string.Empty));
        Record(AlignmentFinder.Find(duplicateEntries, duplicates).Length is 0, "conditional duplicate skipped", failures, ref passed);
        return passed;
    }

    private static int RewriteTests(List<string> failures)
    {
        var passed = 0;
        const string props = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.14" />
                <PackageVersion Version="10.0.15" Include="Microsoft.Extensions.Logging" />
                <PackageVersion Include="System.Text.Json" Version="9.0.4" />
              </ItemGroup>
            </Project>
            """;
        var document = PropsDocument.Parse("test", props);
        var targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Microsoft.Extensions.Hosting"] = "10.0.15" };
        var rewritten = document.Rewrite(targets);
        Record(rewritten.Contains("Include=\"Microsoft.Extensions.Hosting\" Version=\"10.0.15\"", StringComparison.Ordinal), "rewrite first attribute order", failures, ref passed);
        Record(rewritten.Contains("Version=\"10.0.15\" Include=\"Microsoft.Extensions.Logging\"", StringComparison.Ordinal), "rewrite keeps target package", failures, ref passed);
        Record(rewritten.Contains("Include=\"System.Text.Json\" Version=\"9.0.4\"", StringComparison.Ordinal), "rewrite leaves unlisted package", failures, ref passed);
        return passed;
    }

    private static void Record(bool condition, string name, List<string> failures, ref int passed)
    {
        if (condition)
        {
            passed++;
            return;
        }

        failures.Add(name);
    }
}
