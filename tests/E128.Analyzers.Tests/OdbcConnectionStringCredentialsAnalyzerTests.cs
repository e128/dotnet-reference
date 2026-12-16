using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OdbcConnectionStringCredentialsAnalyzerTests
{
    private static async Task VerifyAsync(string code)
    {
        var reference = await CreateOdbcReferenceAsync();
        await AnalyzerTestRunner.VerifyAsync<OdbcConnectionStringCredentialsAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = [reference] });
    }

    private static async Task<PortableExecutableReference> CreateOdbcReferenceAsync()
    {
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, CancellationToken.None);
        const string source = """
                              namespace System.Data.Odbc
                              {
                                  public class OdbcConnection : System.IDisposable
                                  {
                                      public OdbcConnection() { }
                                      public OdbcConnection(string connectionString) { }
                                      public string ConnectionString { get; set; } = "";
                                      public void Dispose() { }
                                  }

                                  public class OdbcConnectionStringBuilder
                                  {
                                      public string Driver { get; set; } = "";
                                      public string ConnectionString => "";
                                      public object this[string keyword] { get => ""; set { } }
                                      public void Add(string keyword, object value) { }
                                  }
                              }
                              """;
        var compilation = CSharpCompilation.Create(
            "System.Data.Odbc",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        await using var stream = new MemoryStream();
        var result = compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    private static string Body(string statements, string members = "")
    {
        return """
               using System.Data.Odbc;

               public class C
               {
               """ + "\n" + members + "\n" +
               "    void M(string driver, string server, string user, string pwd)\n    {\n" + statements + "\n    }\n}\n";
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStringFormatPlacesUserAndPassword()
    {
        return VerifyAsync(Body(
            "        new OdbcConnection(string.Format(\"Driver={{{0}}};Uid={1};Pwd={2};\", driver, {|E128383:user|}, {|E128383:pwd|}));"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInterpolationConcatenationAndAssignmentAreUsed()
    {
        return VerifyAsync(Body("""
                new OdbcConnection($"Driver={{{driver}}};Uid={{|E128383:user|}};Pwd={{|E128383:pwd|}};");
                new OdbcConnection("Server=" + server + ";User Id=" + {|E128383:user|} + ";Password=" + {|E128383:pwd|});
                var connection = new OdbcConnection();
                connection.ConnectionString = $"Server={server};Pwd = {{|E128383:pwd|}}";
                var other = new OdbcConnection { ConnectionString = "Server=a;Uid=" + {|E128383:user|} };
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalReachesOdbcConnection()
    {
        return VerifyAsync(Body("""
                var text = string.Format("Server={0};Uid={1};Pwd={2};", server, {|E128383:user|}, {|E128383:pwd|});
                using var connection = new OdbcConnection(text);
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTextNamesDriverOrDsn()
    {
        return VerifyAsync(Body("""
                var a = string.Format("Driver={{{0}}};Uid={1};Pwd={2};", driver, {|E128383:user|}, {|E128383:pwd|});
                var b = $"DSN=inventory;Pwd={{|E128383:pwd|}}";
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNamedFormatArgumentsAreUnordered()
    {
        return VerifyAsync(Body(
            "        new OdbcConnection(string.Format(format: \"Uid={0};Server={1}\", arg1: server, arg0: {|E128383:user|}));"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalIsReassignedBeforeConnection()
    {
        return VerifyAsync(Body("""
                var text = string.Format("Server={0};Uid={1};Pwd={2};", server, user, pwd);
                text = "Driver={x};Server=safe";
                _ = new OdbcConnection(text);
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConcatenatedInterpolationIsUnescaped()
    {
        return VerifyAsync(Body("""
                _ = new OdbcConnection("Password=" + $"{{|E128383:pwd|}}");
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenKeywordIsNotCredentialOrStringIsNotOdbc()
    {
        return VerifyAsync(Body("""
                new OdbcConnection(string.Format("Driver={{{0}}};Server={1};Database={2};", driver, server, user));
                new OdbcConnection($"Driver={{{driver}}};Server={server};Port={pwd};");
                new OdbcConnection("Server=" + server + ";Timeout=" + 30);
                var sql = string.Format("Server={0};User Id={1};Password={2};", server, user, pwd);
                var message = $"Pwd={pwd}";
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConstantsBracesOrEscapesAreUsed()
    {
        return VerifyAsync(Body("""
                new OdbcConnection("Driver={SQL Server};Uid=app;Pwd=literal;");
                new OdbcConnection(string.Format("Server={0};Pwd={1}", server, "constant"));
                new OdbcConnection($"Server={server};Pwd={{{pwd}}}");
                new OdbcConnection($"Server={server};Pwd={Escape(pwd)};Uid={QuoteValue(user)}");
                new OdbcConnection("Password=" + $"{Escape(pwd)}");
                """,
            "    static string Escape(string value) => value;\n    static string QuoteValue(string value) => value;"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConnectionStringBuilderIsUsed()
    {
        return VerifyAsync(Body("""
                var builder = new OdbcConnectionStringBuilder { Driver = driver };
                builder["Pwd"] = pwd;
                builder.Add("Uid", user);
                new OdbcConnection(builder.ConnectionString);
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InGeneratedCode()
    {
        return VerifyAsync(
            "// <auto-generated/>\n" +
            Body("        new OdbcConnection(string.Format(\"Driver={{{0}}};Uid={1};Pwd={2};\", driver, user, pwd));"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptor_IsAWarningInTheSecurityCategory()
    {
        var descriptor = new OdbcConnectionStringCredentialsAnalyzer().SupportedDiagnostics.Single();

        Assert.Equal("E128383", descriptor.Id);
        Assert.Equal("E128-Security", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
    }
}
