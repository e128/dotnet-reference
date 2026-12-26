using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class BranchCoverageExtraCodeFixersDirectTests
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskWhenAll_Fix_SkipsAParameterWithoutAType()
    {
        const string source = """
            using System.Linq;
            using System.Net.Http;
            using System.Threading;
            using System.Threading.Tasks;

            class C
            {
                async Task M(bad, CancellationToken stopToken, string[] urls, HttpClient client)
                {
                    await Task.WhenAll(urls.Select(async url => await client.GetAsync(url)));
                }
            }
            """;
        const string anchor = "Task.WhenAll(urls.Select(async url => await client.GetAsync(url)))";

        using var run = await RunAsync<TaskWhenAllCancellationPropagationCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128038",
            languageVersion: LanguageVersion.Preview);
        _ = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task UnawaitedSwitch_NoFix_WhenTheNameIsTheReceiverOfAMemberAccess()
    {
        const string source = """
            using System.Threading.Tasks;

            class Gate
            {
                public Task SwitchToMainThreadAsync() => Task.CompletedTask;
            }

            class C
            {
                private readonly Gate jtf = new();

                private async Task M()
                {
                    jtf.SwitchToMainThreadAsync();
                    await Task.Yield();
                }
            }
            """;

        using var run = await RunAsync<UnawaitedSwitchToMainThreadCodeFixProvider>(
            source,
            "jtf.SwitchToMainThreadAsync();",
            0,
            3,
            "E128304");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task UnawaitedSwitch_Fix_WhenTheInvocationHasASimpleName()
    {
        const string source = """
            using System.Threading.Tasks;

            class C
            {
                private Task SwitchToMainThreadAsync() => Task.CompletedTask;

                private async Task M()
                {
                    SwitchToMainThreadAsync();
                    await Task.Yield();
                }
            }
            """;
        const string anchor = "SwitchToMainThreadAsync";

        using var run = await RunAsync<UnawaitedSwitchToMainThreadCodeFixProvider>(
            source,
            anchor + "();",
            0,
            anchor.Length,
            "E128304");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains("await SwitchToMainThreadAsync();", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task UnawaitedSwitch_NoFix_WhenTheInvocationIsNotAnExpressionStatement()
    {
        const string source = """
            using System.Threading.Tasks;

            class Gate
            {
                public Task SwitchToMainThreadAsync() => Task.CompletedTask;
            }

            class C
            {
                private readonly Gate jtf = new();

                private async Task M()
                {
                    var pending = jtf.SwitchToMainThreadAsync();
                    await pending;
                    await Task.Yield();
                }
            }
            """;
        const string anchor = "SwitchToMainThreadAsync";

        using var run = await RunAsync<UnawaitedSwitchToMainThreadCodeFixProvider>(
            source,
            "jtf." + anchor + "()",
            "jtf.".Length,
            anchor.Length,
            "E128304");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task UnawaitedSwitch_NoFix_WhenTheNameIsNotPartOfAnInvocation()
    {
        const string source = """
            using System.Threading.Tasks;

            class Gate
            {
                public Task SwitchToMainThreadAsync() => Task.CompletedTask;
            }

            class C
            {
                private readonly Gate jtf = new();

                private async Task M()
                {
                    var copy = jtf;
                    await Task.Yield();
                }
            }
            """;

        using var run = await RunAsync<UnawaitedSwitchToMainThreadCodeFixProvider>(
            source,
            "var copy = jtf;",
            "var copy = ".Length,
            3,
            "E128304");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenDiagnosticIsNotOnAnInvocation()
    {
        using var run = await RunCacheAsync("class C { void M() { } }", "class C", "class ".Length, 1);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenInvocationIsNotAFileWrite()
    {
        const string source = """
            class Store
            {
                void Save() { Helper(); }
                void Helper() { }
            }
            """;

        using var run = await RunCacheAsync(source, "Helper()", 0, "Helper()".Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenFileMethodIsNotAWrite()
    {
        const string source = """
            using System.IO;
            class Store
            {
                private readonly string _path = "cache.json";
                string Load() => File.ReadAllText(_path);
            }
            """;

        using var run = await RunCacheAsync(source, "File.ReadAllText(_path)", 0, "File.ReadAllText(_path)".Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenInvocationIsUnresolved()
    {
        const string source = """
            class Store
            {
                void Save() { Missing(); }
            }
            """;

        using var run = await RunCacheAsync(source, "Missing()", 0, "Missing()".Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenThePathArgumentIsNamed()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    File.WriteAllText(path: _path, contents: JsonSerializer.Serialize(entry));
                }
            }
            """;
        const string anchor = "File.WriteAllText(path: _path, contents: JsonSerializer.Serialize(entry))";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenTheWriteStatementCarriesAComment()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    File.WriteAllText(_path, /* keep */ JsonSerializer.Serialize(entry));
                }
            }
            """;
        const string anchor = "File.WriteAllText(_path, /* keep */ JsonSerializer.Serialize(entry))";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenAllTempNamesAreTaken()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    var cacheTemp = 1;
                    var __cacheTemp = 2;
                    var __cacheTempPath = 3;
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                    _ = cacheTemp + __cacheTemp + __cacheTempPath;
                }
            }
            """;
        const string anchor = "File.WriteAllText(_path, JsonSerializer.Serialize(entry))";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenTheWriteSitsInALambdaBody()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    Action write = () => File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                    write();
                }
            }
            """;
        const string anchor = "File.WriteAllText(_path, JsonSerializer.Serialize(entry))";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenAwaitWriteSitsInAnAssignment()
    {
        const string source = CachePrelude + CacheStoreStart + """
                async Task SaveAsync(Entry entry)
                {
                    _ = await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(entry));
                }
            }
            """;
        const string anchor = "File.WriteAllTextAsync(_path, JsonSerializer.Serialize(entry))";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenTheWriteIsInvokedThroughAStaticImport()
    {
        const string prelude = "using static System.IO.File;\n" + CachePrelude;
        const string source = prelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    WriteAllText(_path, JsonSerializer.Serialize(entry));
                }
            }
            """;
        const string anchor = "WriteAllText(_path, JsonSerializer.Serialize(entry))";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationIsNotAUsingDeclaration()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    var stream = File.Create(_path);
                    JsonSerializer.Serialize(stream, entry);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationHasMultipleVariables()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using var first = File.Create(_path), second = File.Create(_path);
                    JsonSerializer.Serialize(first, entry);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationCarriesAComment()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using var stream = /* keep */ File.Create(_path);
                    JsonSerializer.Serialize(stream, entry);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationHasNoFollowingStatement()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save()
                {
                    using var stream = File.Create(_path);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationIsFollowedByANonExpressionStatement()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using var stream = File.Create(_path);
                    if (stream.CanRead)
                    {
                        JsonSerializer.Serialize(stream, entry);
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenTheFollowingSerializeCarriesAComment()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using var stream = File.Create(_path);
                    JsonSerializer.Serialize(stream, /* keep */ entry);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenTheFollowingSerializeDoesNotUseTheStream()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using var stream = File.Create(_path);
                    JsonSerializer.Serialize(new object(), entry);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationHasAllTempNamesTaken()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    var cacheTemp = 1;
                    var __cacheTemp = 2;
                    var __cacheTempPath = 3;
                    using var stream = File.Create(_path);
                    JsonSerializer.Serialize(stream, entry);
                    _ = cacheTemp + __cacheTemp + __cacheTempPath;
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenUsingStatementCreateIsBraceless()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using (var stream = File.Create(_path))
                        JsonSerializer.Serialize(stream, entry);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenUsingStatementCreateHasAnEmptyBlock()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using (var stream = File.Create(_path))
                    {
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenUsingStatementCreateHasMultipleVariables()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using (var first = File.Create(_path), second = File.Create(_path))
                    {
                        JsonSerializer.Serialize(first, entry);
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenUsingStatementCreateCarriesAComment()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using (var stream = File.Create(_path))
                    {
                        JsonSerializer.Serialize(stream, /* keep */ entry);
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenUsingStatementBlockDoesNotSerializeTheStream()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using (var stream = File.Create(_path))
                    {
                        JsonSerializer.Serialize(new object(), entry);
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenUsingStatementHasAllTempNamesTaken()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    var cacheTemp = 1;
                    var __cacheTemp = 2;
                    var __cacheTempPath = 3;
                    using (var stream = File.Create(_path))
                    {
                        JsonSerializer.Serialize(stream, entry);
                    }
                    _ = cacheTemp + __cacheTemp + __cacheTempPath;
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_Fix_PlansANonAwaitUsingDeclaration()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using var stream = File.Create(_path);
                    JsonSerializer.Serialize(stream, entry);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        _ = Assert.Single(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_Fix_PlansAnAwaitUsingStatement()
    {
        const string source = CachePrelude + CacheStoreStart + """
                async Task SaveAsync(Entry entry)
                {
                    await using (var stream = File.Create(_path))
                    {
                        await JsonSerializer.SerializeAsync(stream, entry);
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        _ = Assert.Single(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_Fix_InASwitchSectionReplacesTheDeclarationAndSerialize()
    {
        const string source = CachePrelude + CacheStoreStart + """
                async Task SaveAsync(Entry entry, bool flag)
                {
                    switch (flag)
                    {
                        case true:
                            await using var stream = File.Create(_path);
                            await JsonSerializer.SerializeAsync(stream, entry);
                            break;
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains("cacheTemp", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationSitsInAForInitializer()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    for (var stream = File.Create(_path); ; )
                    {
                        JsonSerializer.Serialize(stream, entry);
                        break;
                    }
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateIsAssignedToAnExistingVariable()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save()
                {
                    Stream stream;
                    stream = File.Create(_path);
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task CacheFile_NoFix_WhenCreateDeclarationFollowsExistingCreateUse()
    {
        const string source = CachePrelude + CacheStoreStart + """
                void Save(Entry entry)
                {
                    using var stream = File.Create(_path);
                    JsonSerializer.Serialize(stream, entry);
                    stream.Flush();
                }
            }
            """;
        const string anchor = "File.Create(_path)";

        using var run = await RunCacheAsync(source, anchor, 0, anchor.Length);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task PoolRent_NoFix_WhenDiagnosticIsNotOnAnInvocation()
    {
        using var run = await RunAsync<PoolRentCapacityGuardCodeFixProvider>(
            "class C { void M() { } }",
            "class C",
            0,
            "class C".Length,
            "E128070");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task PoolRent_NoFix_WhenRentHasTwoArguments()
    {
        const string source = """
            using System.Buffers;
            class C
            {
                void M(int size)
                {
                    var pool = ArrayPool<char>.Shared;
                    var buf = pool.Rent(size, size);
                }
            }
            """;
        const string anchor = "pool.Rent(size, size)";

        using var run = await RunAsync<PoolRentCapacityGuardCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128070");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ProcessKillCatch_NoFix_WhenDiagnosticIsOutsideACatch()
    {
        using var run = await RunAsync<ProcessKillCatchCodeFixProvider>(
            "class C { void M() { } }",
            "M",
            0,
            1,
            "E128429");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ProcessKillCatch_NoFix_WhenCatchHasNoFilter()
    {
        const string source = """
            using System;
            class C
            {
                void M()
                {
                    try { }
                    catch (Exception) { }
                }
            }
            """;

        using var run = await RunAsync<ProcessKillCatchCodeFixProvider>(
            source,
            "Exception",
            0,
            "Exception".Length,
            "E128429");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ProcessKillCatch_NoFix_WhenFilterIsNotAPattern()
    {
        const string source = """
            using System;
            class C
            {
                void M()
                {
                    try { }
                    catch (Exception ex) when (ex == null) { }
                }
            }
            """;

        using var run = await RunAsync<ProcessKillCatchCodeFixProvider>(
            source,
            "ex == null",
            0,
            "ex == null".Length,
            "E128429");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ProcessKillCatch_NoFix_WhenTryHasNoTreeKill()
    {
        const string source = """
            using System;
            using System.ComponentModel;
            class C
            {
                void M()
                {
                    try { }
                    catch (Exception ex) when (ex is Win32Exception) { }
                }
            }
            """;

        using var run = await RunAsync<ProcessKillCatchCodeFixProvider>(
            source,
            "ex is Win32Exception",
            0,
            "ex is Win32Exception".Length,
            "E128429");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ProcessKillCatch_Fix_AddsMissingTypesToDeclarationPattern()
    {
        const string source = """
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is Win32Exception win32) { }
                }
            }
            """;
        const string anchor = "ex is Win32Exception win32";

        using var run = await RunAsync<ProcessKillCatchCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128429");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains(
            "ex is Win32Exception win32 or AggregateException or NotSupportedException or InvalidOperationException",
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ProcessKillCatch_Fix_AddsMissingTypesToParenthesizedPattern()
    {
        const string source = """
            using System;
            using System.ComponentModel;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is (Win32Exception)) { }
                }
            }
            """;
        const string anchor = "ex is (Win32Exception)";

        using var run = await RunAsync<ProcessKillCatchCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128429");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains(
            "ex is (Win32Exception) or AggregateException or NotSupportedException or InvalidOperationException",
            text,
            StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ProcessKillCatch_Fix_AddsMissingTypesToNullConstantPattern()
    {
        const string source = """
            using System;
            using System.Diagnostics;
            class C
            {
                void M(Process process)
                {
                    try { process.Kill(true); }
                    catch (Exception ex) when (ex is null) { }
                }
            }
            """;
        const string anchor = "ex is null";

        using var run = await RunAsync<ProcessKillCatchCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128429");
        var changed = await run.ApplyFirstAsync(TestContext.Current.CancellationToken);
        var text = (await changed.GetTextAsync(TestContext.Current.CancellationToken)).ToString();

        Assert.Contains(
            "ex is null or AggregateException or NotSupportedException or Win32Exception or InvalidOperationException",
            text,
            StringComparison.Ordinal);
    }

    private static Task<ProviderRun> RunCacheAsync(string storeSource, string anchor, int offset, int length)
    {
        return RunAsync<CacheFileWrittenInPlaceCodeFixProvider>(
            storeSource,
            anchor,
            offset,
            length,
            "E128422");
    }

}
