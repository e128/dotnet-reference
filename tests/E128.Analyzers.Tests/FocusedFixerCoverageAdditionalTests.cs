using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FocusedFixerCoverageAdditionalTests
{
    private const string SqlitePreamble = """
        using System.Buffers;
        using Microsoft.Data.Sqlite;
        namespace Microsoft.Data.Sqlite
        {
            internal sealed class SqliteParameter
            {
                public object Value { get; set; } = new object();
                public int Size { get; set; }
            }
            internal sealed class Holder
            {
                public SqliteParameter Parameter { get; } = new SqliteParameter();
            }
        }

        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task SqliteSize_RewritesAPropertyReceiver()
    {
        return CodeFixTestRunner.RunAsync<ArrayPoolSqliteParameterSizeAnalyzer, ArrayPoolSqliteParameterSizeCodeFixProvider>(
            SqlitePreamble + """
            class C
            {
                void M(Holder holder, int length)
                {
                    var buffer = ArrayPool<byte>.Shared.Rent(length);
                    {|E128086:holder.Parameter.Value = buffer|};
                }
            }
            """,
            SqlitePreamble + """
            class C
            {
                void M(Holder holder, int length)
                {
                    var buffer = ArrayPool<byte>.Shared.Rent(length);
                    holder.Parameter.Value = buffer;
                    holder.Parameter.Size = length;
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SqliteSize_DeclinesAnUnbracedValueAssignment()
    {
        return CodeFixTestRunner.NoFixAsync<ArrayPoolSqliteParameterSizeAnalyzer, ArrayPoolSqliteParameterSizeCodeFixProvider>(
            SqlitePreamble + """
            class C
            {
                void M(SqliteParameter parameter, bool enabled)
                {
                    var buffer = ArrayPool<byte>.Shared.Rent(16);
                    if (enabled)
                        {|E128086:parameter.Value = buffer|};
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SortHoist_DeclinesWhenTheComparerVariesByIteration()
    {
        return CodeFixTestRunner.NoFixAsync<SortInLoopAnalyzer, SortHoistCodeFixProvider>(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(int[] items, IComparer<int>[] comparers)
                {
                    for (int i = 0; i < comparers.Length; i++)
                    {
                        {|E128068:Array.Sort(items, comparers[i])|};
                    }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SortHoist_DeclinesWhenTheLoopOverwritesAnArrayElement()
    {
        return CodeFixTestRunner.NoFixAsync<SortInLoopAnalyzer, SortHoistCodeFixProvider>(
            """
            using System;
            class C
            {
                void M(int[] items, int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        {|E128068:Array.Sort(items)|};
                        (items)[0] = i;
                    }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OrderByFirst_DeclinesANullableKey()
    {
        return CodeFixTestRunner.NoFixAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>(
            """
            using System.Linq;
            class C
            {
                int M(int[] values) => {|E128009:values.OrderBy(x => (int?)x).FirstOrDefault()|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OrderByFirst_DeclinesFirstForNullableElements()
    {
        return CodeFixTestRunner.NoFixAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>(
            """
            using System.Linq;
            class C
            {
                int? M(int?[] values) => {|E128009:values.OrderBy(x => x.GetValueOrDefault()).First()|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OrderByFirst_DeclinesWhenMinByWouldBindToAnotherType()
    {
        return CodeFixTestRunner.NoFixAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>(
            """
            using System;
            using System.Linq;
            static class CustomExtensions
            {
                public static int MinBy(this int[] source, Func<int, int> key) => 0;
            }
            class C
            {
                int M(int[] values) => {|E128009:values.OrderBy(x => x).First()|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OrderByFirst_RewritesDescendingFirstOrDefault()
    {
        return CodeFixTestRunner.RunAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>(
            """
            using System.Linq;
            class Item
            {
                public int Rank { get; set; }
            }
            class C
            {
                Item M(Item[] values) => {|E128009:values.OrderByDescending(x => x.Rank).FirstOrDefault()|};
            }
            """,
            """
            using System.Linq;
            class Item
            {
                public int Rank { get; set; }
            }
            class C
            {
                Item M(Item[] values) => values.MaxBy(x => x.Rank);
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OrderByFirst_DeclinesDescendingFirstOrDefaultForValueElements()
    {
        return CodeFixTestRunner.NoFixAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>(
            """
            using System.Linq;
            class C
            {
                int M(int[] values) => {|E128009:values.OrderByDescending(x => x).FirstOrDefault()|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringBuilderCapacity_RewritesTargetTypedCreationForAnArray()
    {
        return CodeFixTestRunner.RunAsync<StringBuilderCapacityAnalyzer, StringBuilderCapacityCodeFixProvider>(
            """
            using System.Text;
            class C
            {
                string M(string[] values)
                {
                    StringBuilder builder = {|E128215:new()|};
                    foreach (string value in values)
                    {
                        builder.Append(value);
                    }
                    return builder.ToString();
                }
            }
            """,
            """
            using System.Text;
            class C
            {
                string M(string[] values)
                {
                    StringBuilder builder = new(values.Length);
                    foreach (string value in values)
                    {
                        builder.Append(value);
                    }
                    return builder.ToString();
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FrozenCollection_ReusesAnExistingFrozenNamespaceImport()
    {
        return CodeFixTestRunner.RunAsync<StaticReadonlyFrozenCollectionAnalyzer, StaticReadonlyFrozenCollectionCodeFixProvider>(
            """
            using System.Collections.Frozen;
            using System.Collections.Generic;
            class C
            {
                private static readonly {|E128027:HashSet<int> Values = Create()|};
                private static HashSet<int> Create() => new() { 1, 2 };
                bool Contains(int value) => Values.Contains(value);
            }
            """,
            """
            using System.Collections.Frozen;
            using System.Collections.Generic;
            class C
            {
                private static readonly FrozenSet<int> Values = Create().ToFrozenSet();
                private static HashSet<int> Create() => new() { 1, 2 };
                bool Contains(int value) => Values.Contains(value);
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MiddlewareNext_RewritesNextWithoutChangingOtherCalls()
    {
        return CodeFixTestRunner.RunAsync<MiddlewareNextDelegateAnalyzer, MiddlewareNextDelegateCodeFixProvider>(
            """
            using System;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            class C
            {
                static Task Log(HttpContext context) => Task.CompletedTask;
                void M(IApplicationBuilder app)
                {
                    app.Use(async (HttpContext context, {|E128229:Func<Task>|} next) =>
                    {
                        await Log(context);
                        await next();
                    });
                }
            }
            """,
            """
            using System;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            class C
            {
                static Task Log(HttpContext context) => Task.CompletedTask;
                void M(IApplicationBuilder app)
                {
                    app.Use(async (HttpContext context, RequestDelegate next) =>
                    {
                        await Log(context);
                        await next(context);
                    });
                }
            }
            """,
            options: new CodeFixTestOptions
            {
                Sources = [TestStubs.AspNetCoreMinimal.Replace("public ", "internal ", StringComparison.Ordinal)],
                CompilerDiagnostics = CompilerDiagnostics.Warnings,
                ResidualDiagnosticIds = [],
            });
    }
}
