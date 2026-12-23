using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Metamorphic checks for the statement-list failure mode. Each fixer below removes a whole
///     statement in its accept case. The same statement placed where no statement list holds it, or
///     next to directive trivia, must get no fix: a removal there leaves an empty embedded statement
///     or an unbalanced <c lang="csharp">#if</c>. <c lang="csharp">FixSyntax.CanRemoveStatement</c> owns the decision.
/// </summary>
public sealed class StatementListMetamorphicTests
{
    private const string Hole = "STATEMENT";

    public static TheoryData<string> Shapes =>
    [
        "if (System.Environment.TickCount > 0)\n            STATEMENT",
        "if (System.Environment.TickCount > 0) { }\n        else\n            STATEMENT",
        "while (System.Environment.TickCount < 0)\n            STATEMENT",
        "foreach (var _ in new int[1])\n            STATEMENT",
        "#if !E128_NEVER_DEFINED\n        STATEMENT\n#endif"
    ];

    [Theory]
    [Trait("Category", "CI")]
    [MemberData(nameof(Shapes))]
    public Task WeakTlsSwitch_DeclinesOutsideAStatementList(string shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var source = """
            using System;
            class C
            {
                void M()
                {
                    BODY
                }
            }
            """.Replace("BODY", shape.Replace(
            Hole,
            "{|E128146:AppContext.SetSwitch(\"Switch.System.Net.DontEnableSchUseStrongCrypto\", true)|};",
            StringComparison.Ordinal), StringComparison.Ordinal);

        return CodeFixTestRunner.NoFixAsync<FipsTlsVersionAnalyzer, WeakTlsSwitchCodeFixProvider>(source);
    }

    [Theory]
    [Trait("Category", "CI")]
    [MemberData(nameof(Shapes))]
    public Task CertificateValidationBypass_DeclinesOutsideAStatementList(string shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var source = """
            using System.Net.Http;
            class C
            {
                HttpClient M()
                {
                    var handler = new HttpClientHandler();
                    BODY
                    return new HttpClient(handler);
                }
            }
            """.Replace("BODY", shape.Replace(
            Hole,
            "{|E128156:handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true|};",
            StringComparison.Ordinal), StringComparison.Ordinal);

        return CodeFixTestRunner.NoFixAsync<HttpClientCertificateBypassAnalyzer, CertificateValidationBypassCodeFixProvider>(source);
    }
}
