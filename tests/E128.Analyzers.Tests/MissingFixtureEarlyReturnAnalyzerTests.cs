using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MissingFixtureEarlyReturnAnalyzerTests
{
    private static readonly ReferenceAssemblies Net100WithXunit = ReferenceAssemblies.Net.Net100
        .AddPackages([
            new PackageIdentity("xunit.v3.core", "3.2.2"),
            new PackageIdentity("xunit.v3.assert", "3.2.2")
        ]);

    private static Task VerifySilentlyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MissingFixtureEarlyReturnAnalyzer>(
            code,
            options: new AnalyzerTestOptions { References = Net100WithXunit });
    }

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<MissingFixtureEarlyReturnAnalyzer>(
            code,
            options: new AnalyzerTestOptions { References = Net100WithXunit });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFactReturnsOnMissingFile()
    {
        return VerifyAsync("""
                           using System.IO;
                           using Xunit;

                           public sealed class Subject
                           {
                               [Fact]
                               public void ConvertsFixture()
                               {
                                   if (!File.Exists("fixture.html"))
                                   {
                                       {|E128428:return;|}
                                   }

                                   Assert.NotNull("fixture.html");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheoryReturnsOnMissingDirectory()
    {
        return VerifyAsync("""
                           using System.IO;
                           using System.Threading.Tasks;
                           using Xunit;

                           public sealed class Subject
                           {
                               [Theory]
                               [InlineData("fixture")]
                               public async Task ConvertsAsync(string name)
                               {
                                   if (!Directory.Exists(name))
                                       {|E128428:return;|}

                                   await Task.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConditionUsesIsFalse()
    {
        return VerifyAsync("""
                           using System.IO;
                           using Xunit;

                           public sealed class Subject
                           {
                               [Fact]
                               public void ConvertsFixture()
                               {
                                   if (File.Exists("fixture") is false)
                                   {
                                       {|E128428:return;|}
                                   }

                                   Assert.NotNull("fixture");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConditionUsesEqualsFalse()
    {
        return VerifyAsync("""
                           using System.IO;
                           using Xunit;

                           public sealed class Subject
                           {
                               [Fact]
                               public void ConvertsFixture()
                               {
                                   if (File.Exists("fixture") == false)
                                   {
                                       {|E128428:return;|}
                                   }

                                   Assert.NotNull("fixture");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCompoundConditionContainsNegatedCheck()
    {
        return VerifyAsync("""
                           using System.IO;
                           using Xunit;

                           public sealed class Subject
                           {
                               [Fact]
                               public void ConvertsFixture()
                               {
                                   var path = "fixture";
                                   if (string.IsNullOrEmpty(path) || !File.Exists(path))
                                   {
                                       {|E128428:return;|}
                                   }

                                   Assert.NotNull(path);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCheckIsPositive()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           if (File.Exists("fixture"))
                                           {
                                               return;
                                           }

                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConditionChecksAnotherType()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public static class Probe
                                   {
                                       public static bool Exists(string path) => true;
                                   }

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           if (!Probe.Exists("fixture"))
                                           {
                                               return;
                                           }

                                           var info = new FileInfo("fixture");
                                           if (!info.Exists)
                                           {
                                               return;
                                           }

                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGuardCallsAssertSkipWhen()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           if (!File.Exists("fixture"))
                                           {
                                               Assert.SkipWhen(true, "fixture missing");
                                               return;
                                           }

                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGuardCallsSkipIf()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public static class Skip
                                   {
                                       public static void If(bool condition) { }
                                   }

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           if (!File.Exists("fixture"))
                                           {
                                               Skip.If(true);
                                               return;
                                           }

                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFactDeclaresSkip()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact(Skip = "later")]
                                       public void ConvertsFixture()
                                       {
                                           if (!File.Exists("fixture"))
                                           {
                                               return;
                                           }

                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGuardIsInsideLocalFunction()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           void Helper()
                                           {
                                               if (!File.Exists("fixture"))
                                               {
                                                   return;
                                               }
                                           }

                                           Helper();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGuardIsInsideLambda()
    {
        return VerifySilentlyAsync("""
                                   using System;
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           Action check = () =>
                                           {
                                               if (!File.Exists("fixture"))
                                               {
                                                   return;
                                               }
                                           };

                                           check();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsNotATest()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;

                                   public sealed class Subject
                                   {
                                       public void ConvertsFixture()
                                       {
                                           if (!File.Exists("fixture"))
                                           {
                                               return;
                                           }
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeChecksTempDirectory()
    {
        return VerifySilentlyAsync("""
                                   using System;
                                   using System.IO;

                                   public sealed class Subject : IDisposable
                                   {
                                       private readonly string _root = "temp";

                                       public void Dispose()
                                       {
                                           if (!Directory.Exists(_root))
                                           {
                                               return;
                                           }
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConditionComparesTrue()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           if (File.Exists("fixture") == true)
                                           {
                                               return;
                                           }

                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompilationHasNoXunit()
    {
        return AnalyzerTestRunner.VerifyAsync<MissingFixtureEarlyReturnAnalyzer>("""
                                   using System.IO;

                                   public sealed class Subject
                                   {
                                       public void Run()
                                       {
                                           if (!File.Exists("fixture"))
                                           {
                                               return;
                                           }
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenExistsTokenIsAbsent()
    {
        return VerifySilentlyAsync("""
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGuardReturnsValue()
    {
        return VerifySilentlyAsync("""
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public int ConvertsFixture()
                                       {
                                           if (!File.Exists("fixture"))
                                           {
                                               return 0;
                                           }

                                           return 1;
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConditionUsesNotEqualsTrue()
    {
        return VerifyAsync("""
                           using System.IO;
                           using Xunit;

                           public sealed class Subject
                           {
                               [Fact]
                               public void ConvertsFixture()
                               {
                                   if (File.Exists("fixture") != true)
                                   {
                                       {|E128428:return;|}
                                   }

                                   Assert.NotNull("fixture");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGuardBranchCanThrow()
    {
        return VerifySilentlyAsync("""
                                   using System;
                                   using System.IO;
                                   using Xunit;

                                   public sealed class Subject
                                   {
                                       [Fact]
                                       public void ConvertsFixture()
                                       {
                                           var flag = DateTime.Now.Ticks > 0;
                                           if (!File.Exists("fixture"))
                                           {
                                               if (flag)
                                               {
                                                   throw new IOException();
                                               }

                                               return;
                                           }

                                           Assert.NotNull("fixture");
                                       }
                                   }
                                   """);
    }
}
