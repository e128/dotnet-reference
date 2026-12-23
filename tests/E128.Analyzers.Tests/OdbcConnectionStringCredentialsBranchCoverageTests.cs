using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OdbcConnectionStringCredentialsBranchCoverageTests
{
    internal static async Task VerifyAsync(string code)
    {
        var reference = await CreateOdbcReferenceAsync();
        await AnalyzerTestRunner.VerifyAsync<OdbcConnectionStringCredentialsAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = [reference] });
    }

    internal static async Task<PortableExecutableReference> CreateOdbcReferenceAsync()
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

    internal static string Body(string statements, string members = "")
    {
        return "using System.Data.Odbc;\n\npublic class C\n{\n" + members + "\n" +
               "    void M(string driver, string server, string user, string pwd)\n    {\n" + statements + "\n    }\n}\n";
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new OdbcConnectionStringCredentialsAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInterpolationOrConcatenationIsConstant()
    {
        return VerifyAsync(Body("""
                const string literal = "FAKE";
                new OdbcConnection($"Driver=x;Uid={literal};");
                new OdbcConnection("Driver=x;Uid=" + "FAKE");
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConcatenationIsWrappedInParenthesesOrConversions()
    {
        return VerifyAsync(Body("""
                new OdbcConnection(("Driver=x;Uid=" + {|E128383:user|}) + ";Server=a");
                new OdbcConnection("Driver=x;Pwd=" + (object)("" + {|E128383:pwd|}));
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFormatUsesAProviderAnArrayOrManyArguments()
    {
        return VerifyAsync(Body("""
                new OdbcConnection(string.Format(System.Globalization.CultureInfo.InvariantCulture, "Driver=x;Uid={0};", {|E128383:user|}));
                new OdbcConnection(string.Format("Driver=x;Uid={0};Pwd={1}", new object[] { {|E128383:user|}, {|E128383:pwd|} }));
                new OdbcConnection(string.Format("Driver=x;Uid={0};Pwd={1};Server={2};Db={3}", {|E128383:user|}, {|E128383:pwd|}, server, server));
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFormatTemplateOrArgumentsCannotBeRead()
    {
        return VerifyAsync(Body("""
                var items = new object[] { user };
                new OdbcConnection(string.Format("Driver=x;Uid={0}", items));
                new OdbcConnection(string.Format("Driver=x;Uid={0}", new object[1]));
                new OdbcConnection(string.Format(driver, user));
                new OdbcConnection(string.Format("Driver=x;Uid={0", user));
                new OdbcConnection(string.Format("Driver=x;Uid={name}", user));
                new OdbcConnection(string.Format("Driver=x;Uid={3}", user));
                new OdbcConnection(string.Format("={0}", user));
                new OdbcConnection(string.Format("Driver=x;={0}", user));
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsOnlyTextThatNamesOdbc_WhenNoOdbcTypeIsReferenced()
    {
        return AnalyzerTestRunner.VerifyAsync<OdbcConnectionStringCredentialsAnalyzer>("""
            class C
            {
                string Plain(string user) => $"Server=a;Uid={user}";

                string Named(string user) => $"Driver=x;Uid={{|E128383:user|}}";
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStringIsParenthesizedOrCastBeforeAnOdbcConnection()
    {
        return VerifyAsync(Body("""
                new OdbcConnection((string.Format("Server={0};Uid={1}", server, {|E128383:user|})));
                new OdbcConnection((string)string.Format("Server={0};Pwd={1}", server, {|E128383:pwd|}));
                var text = string.Format("Server={0};Uid={1}", server, {|E128383:user|});
                new OdbcConnection((text));
                var other = string.Format("Server={0};Pwd={1}", server, {|E128383:pwd|});
                new OdbcConnection((string)other);
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALocalFlowsToTheConnectionStringPropertyOrADerivedConnection()
    {
        return VerifyAsync(Body("""
                var text = $"Server={server};Pwd={{|E128383:pwd|}}";
                var connection = new OdbcConnection();
                connection.ConnectionString = text;
                new Derived($"Server={server};Uid={{|E128383:user|}}");
                """,
            "    public class Derived : OdbcConnection\n    {\n        public Derived(string text) : base(text) { }\n    }"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStringReachesAnUnrelatedType()
    {
        return VerifyAsync(Body("""
                var text = $"Server={server};Pwd={pwd}";
                var plain = new Plain();
                plain.ConnectionString = text;
                new Plain(text);
                new Plain($"Server={server};Uid={user}");
                """,
            "    public class Plain\n    {\n        public Plain() { }\n\n        public Plain(string text) { }\n\n        public string ConnectionString { get; set; } = \"\";\n    }"));
    }
}
