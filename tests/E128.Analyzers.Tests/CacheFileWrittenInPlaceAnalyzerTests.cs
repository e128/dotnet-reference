using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CacheFileWrittenInPlaceAnalyzerTests
{
    private const string Usings = """
        using System;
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
    public Task Reports_WhenFileCreateWritesSerializedStateInPlace()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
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
                    return JsonSerializer.Deserialize<Entry>(text);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFileCreateSitsInAUsingStatement()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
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
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWriteAllTextWritesSerializedStateInPlace()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWriteAllTextAsyncWritesSerializedStateInPlace()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public async Task SaveAsync(Entry entry)
                {
                    await {|E128422:File.WriteAllTextAsync(_path, JsonSerializer.Serialize(entry))|};
                }

                public async Task<Entry> LoadAsync()
                {
                    return JsonSerializer.Deserialize<Entry>(await File.ReadAllTextAsync(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWriteAllBytesWritesSerializedStateInPlace()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllBytes(_path, JsonSerializer.SerializeToUtf8Bytes(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllBytes(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenWriteAllLinesWritesSerializedStateInPlace()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.jsonl";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllLines(_path, new[] { JsonSerializer.Serialize(entry) })|};
                }

                public string[] Load()
                {
                    return File.ReadAllLines(_path);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePathIsAProperty()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private static string StoragePath => "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(StoragePath, JsonSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(StoragePath));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePathPropertyHasAnInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private string StoragePath { get; } = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(StoragePath, JsonSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(StoragePath));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePathIsUnderLocalApplicationData()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "cache.json");

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePathComesFromTheTempDirectory()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = Path.Combine(Path.GetTempPath(), "cache.json");

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePathHasARandomFileName()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = Path.Combine("state", Path.GetRandomFileName());

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePathHasAGuidFileName()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = Path.Combine("state", $"{Guid.NewGuid()}.json");

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(_path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeNeverReadsThePathBack()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Exporter
            {
                private readonly string _path = "export.json";

                public void Export(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodDoesNotSerializeState()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class NoteStore
            {
                private readonly string _path = "note.txt";

                public void Save()
                {
                    File.WriteAllText(_path, "hello");
                }

                public string Load()
                {
                    return File.ReadAllText(_path);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePathIsAParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                public void Save(string path, Entry entry)
                {
                    File.WriteAllText(path, JsonSerializer.Serialize(entry));
                }

                public Entry Load(string path)
                {
                    return JsonSerializer.Deserialize<Entry>(File.ReadAllText(path));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheWriteTargetsAnotherTypeNamedFile()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal static class File
            {
                public static void WriteAllText(string path, string text) { }
            }

            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }

                public Entry Load()
                {
                    return JsonSerializer.Deserialize<Entry>(System.IO.File.ReadAllText(_path));
                }
            }
            """);
    }
}
