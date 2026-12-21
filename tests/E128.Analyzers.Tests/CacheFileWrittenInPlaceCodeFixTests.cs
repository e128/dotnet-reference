using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CacheFileWrittenInPlaceCodeFixTests
{
    private const string Usings = """
        using System.IO;
        using System.Text.Json;
        using System.Threading;
        using System.Threading.Tasks;

        internal sealed class Entry
        {
            public string Name { get; set; } = string.Empty;
        }

        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesCreateDeclarationAndSerialize()
    {
        return CodeFixTestRunner.RunAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public async Task SaveAsync(Entry entry, CancellationToken token)
                {
                    await using var stream = {|E128422:File.Create(_path)|};
                    await JsonSerializer.SerializeAsync(stream, entry, cancellationToken: token);
                }

                public async Task<Entry> LoadAsync(CancellationToken token)
                {
                    var text = await File.ReadAllTextAsync(_path, token);
                    return JsonSerializer.Deserialize<Entry>(text) ?? new Entry();
                }
            }
            """,
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public async Task SaveAsync(Entry entry, CancellationToken token)
                {
                    {
                        var cacheTemp = new FileInfo($"{_path}.{Path.GetRandomFileName()}.tmp");
                        try
                        {
                            await using (var stream = File.Create(cacheTemp.FullName))
                            {
                                await JsonSerializer.SerializeAsync(stream, entry, cancellationToken: token);
                            }

                            File.Move(cacheTemp.FullName, _path, overwrite: true);
                        }
                        finally
                        {
                            try
                            {
                                File.Delete(cacheTemp.FullName);
                            }
                            catch (IOException)
                            {
                            }
                        }
                    }
                }

                public async Task<Entry> LoadAsync(CancellationToken token)
                {
                    var text = await File.ReadAllTextAsync(_path, token);
                    return JsonSerializer.Deserialize<Entry>(text) ?? new Entry();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesCreateUsingStatement()
    {
        return CodeFixTestRunner.RunAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    using (var stream = {|E128422:File.Create(_path)|})
                    {
                        JsonSerializer.Serialize(stream, entry);
                    }
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path)) ?? new Entry();
                }
            }
            """,
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {
                        var cacheTemp = new FileInfo($"{_path}.{Path.GetRandomFileName()}.tmp");
                        try
                        {
                            using (var stream = File.Create(cacheTemp.FullName))
                            {
                                JsonSerializer.Serialize(stream, entry);
                            }

                            File.Move(cacheTemp.FullName, _path, overwrite: true);
                        }
                        finally
                        {
                            try
                            {
                                File.Delete(cacheTemp.FullName);
                            }
                            catch (IOException)
                            {
                            }
                        }
                    }
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path)) ?? new Entry();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesWriteAllText()
    {
        return CodeFixTestRunner.RunAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path)) ?? new Entry();
                }
            }
            """,
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {
                        var cacheTemp = new FileInfo($"{_path}.{Path.GetRandomFileName()}.tmp");
                        try
                        {
                            File.WriteAllText(cacheTemp.FullName, JsonSerializer.Serialize(entry));
                            File.Move(cacheTemp.FullName, _path, overwrite: true);
                        }
                        finally
                        {
                            try
                            {
                                File.Delete(cacheTemp.FullName);
                            }
                            catch (IOException)
                            {
                            }
                        }
                    }
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path)) ?? new Entry();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PreservesAwaitOnWriteAllTextAsync()
    {
        return CodeFixTestRunner.RunAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public async Task SaveAsync(Entry entry)
                {
                    await {|E128422:File.WriteAllTextAsync(_path, JsonSerializer.Serialize(entry))|};
                }

                public async Task<Entry> LoadAsync()
                {
                    return JsonSerializer.Deserialize<Entry>(await File.ReadAllTextAsync(_path)) ?? new Entry();
                }
            }
            """,
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public async Task SaveAsync(Entry entry)
                {
                    {
                        var cacheTemp = new FileInfo($"{_path}.{Path.GetRandomFileName()}.tmp");
                        try
                        {
                            await File.WriteAllTextAsync(cacheTemp.FullName, JsonSerializer.Serialize(entry));
                            File.Move(cacheTemp.FullName, _path, overwrite: true);
                        }
                        finally
                        {
                            try
                            {
                                File.Delete(cacheTemp.FullName);
                            }
                            catch (IOException)
                            {
                            }
                        }
                    }
                }

                public async Task<Entry> LoadAsync()
                {
                    return JsonSerializer.Deserialize<Entry>(await File.ReadAllTextAsync(_path)) ?? new Entry();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThePathIsNotSimple()
    {
        return CodeFixTestRunner.NoFixAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "state";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(Path.Combine(_path, "cache.json"), JsonSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path)) ?? new Entry();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheMethodReadsExistingState()
    {
        return CodeFixTestRunner.NoFixAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    var exists = File.Exists(_path);
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path)) ?? new Entry();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheMethodCatchesExceptions()
    {
        return CodeFixTestRunner.NoFixAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    try
                    {
                        {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                    }
                    catch (IOException)
                    {
                    }
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path)) ?? new Entry();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheStreamIsUsedAfterSerialize()
    {
        return CodeFixTestRunner.NoFixAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public async Task SaveAsync(Entry entry)
                {
                    await using var stream = {|E128422:File.Create(_path)|};
                    await JsonSerializer.SerializeAsync(stream, entry);
                    await stream.FlushAsync();
                }

                public async Task<Entry> LoadAsync()
                {
                    return JsonSerializer.Deserialize<Entry>(await File.ReadAllTextAsync(_path)) ?? new Entry();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAtomicMoveApiIsMissing()
    {
        return CodeFixTestRunner.NoFixAsync<CacheFileWrittenInPlaceAnalyzer, CacheFileWrittenInPlaceCodeFixProvider>(
            """
            using System.IO;

            internal sealed class Entry
            {
                public string Name { get; set; } = string.Empty;
            }

            internal static class StateSerializer
            {
                public static string Serialize(Entry entry) => string.Empty;
            }

            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, StateSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return new Entry { Name = File.ReadAllText(_path) };
                }
            }
            """,
            ReferenceAssemblies.NetStandard.NetStandard20);
    }
}
