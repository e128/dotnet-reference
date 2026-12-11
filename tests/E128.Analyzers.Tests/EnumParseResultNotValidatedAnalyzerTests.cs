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
    public Task Silent_WhenIsDefinedGuardsAnOutVarTryParseResult()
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
                               bool M(string text, Mode current)
                               {
                                   return Enum.TryParse<Mode>(text, out var target)
                                          && Enum.IsDefined(target)
                                          && current == target;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenIsDefinedReadsAConfigurationBoundProperty()
    {
        return AnalyzerTestRunner.VerifyAsync<EnumParseResultNotValidatedAnalyzer>("""
                           using System;

                           enum Mode
                           {
                               None,
                               Fast
                           }

                           sealed class Options
                           {
                               public Mode Engine { get; set; }
                           }

                           class C
                           {
                               string? M(Options options)
                               {
                                   if (!Enum.IsDefined(options.Engine))
                                   {
                                       return "Engine must be a defined Mode value.";
                                   }

                                   return null;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGetValuesEnumeratesTheEnum()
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
                               int M()
                               {
                                   var count = 0;
                                   foreach (var mode in Enum.GetValues<Mode>())
                                   {
                                       count++;
                                   }

                                   return count;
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
