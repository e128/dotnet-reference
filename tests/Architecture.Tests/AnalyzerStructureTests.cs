using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Architecture.Tests;

/// <summary>
///     Structural invariants for the analyzer package. A new analyzer lands in the
///     wrong assembly, skips its Initialize setup, or names an undeclared
///     diagnostic, and every rule test still passes. These tests close that gap.
/// </summary>
public sealed partial class AnalyzerStructureTests
{
    private static readonly Assembly AnalyzerAssembly = ProjectReferenceBaseline.Load("E128.Analyzers");
    private static readonly Assembly UnionAssembly = ProjectReferenceBaseline.Load("E128.Analyzers.Union");
    private static readonly Assembly FixerAssembly = ProjectReferenceBaseline.Load("E128.Analyzers.CodeFixers");

    [Fact]
    [Trait("Category", "CI")]
    public void AnalyzersLiveOnlyInTheAnalyzerAssemblies()
    {
        var analyzers = AnalyzerTypes().ToArray();

        Assert.NotEmpty(analyzers);
        Assert.All(analyzers, static analyzer =>
        {
            Assert.True(
                analyzer.Assembly == AnalyzerAssembly || analyzer.Assembly == UnionAssembly,
                $"{analyzer.FullName} is a DiagnosticAnalyzer outside the analyzer assemblies.");
        });
        Assert.Empty(TypesIn(FixerAssembly, typeof(DiagnosticAnalyzer)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FixersLiveOnlyInTheFixerAssembly()
    {
        var fixers = TypesIn(FixerAssembly, typeof(CodeFixProvider)).ToArray();

        Assert.NotEmpty(fixers);
        Assert.Empty(TypesIn(AnalyzerAssembly, typeof(CodeFixProvider)));
        Assert.Empty(TypesIn(UnionAssembly, typeof(CodeFixProvider)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void EveryAnalyzerEnablesConcurrencyAndSkipsGeneratedCode()
    {
        var missing = InitializeContractViolations();

        Assert.True(missing.Count is 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void EveryFixerNamesADeclaredDiagnostic()
    {
        var declared = DescriptorIds();
        var unknown = new List<string>();

        foreach (var fixer in TypesIn(FixerAssembly, typeof(CodeFixProvider)))
        {
            if (Instance(fixer) is not CodeFixProvider provider)
            {
                unknown.Add($"{fixer.Name}: cannot construct");
                continue;
            }

            Assert.NotEmpty(provider.FixableDiagnosticIds);
            foreach (var id in provider.FixableDiagnosticIds.Where(static id => id.StartsWith("E128", StringComparison.Ordinal)))
            {
                if (!declared.Contains(id))
                {
                    unknown.Add($"{fixer.Name}: {id}");
                }
            }
        }

        Assert.True(unknown.Count is 0, string.Join(Environment.NewLine, unknown));
    }

    /// <summary>
    ///     The descriptor category is a frozen function of the analyzer namespace.
    ///     A copy-pasted descriptor can carry the wrong category, and the release
    ///     metadata gate cannot see it when the release row drifted with it. The
    ///     map is the category allowlist: a new folder or a new category fails here.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public void EveryAnalyzerCategoryMatchesItsFolder()
    {
        var offenders = new List<string>();

        foreach (var analyzer in AnalyzerTypes())
        {
            if (Instance(analyzer) is not DiagnosticAnalyzer instance)
            {
                offenders.Add($"{analyzer.Name}: cannot construct");
                continue;
            }

            var folder = analyzer.Namespace?.Split('.') switch
            {
                { Length: > 0 } segments => segments[^1],
                _ => string.Empty
            };
            var allowed = new HashSet<string>(AllowedCategories(analyzer.Name, folder), StringComparer.Ordinal);

            foreach (var descriptor in instance.SupportedDiagnostics)
            {
                if (!allowed.Contains(descriptor.Category))
                {
                    offenders.Add($"{analyzer.Name}: category {descriptor.Category}, folder {folder}, allowed {string.Join(" or ", allowed)}");
                }
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders.Distinct(StringComparer.Ordinal)));
    }

    /// <summary>
    ///     A private helper named <c lang="csharp">Unwrap</c> is a local copy of a
    ///     shared unwrapper. The name hid 24 copies of the same loop before the
    ///     shared helpers took over. Name the contract instead, or call the shared
    ///     helper.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public async Task NoPrivateUnwrapHelper()
    {
        var offenders = new List<string>();
        var cancellationToken = TestContext.Current.CancellationToken;

        foreach (var file in RepositoryLayout.SourceFiles())
        {
            await foreach (var line in File.ReadLinesAsync(file, cancellationToken))
            {
                if (line.Contains(" Unwrap(", StringComparison.Ordinal)
                    && line.Contains("private ", StringComparison.Ordinal))
                {
                    offenders.Add(Path.GetRelativePath(RepositoryLayout.Root, file) + ": " + line.Trim());
                }
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    ///     A generic type-query name hides a local copy of a shared helper. Name
    ///     the contract instead, or call the shared helper.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public async Task NoGenericTypeQueryHelper()
    {
        string[] banned =
        [
            "private static bool IsDisposable(",
            "private static bool IsTaskLike(",
            "private static bool Implements("
        ];

        var cancellationToken = TestContext.Current.CancellationToken;
        var source = new StringBuilder();
        foreach (var file in RepositoryLayout.SourceFiles())
        {
            _ = source.Append(await File.ReadAllTextAsync(file, cancellationToken));
        }

        var text = source.ToString();
        var offenders = new List<string>(banned.Length);
        foreach (var needle in banned)
        {
            if (text.Contains(needle, StringComparison.Ordinal))
            {
                offenders.Add(needle);
            }
        }

        Assert.True(offenders.Count is 0, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    ///     A new analyzer can ship with no test at all, and the suite still passes.
    ///     Every analyzer type must be named as a whole identifier by some file in
    ///     the analyzer test project. The check reads text, so a name that appears
    ///     only in a comment counts. A type with no mention at all does not.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public async Task EveryAnalyzerIsNamedByATest()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var source = new StringBuilder();
        foreach (var file in AnalyzerTestFiles())
        {
            _ = source.Append(await File.ReadAllTextAsync(file, cancellationToken));
        }

        var text = source.ToString();
        var offenders = new List<string>();
        foreach (var analyzer in AnalyzerTypes())
        {
            var name = analyzer.Name;
            var arity = name.IndexOf('`', StringComparison.Ordinal);
            if (arity > 0)
            {
                name = name[..arity];
            }

            if (!ContainsIdentifier(text, name))
            {
                offenders.Add(analyzer.FullName ?? name);
            }
        }

        Assert.True(
            offenders.Count is 0,
            "An analyzer has no test that names it:" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    private static string[] AnalyzerTestFiles()
    {
        var directory = Path.Combine(RepositoryLayout.Root, "tests", "E128.Analyzers.Tests");
        return Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
    }

    private static bool ContainsIdentifier(string text, string identifier)
    {
        var index = 0;
        while ((index = text.IndexOf(identifier, index, StringComparison.Ordinal)) >= 0)
        {
            var before = index is 0 ? '\0' : text[index - 1];
            var end = index + identifier.Length;
            var after = end >= text.Length ? '\0' : text[end];
            if (!IsIdentifierChar(before) && !IsIdentifierChar(after))
            {
                return true;
            }

            index = end;
        }

        return false;
    }

    private static bool IsIdentifierChar(char value)
    {
        return char.IsLetterOrDigit(value) || value is '_';
    }

    private static List<string> InitializeContractViolations()
    {
        var missing = new List<string>();
        foreach (var analyzer in AnalyzerTypes())
        {
            var initialize = analyzer.GetMethod(
                "Initialize",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                [typeof(AnalysisContext)],
                null);

            if (initialize is null)
            {
                missing.Add($"{analyzer.Name}: Initialize");
                continue;
            }

            var calls = CalledMethodNames(initialize);
            if (!calls.Contains("EnableConcurrentExecution"))
            {
                missing.Add($"{analyzer.Name}: EnableConcurrentExecution");
            }

            if (!calls.Contains("ConfigureGeneratedCodeAnalysis"))
            {
                missing.Add($"{analyzer.Name}: ConfigureGeneratedCodeAnalysis");
            }
        }

        return missing;
    }

    private static IEnumerable<Type> AnalyzerTypes()
    {
        return TypesIn(AnalyzerAssembly, typeof(DiagnosticAnalyzer))
            .Concat(TypesIn(UnionAssembly, typeof(DiagnosticAnalyzer)));
    }

    private static object? Instance(Type type)
    {
        return Activator.CreateInstance(type);
    }

    private static IEnumerable<Type> TypesIn(Assembly assembly, Type baseType)
    {
        return LoadTypes(assembly)
            .Where(type => type is { IsAbstract: false, IsInterface: false }
                           && baseType.IsAssignableFrom(type));
    }

    private static Type[] LoadTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            throw new InvalidOperationException(
                $"Type load failed for {assembly.GetName().Name}.",
                exception);
        }
    }

    private static ImmutableHashSet<string> DescriptorIds()
    {
        var ids = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var analyzer in AnalyzerTypes())
        {
            if (Instance(analyzer) is not DiagnosticAnalyzer instance)
            {
                continue;
            }

            foreach (var descriptor in instance.SupportedDiagnostics)
            {
                _ = ids.Add(descriptor.Id);
            }
        }

        return ids.ToImmutable();
    }

    private static ImmutableArray<string> AllowedCategories(string typeName, string folder)
    {
        // The missing match timeout is a denial-of-service risk, so that one descriptor reports in Security.
        if (string.Equals(typeName, "GeneratedRegexAnalyzer", StringComparison.Ordinal))
        {
            return ["E128-Reliability", "E128-Security"];
        }

        return folder switch
        {
            "Design" or "FileSystem" => ["E128-Design"],
            "Maintainability" => ["E128-Maintainability"],
            "Performance" => ["E128-Performance"],
            "Reliability" => ["E128-Reliability"],
            "Security" => ["E128-Security"],
            "Style" => ["E128-Style"],
            "Testing" => ["E128-Testing"],
            "Unsafe" => ["E128-Unsafe"],
            _ => [$"unknown folder '{folder}'"]
        };
    }

    private static HashSet<string> CalledMethodNames(MethodInfo method)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var body = method.GetMethodBody();
        var bytes = body?.GetILAsByteArray();
        if (bytes is null)
        {
            return names;
        }

        var module = method.Module;
        var index = 0;
        while (index + 4 < bytes.Length)
        {
            if (bytes[index] is not (0x28 or 0x6F))
            {
                index++;
                continue;
            }

            var token = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(index + 1));
            try
            {
                if (module.ResolveMethod(token) is MethodInfo called)
                {
                    _ = names.Add(called.Name);
                }
            }
            catch (ArgumentException)
            {
                // A token can address metadata rather than a method.
            }

            index += 5;
        }

        return names;
    }
}
