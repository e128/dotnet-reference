# Architecture Tests

Complete Unused Dependencies first. Confirm removals with a normal build and actual test
execution after all dependency edits. Record retained or restored references with reasons.
Capture no baseline from the pre-cleanup graph or from unvalidated removals. A flagged
reference that cleanup retained stays in the baseline, so list it for review.

Establish the initial project-boundary baseline automatically from the cleaned graph. Add
missing enforcement even when an architecture test project already exists. Leave the
baseline and tests uncommitted for inspection. Preserve existing manual rules. Initial
creation needs no separate approval checkpoint. Updating an established baseline does.

1. **Classify projects.** Inventory tracked and non-ignored new `.csproj` files. Read their
   effective framework, test, and project-reference settings. Exclude test and other
   non-production projects from production boundaries.
2. **Capture the cleaned graph.** Resolve each production project `AssemblyName` and
   effective `ProjectReference` items with `dotnet msbuild`. Evaluate imports and
   conditions for each target framework. Freeze assembly identities and each project
   direct production references. Tests derive the transitive closure. Report
   framework-specific differences and resolve ambiguous rules before generation.
3. **Inspect existing enforcement.** Find an actual architecture test project and read its
   loader and executable rules. A `TngTech.ArchUnitNET` package or central
   `PackageVersion` alone proves no enforcement. Reuse the existing project and
   conventions. When a project-boundary baseline already covers this graph, run it without
   rewriting it. When that baseline differs, report the diff and ask before updating it.
   Do not mistake naming, sealing, or namespace rules for a project-boundary baseline.
4. **Choose the framework.** Preserve the existing architecture project framework and
   runner. Otherwise use the most common framework among test projects and report the
   choice. When no framework exists, create nothing. Setup adds no test framework. When no
   forbidden production dependency exists, report boundary checks as not applicable, not
   enforced.
5. **Place missing enforcement.** Reuse the existing architecture project, adding a
   separate boundary file without overwriting its loader or rules. Otherwise create
   `tests/Architecture.Tests`, or use the directory that already holds all test projects.
   Use nonconflicting filenames and class names.
6. **Pick the package.** Reuse a compatible existing ArchUnitNET integration and its
   version. When missing, resolve the newest stable version from
   `https://api.nuget.org/v3-flatcontainer/<lowercase-id>/index.json`, excluding versions
   that contain `-`. Stop and report when the lookup fails.

    | Framework | Package | Usings | Class attribute | Test attribute |
    |---|---|---|---|---|
    | xUnit v3 | `TngTech.ArchUnitNET.xUnitV3` | `ArchUnitNET.xUnitV3`, `Xunit` | none | `[Fact]` |
    | xUnit v2 | `TngTech.ArchUnitNET.xUnit` | `ArchUnitNET.xUnit`, `Xunit` | none | `[Fact]` |
    | NUnit | `TngTech.ArchUnitNET.NUnit` | `ArchUnitNET.NUnit`, `NUnit.Framework` | `[TestFixture]` | `[Test]` |
    | MSTest | `TngTech.ArchUnitNET` (core) | `System`, `System.Linq`, `Microsoft.VisualStudio.TestTools.UnitTesting` | `[TestClass]` | `[TestMethod]` |

    For MSTest use core ArchUnitNET with an MSTest assert. The MSTestV2 adapter fails on
    MSTest 4 with `FileNotFoundException` for
    `Microsoft.VisualStudio.TestPlatform.TestFramework`.
7. **Wire the project.** When creating a project, copy target frameworks, framework package
   references, and runner settings from an existing test project. Resolve inherited
   frameworks rather than silently dropping them. Add only missing references to production
   projects in the baseline. Under Central Package Management, add only missing adapter
   versions to `Directory.Packages.props` and omit `Version` on references. Verify legacy
   markers before edits and preserve their blocks.
8. **Freeze the rules.** Add one boundary file, `ProjectBoundaryTests.cs` when that name is
   free. It holds a frozen map of each production project direct production references,
   keyed by assembly name. The map is the only data source. Adapt namespaces and test
   attributes to repository conventions, and load all baseline production assemblies, not
   only those in an existing partial loader. Write three data-driven tests over the map.

    - **Type rule.** For each project, derive the allowed set from the transitive closure
      of the map. Forbid dependencies on every other baseline project, excluding the
      project itself. Derive a rule only when the forbidden set is nonempty. Never emit a
      rule with an empty `ResideInAssembly()` argument.
    - **Edges match the project file.** Parse the `ProjectReference` items in the project
      `.csproj` and compare their file stems with the frozen direct references. This
      catches an added edge and an unused edge that compiled types never expose. Split each
      `Include` value on both `\` and `/` before taking the stem, because `Path` on Linux
      does not treat `\` as a separator.
    - **Discovery.** Find the repository root by walking up from the test output folder to
      the solution file. Compare the stems of the production `.csproj` files under the
      source folder with the map keys plus a named exclusion list. Give each exclusion a
      reason, such as a project with no C# sources.

    The edge and discovery tests read project files at test time, so they do not evaluate
    MSBuild conditions or imports. A conditional `ProjectReference` fails the edge test
    until the map records it. An untracked local `.csproj` under the source folder fails
    discovery. Report both limits. Capture the map from the evaluated graph in step 2 and
    confirm it equals the `.csproj` items before the first run. Do not regenerate the map
    on reruns. Record later graph changes for explicit review.

Do not add broad namespace exclusions to suppress architecture failures. When a
compiler-generated framework type causes a confirmed false positive, identify the exact
type and exclude only that fully qualified type from the affected subject rule. Add
controls that verify representative production types remain covered and that a forbidden
project dependency still fails. Record the type, failure evidence, exclusion, and control
results under `steps.architecture` and `authorized_suppressions`. When the exact cause or
controls cannot be established, preserve the failure, mark the architecture step
`deferred`, and continue unrelated setup where possible. Failed required final checks still
stop completion.

9. **Add to the solution.** Use the solution selected during Baseline Check. Add the
   architecture project only when absent. When no solution exists, report that fact and
   verify the architecture project separately. Verify that the architecture project
   receives the SDK and Meziantou policies and the permanent ReferenceTrimmer
   symbol-analysis policy. Add missing references through their existing package owners.
   Write generated source that satisfies those policies, for example with an explicit
   comparer for dictionaries and string comparisons, rather than adding suppressions. The
   generated tests use production projects only through `Assembly.Load`, so
   ReferenceTrimmer reports their `ProjectReference` items. Add `NoWarn="RT0002"` to each
   generated architecture `ProjectReference` as a reflection-backed runtime exception
   under the Unused Dependencies preauthorization, and record each under
   `authorized_suppressions`. Record the evidence under `steps.architecture`.

Shape of the generated file, with `<Project>` and `<Reference>` assembly names. Use the
data-driven attribute of the chosen framework: NUnit `TestCaseSource`, xUnit `MemberData`,
or MSTest `DynamicData`.

```csharp
// ProjectBoundaryTests.cs (add the usings and attributes from the table)
using System.Reflection;
using System.Xml.Linq;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Architecture.Tests;

/// <summary>A production project must not use a first-party production project outside its
/// transitive references, and its ProjectReference items must match the frozen direct edges.</summary>
public sealed class ProjectBoundaryTests
{
    private static readonly Dictionary<string, string[]> DirectReferences = new(StringComparer.Ordinal)
    {
        ["<Project>"] = ["<Reference>"],
    };

    private static readonly string[] ExcludedProjects =
    [
        "<Project>", // <reason, for example: no C# sources>
    ];

    private static readonly ArchUnitNET.Domain.Architecture Model =
        new ArchLoader().LoadAssemblies(DirectReferences.Keys.Select(Load).ToArray()).Build();

    public static IEnumerable<string> Projects => DirectReferences.Keys;

    [Test] // data-driven over Projects
    public void Types_depend_only_on_their_transitive_project_references(string project)
    {
        var allowed = Closure(project);
        var forbidden = DirectReferences.Keys.Where(n => !string.Equals(n, project, StringComparison.Ordinal) && !allowed.Contains(n)).Select(Load).ToArray();
        IArchRule rule = Types()
            .That().ResideInAssembly(Load(project))
            .Should().NotDependOnAny(Types().That().ResideInAssembly(forbidden[0], forbidden[1..]));

        rule.Check(Model);
    }

    [Test] // data-driven over Projects
    public void Project_file_references_match_the_frozen_graph(string project)
    {
        var actual = XDocument.Load(ProjectFile(project)).Descendants("ProjectReference")
            .Select(item => Path.GetFileNameWithoutExtension(((string)item.Attribute("Include")!).Replace('\\', '/')));

        Assert.That(actual, Is.EquivalentTo(DirectReferences[project]));
    }

    [Test]
    public void Every_production_project_is_in_the_frozen_graph_or_excluded() { /* compare discovered stems with keys + ExcludedProjects */ }

    private static Assembly Load(string name) => Assembly.Load(new AssemblyName(name));
    // Closure(project): walk DirectReferences transitively. ProjectFile(project): the discovered .csproj path.
}
```

For a project whose forbidden set is empty, skip the type rule with a pass message, or
exclude it from the data source. For MSTest, replace `rule.Check(Model);` with:

```csharp
var failed = rule.Evaluate(Model).Where(result => !result.Passed).Select(result => result.Description).ToList();
Assert.AreEqual(0, failed.Count, string.Join(Environment.NewLine, failed));
```

Write each file with the repository line endings and no hash header.

The frozen map and the edge test check the declared graph against the project files at test
time. They do not evaluate MSBuild conditions or imports. Compare the evaluated graph with
the map on setup reruns and when you review project or reference changes, including added
and removed projects and edges. Require approval before updating an established baseline.
Do not claim that boundary tests prove the evaluated graph is unchanged.

Build and run every applicable architecture test project, including reused projects. Run
them on Linux when CI does, because path handling differs from macOS and Windows. Confirm
that boundary cases are discovered and executed. A zero exit code alone proves that no
test ran. Record dependency-cleanup evidence, the frozen graph, reused projects, added
files, package versions, rule scope, test counts, and results under `architecture`. A
generated reference to an executable or web project can fail to build. Report it and ask.
Mention namespace-layer ideas as suggestions only, and generate no namespace rules.
