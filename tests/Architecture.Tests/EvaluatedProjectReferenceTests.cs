using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Checks the evaluated <c lang="csharp">ProjectReference</c> items of each production project
///     against the frozen direct edges. Evaluation applies imported props and targets, so a compile
///     reference that <c lang="text">Directory.Build.targets</c> adds to every project shows up here and not in
///     the raw project file. Analyzer-only edges carry <c lang="xml">OutputItemType="Analyzer"</c> or
///     <c lang="xml">ReferenceOutputAssembly="false"</c> and are not compile references.
/// </summary>
public sealed class EvaluatedProjectReferenceTests
{
    private const string AnalyzerOnlyItems = /*lang=json,strict*/ """
        {
          "Items": {
            "ProjectReference": [
              { "Identity": "..\\E128.Analyzers\\E128.Analyzers.csproj" },
              {
                "Identity": "D:\\repo\\src\\E128.Analyzers\\E128.Analyzers.csproj",
                "OutputItemType": "Analyzer",
                "ReferenceOutputAssembly": "false"
              },
              {
                "Identity": "/repo/src/E128.Analyzers.Union/E128.Analyzers.Union.csproj",
                "OutputItemType": "Analyzer",
                "ReferenceOutputAssembly": "false"
              },
              {
                "Identity": "/repo/src/Build.Only/Build.Only.csproj",
                "ReferenceOutputAssembly": "FALSE"
              }
            ]
          }
        }
        """;

    [Theory]
    [Trait("Category", "CI")]
    [MemberData(nameof(ProjectReferenceGraphTests.Projects), MemberType = typeof(ProjectReferenceGraphTests))]
    public async Task EvaluatedCompileReferences_MatchTheFrozenGraph(string project)
    {
        var json = await EvaluatedProjectGraph.EvaluateProjectReferencesAsync(
            Path.Combine(RepositoryLayout.Root, "src", project, project + ".csproj"),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            ProjectReferenceGraphTests.DirectReferences[project].Order(StringComparer.Ordinal),
            EvaluatedProjectGraph.CompileReferences(json),
            StringComparer.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void CompileReferences_ExcludeAnalyzerOnlyAndBuildOnlyEdges()
    {
        Assert.Equal(["E128.Analyzers"], EvaluatedProjectGraph.CompileReferences(AnalyzerOnlyItems), StringComparer.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void CompileReferences_AreEmpty_WhenTheProjectHasNoProjectReferenceItems()
    {
        Assert.Empty(EvaluatedProjectGraph.CompileReferences(/*lang=json,strict*/ """{ "Items": {} }"""));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task EvaluatedCompileReferences_IncludeAnUnusedReferenceAddedByAnImportedTarget()
    {
        var directory = Directory.CreateTempSubdirectory("evaluated-project-graph-");
        try
        {
            var project = Path.Combine(directory.FullName, "Sample.csproj");
            await File.WriteAllTextAsync(
                project,
                """<Project><Import Project="Shared.targets" /></Project>""",
                TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(
                Path.Combine(directory.FullName, "Shared.targets"),
                """
                <Project>
                  <ItemGroup>
                    <ProjectReference Include="Unused.Core.csproj" />
                    <ProjectReference Include="Analysis.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
                  </ItemGroup>
                </Project>
                """,
                TestContext.Current.CancellationToken);

            var json = await EvaluatedProjectGraph.EvaluateProjectReferencesAsync(
                project,
                TestContext.Current.CancellationToken);

            Assert.Empty(XDocument.Load(project).Descendants("ProjectReference"));
            Assert.Equal(["Unused.Core"], EvaluatedProjectGraph.CompileReferences(json), StringComparer.Ordinal);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
