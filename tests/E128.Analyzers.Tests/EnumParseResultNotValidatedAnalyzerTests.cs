using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EnumParseResultNotValidatedAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenParseResultHasNoDefinedCheck()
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
                                   var mode = {|E128333:Enum.Parse<Mode>(text)|};
                                   return mode;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTryParseResultHasNoDefinedCheck()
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
                                   {|E128333:Enum.TryParse<Mode>(text, out var mode)|};
                                   return mode;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenIsDefinedGuardsTheParseResult()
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
                                   var mode = Enum.Parse<Mode>(text);
                                   return Enum.IsDefined(mode) ? mode : Mode.None;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheEnumCarriesFlags()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumParseResultNotValidatedAnalyzer>("""
                           using System;

                           [Flags]
                           enum Mode
                           {
                               None = 0,
                               Fast = 1
                           }

                           class C
                           {
                               Mode M(string text)
                               {
                                   return Enum.Parse<Mode>(text);
                               }
                           }
                           """);
    }
}
