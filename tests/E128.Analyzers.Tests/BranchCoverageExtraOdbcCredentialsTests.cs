using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;
using static E128.Analyzers.Tests.OdbcConnectionStringCredentialsBranchCoverageTests;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraOdbcCredentialsTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new OdbcConnectionStringCredentialsAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCredentialTextIsAMethodArgument()
    {
        return VerifyAsync(Body(
            """        System.Console.WriteLine($"Server={server};Pwd={pwd}");""",
            "    static void Consume(string value) { }"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCredentialTextIsAssignedToAFieldOrAParameter()
    {
        return VerifyAsync(Body("""
                _field = $"Server={server};Uid={user}";
                pwd = $"Server={server};Uid={user}";
                """,
            "    private string _field = \"\";"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAssignedLocalFlowsToAConnection()
    {
        return VerifyAsync(Body("""
                string text;
                text = $"Server={server};Pwd={pwd}";
                _ = new OdbcConnection(text);
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalIsWrittenByARefArgument()
    {
        return VerifyAsync(Body("""
                var text = $"Server={server};Uid={user}";
                Reset(ref text);
                _ = new OdbcConnection(text);
                """,
            "    static void Reset(ref string value) => value = \"\";"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalIsOverwrittenByDeconstructionBeforeTheConnection()
    {
        return VerifyAsync(Body("""
                var text = $"Server={server};Pwd={pwd}";
                (text, _) = ("Server=safe", 0);
                _ = new OdbcConnection(text);
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalIsRewrittenThroughARefAliasBeforeTheConnection()
    {
        return VerifyAsync(Body("""
                var text = $"Server={server};Pwd={pwd}";
                ref var alias = ref text;
                alias = "Server=safe";
                _ = new OdbcConnection(text);
                """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalIsAssignedToAnotherProperty()
    {
        return VerifyAsync(Body("""
                var text = $"Server={server};Pwd={pwd}";
                var plain = new Plain();
                plain.Other = text;
                """,
            "    public class Plain\n    {\n        public string Other { get; set; } = \"\";\n    }"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStringIsWrappedInAnUnknownInvocation()
    {
        return VerifyAsync(Body(
            """        new OdbcConnection(Wrap($"Server={server};Uid={user};"));""",
            "    static string Wrap(string value) => value;"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFormatArgsComeFromACollectionExpression()
    {
        return VerifyAsync(Body("""
                new OdbcConnection(string.Format("Driver=x;Uid={0};", (object[])[{|E128383:user|}]));
                """));
    }
}
