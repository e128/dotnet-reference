using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EnumParseResultNotValidatedExtraBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAnIdentifierArgumentWithoutAGuard()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumParseResultNotValidatedAnalyzer>("""
            using System;

            enum Mode
            {
                None,
                Fast
            }

            class C
            {
                Mode M(string text)
                {
                    return {|E128333:Enum.Parse<Mode>(text)|};
                }

                bool N(string text)
                {
                    return {|E128333:Enum.TryParse<Mode>(text, out _)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAConstantArgumentAndAFieldInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumParseResultNotValidatedAnalyzer>("""
            using System;

            enum Mode
            {
                None,
                Fast
            }

            class C
            {
                static readonly Mode Default = {|E128333:Enum.Parse<Mode>("Fast")|};

                Mode M() => {|E128333:Enum.Parse<Mode>("None")|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnExpressionBodyChecksIsDefined()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumParseResultNotValidatedAnalyzer>("""
            using System;

            enum Mode
            {
                None,
                Fast
            }

            class C
            {
                bool M(string text) => Enum.TryParse<Mode>(text, out var mode) && Enum.IsDefined(mode);

                Mode N(string text)
                {
                    Mode parsed = Enum.Parse<Mode>(text);
                    return Enum.IsDefined(typeof(Mode), parsed) ? parsed : Mode.None;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNoIsDefinedCallChecksTheParsedValue()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumParseResultNotValidatedAnalyzer>("""
            using System;

            enum Mode
            {
                None,
                Fast
            }

            sealed class Validator
            {
                public static bool IsDefined(object value) => true;
            }

            class C
            {
                Mode M(string text, Mode other)
                {
                    var mode = {|E128333:Enum.Parse<Mode>(text)|};
                    Local();
                    _ = Enum.IsDefined(other);
                    _ = Validator.IsDefined(mode);
                    return mode;

                    void Local()
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheEnumAttributeCannotBind()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumParseResultNotValidatedAnalyzer>(
            """
            using System;

            [Missing]
            enum Mode
            {
                None,
                Fast
            }

            class C
            {
                Mode M(string text)
                {
                    var mode = {|E128333:Enum.Parse<Mode>(text)|};
                    return mode;
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }
}
