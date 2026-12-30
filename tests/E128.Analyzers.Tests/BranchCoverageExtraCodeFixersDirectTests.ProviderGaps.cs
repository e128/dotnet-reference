using System;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class BranchCoverageExtraCodeFixersDirectTests
{
    private const string DiPrelude = """
        using System;
        using Microsoft.Extensions.DependencyInjection;

        interface IService { }

        sealed class Service : IService
        {
            public Service() { }
            public Service(IServiceProvider provider) { }
        }

        sealed class Plain : IDisposable
        {
            public void Dispose() { }
        }

        """;

    private static async Task<string> ApplyFirstTextAsync(ProviderRun run)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var changed = await run.ApplyFirstAsync(cancellationToken);
        var text = await changed.GetTextAsync(cancellationToken);
        return text.ToString();
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_NoFix_WhenTheDiagnosticIsNotOnAnInvocation()
    {
        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + "class Startup { }",
            "class Startup",
            "class ".Length,
            "Startup".Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_NoFix_WhenTheCallIsNotAMemberAccess()
    {
        const string anchor = "AddSingleton<Service>(services)";

        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    AddSingleton<Service>(services);
                }

                static void AddSingleton<T>(IServiceCollection services) { }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_NoFix_WhenTheCallHasTwoTypeArguments()
    {
        const string anchor = "services.AddSingleton<IService, Service>()";

        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddSingleton<IService, Service>();
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_NoFix_WhenTheCallDoesNotBind()
    {
        const string anchor = "services.AddSingleton<Missing>()";

        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddSingleton<Missing>();
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_NoFix_WhenTheCallPassesMoreThanOneArgument()
    {
        const string anchor = "services.Register<Service>(1, 2)";

        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + """
            static class Extensions
            {
                public static void Register<T>(this IServiceCollection services, int first, int second) { }
            }

            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.Register<Service>(1, 2);
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_NoFix_WhenTheFactoryConstructorTakesAnArgument()
    {
        const string anchor = "services.AddSingleton<Service>(sp => new Service(sp))";

        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddSingleton<Service>(sp => new Service(sp));
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_NoFix_WhenTheFactoryBodyIsNotAnObjectCreation()
    {
        const string anchor = "services.AddSingleton<Service>(sp => Create())";

        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                static Service Create() => new Service();

                void Configure(IServiceCollection services)
                {
                    services.AddSingleton<Service>(sp => Create());
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ConcreteOnlyDi_Fix_WhenTheFactoryCreationHasAnInitializerAndNoArgumentList()
    {
        const string anchor = "services.AddSingleton<Service>(sp => new Service { })";

        using var run = await RunAsync<ConcreteOnlyDiRegistrationCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddSingleton<Service>(sp => new Service { });
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128032",
            TestReferences.Net100WithDependencyInjection);

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Contains("services.AddSingleton<IService, Service>()", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task DisposableSingletonFactory_NoFix_WhenTheDiagnosticIsNotOnAnInvocation()
    {
        using var run = await RunAsync<DisposableSingletonFactoryCodeFixProvider>(
            DiPrelude + "class Startup { }",
            "class Startup",
            "class ".Length,
            "Startup".Length,
            "E128031",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task DisposableSingletonFactory_NoFix_WhenTheFactoryHasABlockBody()
    {
        const string anchor = "services.AddSingleton(sp => { return new Service(); })";

        using var run = await RunAsync<DisposableSingletonFactoryCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddSingleton(sp => { return new Service(); });
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128031",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task DisposableSingletonFactory_NoFix_WhenTheFactoryIsAMethodGroup()
    {
        const string anchor = "services.AddSingleton(Create)";

        using var run = await RunAsync<DisposableSingletonFactoryCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                static Service Create(IServiceProvider provider) => new Service();

                void Configure(IServiceCollection services)
                {
                    services.AddSingleton(Create);
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128031",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task DisposableSingletonFactory_NoFix_WhenTheFactoryBodyIsNotAnObjectCreation()
    {
        const string anchor = "services.AddSingleton(sp => Create())";

        using var run = await RunAsync<DisposableSingletonFactoryCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                static Service Create() => new Service();

                void Configure(IServiceCollection services)
                {
                    services.AddSingleton(sp => Create());
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128031",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task DisposableSingletonFactory_NoFix_WhenTheTypeHasOnlyMarkerInterfaces()
    {
        const string anchor = "services.AddSingleton(sp => new Plain())";

        using var run = await RunAsync<DisposableSingletonFactoryCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddSingleton(sp => new Plain());
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128031",
            TestReferences.Net100WithDependencyInjection);

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task DisposableSingletonFactory_Fix_WhenTheFactoryIsAParenthesizedLambda()
    {
        const string anchor = "services.AddSingleton((sp) => new Service())";

        using var run = await RunAsync<DisposableSingletonFactoryCodeFixProvider>(
            DiPrelude + """
            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    services.AddSingleton((sp) => new Service());
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128031",
            TestReferences.Net100WithDependencyInjection);

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Contains("services.AddSingleton<IService, Service>()", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskFromResultSyncIo_NoFix_WhenTheDiagnosticIsNotOnAnInvocation()
    {
        using var run = await RunAsync<TaskFromResultSyncIoCodeFixProvider>(
            "class C { }",
            "class C",
            "class ".Length,
            1,
            "E128028");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskFromResultSyncIo_Fix_LeavesThePropertyBodyUnchanged_WhenNoMethodEncloses()
    {
        const string source = """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                private readonly string _path = "x";

                Task<string> Text => Task.FromResult(File.ReadAllText(_path));
            }
            """;
        const string anchor = "Task.FromResult(File.ReadAllText(_path))";

        using var run = await RunAsync<TaskFromResultSyncIoCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128028");

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Equal(source, text);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskFromResultSyncIo_Fix_KeepsTheAsyncModifier_WhenTheMethodIsAlreadyAsync()
    {
        const string source = """
            using System.IO;
            using System.Threading.Tasks;
            class C
            {
                async Task<string> M(string path)
                {
                    var text = File.ReadAllText(path);
                    return Task.FromResult(text);
                }
            }
            """;
        const string anchor = "Task.FromResult(text)";

        using var run = await RunAsync<TaskFromResultSyncIoCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128028");

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Contains("async Task<string> M(string path)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("async async", text, StringComparison.Ordinal);
        Assert.Contains("await File.ReadAllTextAsync(path)", text, StringComparison.Ordinal);
        Assert.Contains("return text;", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task TaskFromResultSyncIo_Fix_LeavesALookAlikeSyncCallAlone()
    {
        const string source = """
            using System.IO;
            using System.Threading.Tasks;
            class Other
            {
                public static string ReadAllText(string path) => path;
            }
            class C
            {
                Task<string> M(string path)
                {
                    var other = Other.ReadAllText(path);
                    var text = File.ReadAllText(path);
                    return Task.FromResult(text);
                }
            }
            """;
        const string anchor = "Task.FromResult(text)";

        using var run = await RunAsync<TaskFromResultSyncIoCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128028");

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Contains("var other = Other.ReadAllText(path);", text, StringComparison.Ordinal);
        Assert.Contains("await File.ReadAllTextAsync(path)", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_NoFix_WhenAddWithValueHasOneArgument()
    {
        const string anchor = "cmd.Parameters.AddWithValue(\"@a\")";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            """
            class C
            {
                void M(dynamic cmd)
                {
                    cmd.Parameters.AddWithValue("@a");
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128086");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_NoFix_WhenTheValueIsNeitherACallNorAName()
    {
        const string anchor = "cmd.Parameters.AddWithValue(\"@a\", null)";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            """
            class C
            {
                void M(dynamic cmd)
                {
                    cmd.Parameters.AddWithValue("@a", null);
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128086");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_NoFix_WhenTheBufferHasNoInitializer()
    {
        const string anchor = "cmd.Parameters.AddWithValue(\"@a\", buffer)";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            """
            class C
            {
                void M(dynamic cmd)
                {
                    byte[] buffer;
                    cmd.Parameters.AddWithValue("@a", buffer);
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128086");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_NoFix_WhenTheBufferInitializerIsNotACall()
    {
        const string anchor = "cmd.Parameters.AddWithValue(\"@a\", buffer)";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            """
            class C
            {
                void M(dynamic cmd)
                {
                    var buffer = new byte[5];
                    cmd.Parameters.AddWithValue("@a", buffer);
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128086");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_NoFix_WhenTheRentCallIsNotAQualifiedRent()
    {
        const string source = """
            class C
            {
                void M(dynamic cmd)
                {
                    cmd.Parameters.AddWithValue("@a", Rent(10));
                    cmd.Parameters.AddWithValue("@b", Pool.Get(10));
                    cmd.Parameters.AddWithValue("@c", Pool.Rent(10, 20));
                }
            }
            """;

        foreach (var anchor in new[]
                 {
                     "cmd.Parameters.AddWithValue(\"@a\", Rent(10))",
                     "cmd.Parameters.AddWithValue(\"@b\", Pool.Get(10))",
                     "cmd.Parameters.AddWithValue(\"@c\", Pool.Rent(10, 20))"
                 })
        {
            using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
                source,
                anchor,
                0,
                anchor.Length,
                "E128086");

            Assert.Empty(run.Actions);
        }
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_NoFix_WhenTheCallSitsInALambdaBody()
    {
        const string anchor = "cmd.Parameters.AddWithValue(\"@a\", ArrayPool<byte>.Shared.Rent(10))";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            """
            using System;
            using System.Buffers;
            class C
            {
                void M(dynamic cmd)
                {
                    Func<object> create = () => cmd.Parameters.AddWithValue("@a", ArrayPool<byte>.Shared.Rent(10));
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128086");

        Assert.Empty(run.Actions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_Fix_IgnoresOtherDeclaratorsWhenResolvingTheBuffer()
    {
        const string anchor = "cmd.Parameters.AddWithValue(\"@a\", buffer)";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            """
            using System.Buffers;
            class C
            {
                void M(dynamic cmd)
                {
                    var other = 1;
                    var buffer = ArrayPool<byte>.Shared.Rent(10);
                    cmd.Parameters.AddWithValue("@a", buffer);
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128086");

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Contains("sqliteParam.Size = 10;", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_Fix_KeepsTheResultAssignment_WhenTheTargetIsAMemberAccess()
    {
        const string anchor = "cmd.Parameters.AddWithValue(\"@a\", ArrayPool<byte>.Shared.Rent(10))";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            """
            using System.Buffers;
            class C
            {
                object Holder { get; set; }

                void M(dynamic cmd)
                {
                    this.Holder = cmd.Parameters.AddWithValue("@a", ArrayPool<byte>.Shared.Rent(10));
                }
            }
            """,
            anchor,
            0,
            anchor.Length,
            "E128086");

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Contains("var sqliteParam = cmd.Parameters.AddWithValue", text, StringComparison.Ordinal);
        Assert.Contains("sqliteParam.Size = 10;", text, StringComparison.Ordinal);
        Assert.Contains("this.Holder = sqliteParam;", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task ArrayPoolSqlite_Fix_LeavesTheDocumentUnchanged_WhenTheValueTargetIsNotAMemberAccess()
    {
        const string source = """
            using System.Buffers;
            class C
            {
                void M(dynamic value)
                {
                    value = ArrayPool<byte>.Shared.Rent(10);
                }
            }
            """;
        const string anchor = "value = ArrayPool<byte>.Shared.Rent(10)";

        using var run = await RunAsync<ArrayPoolSqliteParameterSizeCodeFixProvider>(
            source,
            anchor,
            0,
            anchor.Length,
            "E128086");

        _ = Assert.Single(run.Actions);
        var text = await ApplyFirstTextAsync(run);
        Assert.Equal(source, text);
    }
}
