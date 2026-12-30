using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CacheFileWrittenInPlaceAnalyzerBranchCoverageTests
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
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new CacheFileWrittenInPlaceAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAWriteObjectCallOnASerializerSerializesState()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class StateSerializer
            {
                public void WriteObject(object value) { }
            }

            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    new StateSerializer().WriteObject(entry);
                    {|E128422:File.WriteAllText(_path, "state")|};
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
    public Task Reports_WhenTheSerializeMethodNameIsLowerCase()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal static class Codec
            {
                public static string serialize(Entry entry) => entry.Name;
            }

            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, Codec.serialize(entry))|};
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
    public Task Silent_WhenWriteObjectBelongsToATypeThatIsNotASerializer()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Printer
            {
                public void WriteObject(object value) { }
            }

            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    new Printer().WriteObject(entry);
                    File.WriteAllText(_path, "state");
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
    public Task Reports_WhenThePathIsReadBackThroughALocal()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public string Load()
                {
                    var copy = _path;
                    return File.ReadAllText(copy);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALocalChainLeadsBackToThePath()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public string Load()
                {
                    var other = "unrelated.json";
                    var first = other;
                    var second = _path;
                    return File.ReadAllText(Path.Combine(first, first, second));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadLocalNeverLeadsBackToThePath()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }

                public string Load()
                {
                    var other = "unrelated.json";
                    return File.ReadAllText(Path.Combine(other, other));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadLocalHasNoInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }

                public string Load()
                {
                    string local;
                    local = "unrelated.json";
                    return File.ReadAllText(local);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeOnlyReadsADifferentField()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";
                private readonly string _other = "other.json";

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }

                public string Load()
                {
                    return File.ReadAllText(_other);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReadPathHasAnUnresolvedIdentifier()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public string Load()
                {
                    return File.ReadAllText(Path.Combine(Missing, _path));
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePathHoldsAnUnresolvedInvocation()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(
            Usings + """
            internal sealed class Store
            {
                private readonly string _path = Path.Combine("state", Missing());

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public string Load()
                {
                    return File.ReadAllText(_path);
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePathUsesAGuidMethodOtherThanNewGuid()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private readonly string _path = Path.Combine("state", Guid.Empty.ToString());

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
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
    public Task Reports_WithoutTheNote_WhenLocalApplicationDataIsNotTheSpecialFolder()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(
            Usings + """
            internal static class Folders
            {
                public const string LocalApplicationData = "local";
            }

            internal static class Properties
            {
                public static string LocalApplicationData => "local";
            }

            internal enum SpecialFolder
            {
                LocalApplicationData
            }

            internal sealed class Store
            {
                private readonly string _path = Path.Combine(
                    Folders.LocalApplicationData,
                    Properties.LocalApplicationData,
                    SpecialFolder.LocalApplicationData.ToString(),
                    "cache.json");

                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public string Load()
                {
                    return File.ReadAllText(_path);
                }
            }
            """,
            options: new AnalyzerTestOptions { MessageArguments = [["_path", string.Empty]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheWriteSitsInAFieldInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(Usings + """
            internal sealed class Store
            {
                private static readonly string StatePath = "cache.json";
                private readonly FileStream _stream = File.Create(StatePath);

                public string Load()
                {
                    return File.ReadAllText(StatePath);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheWriteSitsInALocalFunctionOutsideAnyType()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(
            """
            using System.IO;
            using System.Text.Json;

            static void Save()
            {
                File.WriteAllText("cache.json", JsonSerializer.Serialize("state"));
            }
            """,
            options: new AnalyzerTestOptions { OutputKind = OutputKind.ConsoleApplication });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePathFieldIsInitializedInAnotherPartialDeclarationFile()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(
            Usings + """
            internal sealed partial class Store
            {
                public void Save(Entry entry)
                {
                    {|E128422:File.WriteAllText(_path, JsonSerializer.Serialize(entry))|};
                }

                public string Load()
                {
                    return File.ReadAllText(_path);
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources =
                [
                    """
                    internal sealed partial class Store
                    {
                        private readonly string _path = "cache.json";
                    }
                    """
                ]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOnlyAnotherPartialDeclarationFileReadsThePath()
    {
        return AnalyzerTestRunner.VerifyAsync<CacheFileWrittenInPlaceAnalyzer>(
            Usings + """
            internal sealed partial class Store
            {
                private readonly string _path = "cache.json";

                public void Save(Entry entry)
                {
                    File.WriteAllText(_path, JsonSerializer.Serialize(entry));
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources =
                [
                    """
                    using System.IO;

                    internal sealed partial class Store
                    {
                        public string Load()
                        {
                            return File.ReadAllText(_path);
                        }
                    }
                    """
                ]
            });
    }
}
