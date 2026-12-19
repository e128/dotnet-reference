using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CorePackageVersionAlignmentExtraBranchTests
{
    private static Task VerifyAsync(string props)
    {
        return AnalyzerTestRunner.VerifyAsync<CorePackageVersionAlignmentAnalyzer>(
            string.Empty,
            options: new AnalyzerTestOptions { AdditionalFiles = [("Directory.Packages.props", props)] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsPackageVersionElementsWithoutAnIncludeOrUpdateAttribute()
    {
        return VerifyAsync("""
            <Project>
              <ItemGroup>
                <PackageVersion Version="10.0.1" />
                <PackageVersion Remove="Microsoft.Extensions.Logging" />
                <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                <PackageVersion Include="Microsoft.Extensions.Options" Version="{|E128326:10.0.14|}" />
              </ItemGroup>
            </Project>
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsPackageVersionElementsWithoutAVersionAttribute()
    {
        return VerifyAsync("""
            <Project>
              <ItemGroup>
                <PackageVersion Include="Microsoft.Extensions.Logging" VersionOverride="10.0.1" />
                <PackageVersion Include="Microsoft.Extensions.Primitives" />
                <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                <PackageVersion Include="Microsoft.Extensions.Options" Version="{|E128326:10.0.14|}" />
              </ItemGroup>
            </Project>
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GroupsPinsByTheWholeChainOfConditions()
    {
        return VerifyAsync("""
            <Project>
              <ItemGroup Condition="'$(A)' == 'x'">
                <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" Condition="'$(B)' == 'y'" />
                <PackageVersion Include="Microsoft.Extensions.Logging" Version="{|E128326:10.0.3|}" Condition="'$(B)' == 'y'" />
                <PackageVersion Include="Microsoft.Extensions.Options" Version="10.0.2" Condition="'$(B)' == 'z'" />
                <PackageVersion Include="Microsoft.Extensions.Primitives" Version="10.0.1" />
              </ItemGroup>
            </Project>
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReadsPinsFromAFileWithAnMsBuildNamespace()
    {
        return VerifyAsync("""
            <Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
              <ItemGroup>
                <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                <PackageVersion Include="System.Text.Json" Version="{|E128326:10.0.9|}" />
              </ItemGroup>
            </Project>
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PrefersIncludeOverUpdateWhenAnElementCarriesBoth()
    {
        return VerifyAsync("""
            <Project>
              <ItemGroup>
                <PackageVersion Include="Microsoft.Extensions.Hosting" Update="Unrelated.Package" Version="{|E128326:10.0.1|}" />
                <PackageVersion Update="Microsoft.Extensions.Logging" Version="10.0.2" />
              </ItemGroup>
            </Project>
            """);
    }
}
