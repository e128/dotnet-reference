using System;
using System.Linq;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraSingleFlightAnalysisTests
{
    private const string Usings = """
                                  using System;
                                  using System.Collections.Concurrent;
                                  using System.Collections.Generic;
                                  using System.Threading.Tasks;
                                  """;

    private static SingleFlightEntry? FindEntry(string source, string invocationName = "TrySetException")
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(Usings + "\n" + source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "SingleFlightFixture",
            [tree],
            HostReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics(cancellationToken)
            .Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
            .ToArray();
        Assert.Empty(errors);
        var model = compilation.GetSemanticModel(tree);
        var root = tree.GetRoot(cancellationToken);
        var invocation = Assert.Single(
            root.DescendantNodes().OfType<InvocationExpressionSyntax>(),
            node => string.Equals(InvocationNames.GetName(node), invocationName, StringComparison.Ordinal));
        return SingleFlightEntryAnalysis.FindEntry(invocation, model, cancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsEntry_ForDirectElementAccessOnATcsMap()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                                  void M(string key, Exception ex)
                                  {
                                      _ = _pending[key].TrySetException(ex);
                                  }
                              }
                              """);

        Assert.NotNull(entry);
        Assert.Equal("_pending", entry.Map.Name);
        Assert.Equal("key", entry.Key.ToString());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_ForElementAccessOnATcsSubclassMap()
    {
        var entry = FindEntry("""
                              class MySource : TaskCompletionSource<string>
                              {
                                  public TaskCompletionSource<string> Anchor { get; } = new();
                              }

                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, MySource> _entries = new();

                                  void M(string key, Exception ex)
                                  {
                                      _ = _entries[key].TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_ForMapValueWithoutAnyTaskMember()
    {
        var entry = FindEntry("""
                              class MySource : TaskCompletionSource<string>
                              {
                                  public void Unrelated()
                                  {
                                  }
                              }

                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, MySource> _entries = new();

                                  void M(string key, Exception ex)
                                  {
                                      _ = _entries[key].TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsEntry_ForElementMemberReceiver()
    {
        var entry = FindEntry("""
                              class Candidate
                              {
                                  public TaskCompletionSource<string> Completion { get; } = new();
                              }

                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, Candidate> _materializations = new();

                                  void M(string key, Exception ex)
                                  {
                                      _ = _materializations[key].Completion.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.NotNull(entry);
        Assert.Equal("_materializations", entry.Map.Name);
        Assert.Equal("key", entry.Key.ToString());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_ForElementMemberThatIsNotATcs()
    {
        var entry = FindEntry("""
                              class Wrong : TaskCompletionSource<string>
                              {
                              }

                              class Holder
                              {
                                  public TaskCompletionSource<string> Ok { get; } = new();

                                  public Wrong Wrong { get; } = new();
                              }

                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, Holder> _map = new();

                                  void M(string key, Exception ex)
                                  {
                                      _ = _map[key].Wrong.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenElementMemberOriginHasAnInvalidMap()
    {
        var entry = FindEntry("""
                              class Holder
                              {
                                  public TaskCompletionSource<string> Completion { get; } = new();
                              }

                              class Cache
                              {
                                  private readonly System.Collections.Generic.Dictionary<string, Holder> _map = new();

                                  void M(string key, Exception ex)
                                  {
                                      _ = _map[key].Completion.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenTrySetExceptionBelongsToAnotherType()
    {
        var entry = FindEntry("""
                              class Fake
                              {
                                  public bool TrySetException(Exception ex) => ex is not null;
                              }

                              class Cache
                              {
                                  void M(Exception ex)
                                  {
                                      _ = new Fake().TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenInvocationHasAnotherName()
    {
        var entry = FindEntry(
            """
            class Cache
            {
                void M(Exception ex)
                {
                    _ = ex.GetType();
                }
            }
            """,
            "GetType");

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenReceiverIsAParameter()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  void M(TaskCompletionSource<string> entry, Exception ex)
                                  {
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenReceiverIsAnInvocation()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  private static TaskCompletionSource<string> Get() => new();

                                  void M(Exception ex)
                                  {
                                      _ = Get().TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsEntry_ForLocalFromGetOrAdd()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                                  void M(string key, Exception ex)
                                  {
                                      var entry = _pending.GetOrAdd(key, static _ => new TaskCompletionSource<string>());
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.NotNull(entry);
        Assert.Equal("_pending", entry.Map.Name);
        Assert.Equal("key", entry.Key.ToString());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsEntry_ForNamedGetOrAddArgumentsInAnyOrder()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                                  void M(string key, Exception ex)
                                  {
                                      var entry = _pending.GetOrAdd(
                                          valueFactory: static _ => new TaskCompletionSource<string>(),
                                          key: key);
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.NotNull(entry);
        Assert.Equal("key", entry.Key.ToString());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsEntry_ForLocalFromElementAccess()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                                  void M(string key, Exception ex)
                                  {
                                      var entry = _pending[key];
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.NotNull(entry);
        Assert.Equal("key", entry.Key.ToString());
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsEntry_ForLocalFromAssignment()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                                  void M(string key, Exception ex)
                                  {
                                      TaskCompletionSource<string> entry;
                                      entry = _pending.GetOrAdd(key, static _ => new TaskCompletionSource<string>());
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.NotNull(entry);
        Assert.Equal("_pending", entry.Map.Name);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsEntry_ForLocalMemberOnField()
    {
        var entry = FindEntry("""
                              class Holder
                              {
                                  public TaskCompletionSource<string> Completion = new();
                              }

                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, Holder> _map = new();

                                  void M(string key, Exception ex)
                                  {
                                      var holder = _map.GetOrAdd(key, static _ => new Holder());
                                      _ = holder.Completion.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.NotNull(entry);
        Assert.Equal("_map", entry.Map.Name);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenLocalTypeDiffersFromMapValueType()
    {
        var entry = FindEntry("""
                              class MySource : TaskCompletionSource<string>
                              {
                                  public TaskCompletionSource<string> Anchor { get; } = new();
                              }

                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, MySource> _map = new();

                                  void M(string key, Exception ex)
                                  {
                                      TaskCompletionSource<string> entry = _map.GetOrAdd(key, static _ => new MySource());
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenLocalHasNoMapOrigin()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  void M(Exception ex)
                                  {
                                      var entry = new TaskCompletionSource<string>();
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenLocalIsUsedInsideALambda()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  void M(Exception ex)
                                  {
                                      var entry = new TaskCompletionSource<string>();
                                      Action action = () =>
                                      {
                                          _ = entry.TrySetException(ex);
                                      };

                                      _ = action;
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenGetOrAddMapIsAParameter()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  void M(
                                      ConcurrentDictionary<string, TaskCompletionSource<string>> map,
                                      string key,
                                      Exception ex)
                                  {
                                      var entry = map.GetOrAdd(key, static _ => new TaskCompletionSource<string>());
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenOriginInvocationHasAnotherName()
    {
        var entry = FindEntry("""
                              class Cache
                              {
                                  private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _pending = new();

                                  void M(string key, Exception ex)
                                  {
                                      var entry = _pending.GetValueOrDefault(key)!;
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void FindEntry_ReturnsNull_WhenOriginInvocationBelongsToAnotherType()
    {
        var entry = FindEntry("""
                              class Other
                              {
                                  public static TaskCompletionSource<string> GetOrAdd(string key) => new();
                              }

                              class Cache
                              {
                                  void M(string key, Exception ex)
                                  {
                                      var entry = Other.GetOrAdd(key);
                                      _ = entry.TrySetException(ex);
                                  }
                              }
                              """);

        Assert.Null(entry);
    }
}
