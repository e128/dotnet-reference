using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DatabaseTransportSecurityAnalyzerTests
{
    private const string Stubs = """
        namespace Microsoft.Data.SqlClient
        {
            public class SqlConnectionEncryptOption
            {
                public static SqlConnectionEncryptOption Strict { get; } = new SqlConnectionEncryptOption();
                public static SqlConnectionEncryptOption Optional { get; } = new SqlConnectionEncryptOption();
                public static implicit operator SqlConnectionEncryptOption(bool value) => Strict;
            }

            public class SqlConnectionStringBuilder
            {
                public bool TrustServerCertificate { get; set; }
                public SqlConnectionEncryptOption Encrypt { get; set; } = SqlConnectionEncryptOption.Strict;
                public string ConnectionString { get; set; } = "";
            }

            public class SqlConnection
            {
                public SqlConnection(string connectionString) { }
            }
        }

        namespace Npgsql
        {
            public enum SslMode { Disable, Allow, Prefer, Require, VerifyFull }

            public class NpgsqlConnectionStringBuilder
            {
                public SslMode SslMode { get; set; } = SslMode.VerifyFull;
                public string ConnectionString { get; set; } = "";
            }
        }
        """;

    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<DatabaseTransportSecurityAnalyzer>(
            Stubs + "\nclass C\n{\n    void M()\n    {\n" + body + "\n    }\n}");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TrustServerCertificate_Fires()
    {
        return VerifyAsync("""
                    var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder();
                    {|E128347:builder.TrustServerCertificate = true|};
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EncryptFalseAndOptional_Fire()
    {
        return VerifyAsync("""
                    var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder();
                    {|E128347:builder.Encrypt = false|};
                    {|E128347:builder.Encrypt = Microsoft.Data.SqlClient.SqlConnectionEncryptOption.Optional|};
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WeakNpgsqlSslModes_Fire()
    {
        return VerifyAsync("""
                    var builder = new Npgsql.NpgsqlConnectionStringBuilder();
                    {|E128347:builder.SslMode = Npgsql.SslMode.Disable|};
                    {|E128347:builder.SslMode = Npgsql.SslMode.Require|};
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WeakConnectionString_Fires()
    {
        return VerifyAsync("""
                    var connection = new Microsoft.Data.SqlClient.SqlConnection({|E128347:"Server=db;TrustServerCertificate=true"|});
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StrictEncryptAndStrongSslMode_AreSilent()
    {
        return VerifyAsync("""
                    var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
                    {
                        TrustServerCertificate = true,
                        Encrypt = Microsoft.Data.SqlClient.SqlConnectionEncryptOption.Strict
                    };
                    var npgsql = new Npgsql.NpgsqlConnectionStringBuilder { SslMode = Npgsql.SslMode.VerifyFull };
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBuilderUsesStrictEncryptionAndCertificateValidation()
    {
        return VerifyAsync("""
                    var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder();
                    builder.Encrypt = Microsoft.Data.SqlClient.SqlConnectionEncryptOption.Strict;
                    builder.TrustServerCertificate = true;
                    builder.TrustServerCertificate = false;
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheConnectionStringUsesTheEncryptionAlias()
    {
        return VerifyAsync("""
                    var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder();
                    builder.ConnectionString = {|E128347:"Use Encryption for Data=No;Trust Server Certificate=No"|};
                    builder.ConnectionString = "Encrypt=Strict;Trust Server Certificate=Yes";
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTransportSettingsAreNotConstant()
    {
        return VerifyAsync("""
                    var builder = new Npgsql.NpgsqlConnectionStringBuilder();
                    builder.SslMode = System.Enum.Parse<Npgsql.SslMode>("VerifyFull");
                    builder.ConnectionString = new string(System.Array.Empty<char>());
            """);
    }
}
