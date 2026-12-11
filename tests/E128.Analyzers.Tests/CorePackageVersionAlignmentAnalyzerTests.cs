using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CorePackageVersionAlignmentAnalyzerTests
{
    private const string Props = "Directory.Packages.props";

    private static Task VerifyAsync(string props, string fileName = Props)
    {
        return AnalyzerTestRunner.VerifyAsync<CorePackageVersionAlignmentAnalyzer>(
            string.Empty,
            options: new AnalyzerTestOptions { AdditionalFiles = [(fileName, props)] });
    }

    private static string File(string items)
    {
        return $"""
                <Project>
                  <PropertyGroup>
                    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
                  </PropertyGroup>
                  <ItemGroup>
                {items}
                  </ItemGroup>
                </Project>
                """;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FlagsAnExtensionsPackageBehindItsGroup()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="{|E128326:10.0.14|}" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.15" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FlagsASystemPackageBehindItsGroup()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="System.Formats.Cbor" Version="{|E128326:10.0.14|}" />
                                    <PackageVersion Include="System.IO.Pipelines" Version="10.0.15" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FlagsAcrossFamiliesOfOneMajor()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="{|E128326:10.0.5|}" />
                                    <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="{|E128326:10.0.12|}" />
                                    <PackageVersion Include="System.Text.Json" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.Bcl.AsyncInterfaces" Version="{|E128326:10.0.14|}" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReadsUpdateItemsSingleQuotesAndMultilineElements()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Update='Microsoft.Extensions.Options' Version='{|E128326:10.0.1|}' />
                                    <PackageVersion
                                        Include="Microsoft.Extensions.Primitives"
                                        Version = "{|E128326:10.0.2|}" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.3" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComparesPatchLevelsNumerically()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="{|E128326:10.0.9|}" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsEveryPackageBelowTheHighestPin()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="{|E128326:10.0.5|}" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="{|E128326:10.0.14|}" />
                                    <PackageVersion Include="Microsoft.Extensions.Options" Version="10.0.15" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task KeepsMajorLinesApart()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="9.0.7" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="{|E128326:9.0.3|}" />
                                    <PackageVersion Include="System.Text.Json" Version="9.0.7" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentWhenEveryPinMatches()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                                    <PackageVersion Include="System.Text.Json" Version="10.0.15" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentForIndependentlyVersionedPackages()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.Extensions.Http.Resilience" Version="10.0.1" />
                                    <PackageVersion Include="Microsoft.Extensions.AI" Version="10.0.2" />
                                    <PackageVersion Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.0.3" />
                                    <PackageVersion Include="Microsoft.AspNetCore.SystemWebAdapters" Version="10.0.4" />
                                    <PackageVersion Include="System.CommandLine" Version="10.0.5" />
                                    <PackageVersion Include="System.IdentityModel.Tokens.Jwt" Version="10.0.6" />
                                    <PackageVersion Include="Microsoft.CodeAnalysis" Version="10.0.7" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentForALookalikePrefix()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.ExtensionsExtra" Version="10.0.1" />
                                    <PackageVersion Include="System.Text.JsonExtras" Version="10.0.2" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentForUnsupportedVersionShapes()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.1-preview.1" />
                                    <PackageVersion Include="Microsoft.Extensions.Options" Version="[10.0.2,11.0.0)" />
                                    <PackageVersion Include="Microsoft.Extensions.Primitives" Version="10.0.*" />
                                    <PackageVersion Include="Microsoft.Extensions.Configuration" Version="$(ExtensionsVersion)" />
                                    <PackageVersion Include="Microsoft.Extensions.Caching.Memory" Version="10.0" />
                                    <PackageVersion Include="Microsoft.Extensions.Http" Version="10.0.3.1" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentBeforeTheSharedServicingLines()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.AspNetCore.Http" Version="2.3.9" />
                                    <PackageVersion Include="Microsoft.AspNetCore.WebUtilities" Version="2.3.14" />
                                    <PackageVersion Include="System.Diagnostics.PerformanceCounter" Version="4.7.0" />
                                    <PackageVersion Include="System.Diagnostics.EventLog" Version="4.7.1" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ComparesOnlyPinsUnderTheSameCondition()
    {
        return VerifyAsync("""
                           <Project>
                             <ItemGroup Condition="'$(TargetFramework)' == 'net10.0'">
                               <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                               <PackageVersion Include="Microsoft.Extensions.Logging" Version="{|E128326:10.0.14|}" />
                             </ItemGroup>
                             <ItemGroup Condition="'$(TargetFramework)' == 'net9.0'">
                               <PackageVersion Include="Microsoft.Extensions.Hosting" Version="9.0.7" />
                             </ItemGroup>
                             <ItemGroup>
                               <PackageVersion Include="Microsoft.Extensions.Options" Version="10.0.1" Condition="'$(Other)' == 'x'" />
                               <PackageVersion Include="Microsoft.Extensions.Primitives" Version="10.0.2" />
                             </ItemGroup>
                           </Project>
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReadsOnlyDirectoryPackagesProps()
    {
        return VerifyAsync(
            File("""
                     <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.14" />
                     <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.15" />
                 """),
            "Other.props");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MatchesTheFileNameWithoutCase()
    {
        return VerifyAsync(
            File("""
                     <PackageVersion Include="Microsoft.Extensions.Hosting" Version="{|E128326:10.0.14|}" />
                     <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.15" />
                 """),
            "directory.packages.props");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task KeepsMinorLinesApart()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.1.2" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentForPackagesThatVersionOnTheirOwnMinorLine()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.15" />
                                    <PackageVersion Include="Microsoft.Extensions.AmbientMetadata.Application" Version="10.0.1" />
                                    <PackageVersion Include="Microsoft.Extensions.AsyncState" Version="10.0.2" />
                                    <PackageVersion Include="Microsoft.Extensions.AuditReports" Version="10.0.3" />
                                    <PackageVersion Include="Microsoft.Extensions.Diagnostics.ExceptionSummarization" Version="10.0.4" />
                                    <PackageVersion Include="Microsoft.Extensions.Diagnostics.HealthChecks.Common" Version="10.0.5" />
                                    <PackageVersion Include="Microsoft.Extensions.Diagnostics.HealthChecks.ResourceUtilization" Version="10.0.6" />
                                    <PackageVersion Include="Microsoft.Extensions.ObjectPool.DependencyInjection" Version="10.0.7" />
                                    <PackageVersion Include="Microsoft.Extensions.StaticAnalysis" Version="10.0.8" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentOnTheMajorEightLine()
    {
        return VerifyAsync(File("""
                                    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="8.0.1" />
                                    <PackageVersion Include="Microsoft.Extensions.Logging" Version="8.0.34" />
                                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaysSilentOnMalformedXml()
    {
        return VerifyAsync("<Project><ItemGroup><PackageVersion Include=\"Microsoft.Extensions.Hosting\" Version=\"10.0.14\"");
    }
}
