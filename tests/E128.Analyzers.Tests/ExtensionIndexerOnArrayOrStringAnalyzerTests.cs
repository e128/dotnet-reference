using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ExtensionIndexerOnArrayOrStringAnalyzerTests
{
    private static Task VerifyAsync(string code, DiagnosticResult[]? expected = null)
    {
        return AnalyzerTestRunner.VerifyAsync<ExtensionIndexerOnArrayOrStringAnalyzer>(
            code,
            expected,
            new AnalyzerTestOptions
            {
                LanguageVersion = LanguageVersion.Preview,
                SuppressedDiagnosticIds = ["RSEXPERIMENTAL006"],
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnExtensionIndexerTargetsAnArray()
    {
        return VerifyAsync(
            """
            using System;

            internal static class Extensions
            {
                extension(int[] values)
                {
                    public int {|E128433:this|}[Guid key] => values.Length;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnExtensionIndexerTargetsAString()
    {
        return VerifyAsync(
            """
            using System;

            internal static class Extensions
            {
                extension(string text)
                {
                    public int {|E128433:this|}[Guid key] => text.Length;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheExtensionIndexerTargetsACollection()
    {
        return VerifyAsync(
            """
            using System;
            using System.Collections.Generic;

            internal static class Extensions
            {
                extension(List<int> values)
                {
                    public int this[Guid key] => values.Count;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheIndexerIsAnInstanceMember()
    {
        return VerifyAsync(
            """
            internal sealed class Holder
            {
                internal int this[int index] => index;
            }
            """);
    }
}
