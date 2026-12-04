using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ArrayPoolSqliteParameterSizeCodeFixTests
{
    private const string Preamble = """
                                    using System.Buffers;
                                    using Microsoft.Data.Sqlite;
                                    namespace Microsoft.Data.Sqlite
                                    {
                                        public class SqliteParameter { public object Value { get; set; } public int Size { get; set; } }
                                        public class SqliteParameterCollection { public SqliteParameter AddWithValue(string name, object value) => new SqliteParameter(); }
                                        public class SqliteCommand { public SqliteParameterCollection Parameters { get; } = new SqliteParameterCollection(); }
                                    }
                                    """;

    private static Task VerifyFixAsync(string testCode, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ArrayPoolSqliteParameterSizeAnalyzer, ArrayPoolSqliteParameterSizeCodeFixProvider>(testCode, fixedCode);
    }

    /// <summary>
    ///     VB6: Code fix captures discard and inserts .Size for AddWithValue.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_CapturesDiscardAndInsertsSizeForAddWithValue()
    {
        return VerifyFixAsync(
            Preamble + """
                       class C
                       {
                           void M()
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(1024);
                               var cmd = new SqliteCommand();
                               _ = {|E128086:cmd.Parameters.AddWithValue("@p", buffer)|};
                           }
                       }
                       """,
            Preamble + """
                       class C
                       {
                           void M()
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(1024);
                               var cmd = new SqliteCommand();
                               var sqliteParam = cmd.Parameters.AddWithValue("@p", buffer);
                               sqliteParam.Size = 1024;
                           }
                       }
                       """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeclaresParameter_WhenStatementOnlyCallsAddWithValue()
    {
        return VerifyFixAsync(
            Preamble + """
                       class C
                       {
                           void M()
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(1024);
                               var cmd = new SqliteCommand();
                               {|E128086:cmd.Parameters.AddWithValue("@p", buffer)|};
                           }
                       }
                       """,
            Preamble + """
                       class C
                       {
                           void M()
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(1024);
                               var cmd = new SqliteCommand();
                               var sqliteParam = cmd.Parameters.AddWithValue("@p", buffer);
                               sqliteParam.Size = 1024;
                           }
                       }
                       """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesRequestedLengthIdentifier()
    {
        return VerifyFixAsync(
            Preamble + """
                       class C
                       {
                           void M(int dataLength)
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(dataLength);
                               var cmd = new SqliteCommand();
                               _ = {|E128086:cmd.Parameters.AddWithValue("@p", buffer)|};
                           }
                       }
                       """,
            Preamble + """
                       class C
                       {
                           void M(int dataLength)
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(dataLength);
                               var cmd = new SqliteCommand();
                               var sqliteParam = cmd.Parameters.AddWithValue("@p", buffer);
                               sqliteParam.Size = dataLength;
                           }
                       }
                       """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenRequestedLengthIsNotShown()
    {
        return CodeFixTestRunner.NoFixAsync<ArrayPoolSqliteParameterSizeAnalyzer, ArrayPoolSqliteParameterSizeCodeFixProvider>(
            Preamble + """
                       class C
                       {
                           static int Compute() => 8;
                           void M()
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(Compute());
                               var cmd = new SqliteCommand();
                               _ = {|E128086:cmd.Parameters.AddWithValue("@p", buffer)|};
                           }
                       }
                       """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenBufferNameIsDeclaredTwice()
    {
        return CodeFixTestRunner.NoFixAsync<ArrayPoolSqliteParameterSizeAnalyzer, ArrayPoolSqliteParameterSizeCodeFixProvider>(
            Preamble + """
                       class C
                       {
                           void M()
                           {
                               var cmd = new SqliteCommand();
                               {
                                   var buffer = ArrayPool<byte>.Shared.Rent(8);
                               }

                               {
                                   var buffer = ArrayPool<byte>.Shared.Rent(16);
                                   _ = {|E128086:cmd.Parameters.AddWithValue("", buffer)|};
                               }
                           }
                       }
                       """);
    }

    /// <summary>
    ///     VB7: Code fix inserts .Size after .Value assignment.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_InsertsSizeAfterValueAssignment()
    {
        return VerifyFixAsync(
            Preamble + """
                       class C
                       {
                           void M()
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(1024);
                               var param = new SqliteParameter();
                               {|E128086:param.Value = buffer|};
                           }
                       }
                       """,
            Preamble + """
                       class C
                       {
                           void M()
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(1024);
                               var param = new SqliteParameter();
                               param.Value = buffer;
                               param.Size = 1024;
                           }
                       }
                       """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheStatementIsABracelessIfBody()
    {
        return CodeFixTestRunner.NoFixAsync<ArrayPoolSqliteParameterSizeAnalyzer, ArrayPoolSqliteParameterSizeCodeFixProvider>(
            Preamble + """
                       class C
                       {
                           void M(bool flag)
                           {
                               var buffer = ArrayPool<byte>.Shared.Rent(1024);
                               var cmd = new SqliteCommand();
                               if (flag)
                                   _ = {|E128086:cmd.Parameters.AddWithValue("@p", buffer)|};
                           }
                       }
                       """);
    }
}
