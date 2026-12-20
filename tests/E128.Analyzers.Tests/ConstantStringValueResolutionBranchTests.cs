using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConstantStringValueResolutionBranchTests
{
    private const string Usings = """
                                  using System;
                                  using System.Net;


                                  """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedPasswordArgumentAnalyzer>(Usings + code);
    }

    private static Task VerifyLenientAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedPasswordArgumentAnalyzer>(
            Usings + code,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALocalIsIncrementedOrDecremented()
    {
        return VerifyLenientAsync("""
                                  class C
                                  {
                                      void M()
                                      {
                                          string a = "FAKE-a";
                                          a++;
                                          string b = "FAKE-b";
                                          b--;
                                          string c = "FAKE-c";
                                          ++c;
                                          string d = "FAKE-d";
                                          --d;
                                          string e = "FAKE-e";
                                          _ = new NetworkCredential("user", a);
                                          _ = new NetworkCredential("user", b);
                                          _ = new NetworkCredential("user", c);
                                          _ = new NetworkCredential("user", d);
                                          _ = new NetworkCredential("user", {|E128285:e|});
                                      }
                                  }
                                  """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenALocalIsPassedByRefOrOut()
    {
        return VerifyAsync("""
                           class C
                           {
                               static void Touch(ref string value) { }

                               static void Fill(out string value) { value = "FAKE-fill"; }

                               static void Peek(in string value) { }

                               void M()
                               {
                                   string a = "FAKE-a";
                                   Touch(ref a);
                                   string b = "FAKE-b";
                                   Fill(out b);
                                   string c = "FAKE-c";
                                   string other = "FAKE-other";
                                   Touch(ref other);
                                   Peek(in c);
                                   _ = new NetworkCredential("user", a);
                                   _ = new NetworkCredential("user", b);
                                   _ = new NetworkCredential("user", {|E128285:c|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOtherOperatorsTargetOtherValues()
    {
        return VerifyLenientAsync("""
                                  class C
                                  {
                                      void M()
                                      {
                                          int count = 1;
                                          count++;
                                          --count;
                                          var negative = -count;
                                          var flag = true;
                                          var inverted = !flag;
                                          string s = "FAKE-s";
                                          var forgiven = s!;
                                          _ = new NetworkCredential("user", {|E128285:s|});
                                      }
                                  }
                                  """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAFieldHasNoInitializerOrAssignment()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly string _unset;

                               void M()
                               {
                                   _ = new NetworkCredential("user", _unset);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsALoopOrPatternVariable()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(object input)
                               {
                                   foreach (var item in new[] { "FAKE-a" })
                                   {
                                       _ = new NetworkCredential("user", item);
                                   }

                                   if (input is string text)
                                   {
                                       _ = new NetworkCredential("user", text);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFieldsReferenceEachOther()
    {
        return VerifyAsync("""
                           class C
                           {
                               private static readonly string First = Second;

                               private static readonly string Second = First;

                               void M()
                               {
                                   _ = new NetworkCredential("user", First);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAFieldIsReadThroughAMemberAccess()
    {
        return VerifyAsync("""
                           class C
                           {
                               private readonly string _key = "FAKE-key";

                               private static readonly string Shared = "FAKE-shared";

                               void M()
                               {
                                   _ = new NetworkCredential("user", {|E128285:this._key|});
                                   _ = new NetworkCredential("user", {|E128285:C.Shared|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheValueIsNotALocalOrFieldReference()
    {
        return VerifyLenientAsync("""
                                  class C
                                  {
                                      string Name => "FAKE-name";

                                      static string Get() => "FAKE-get";

                                      void M()
                                      {
                                          _ = new NetworkCredential("user", Name);
                                          _ = new NetworkCredential("user", Get());
                                          _ = new NetworkCredential("user", Get() + "x");
                                          _ = new NetworkCredential("user", Missing);
                                      }
                                  }
                                  """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Resolves_LocalsInsideLambdasAndLocalFunctions()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M()
                               {
                                   Action lambda = () =>
                                   {
                                       var inner = "FAKE-inner";
                                       var changed = "FAKE-changed";
                                       changed = "other";
                                       _ = new NetworkCredential("user", {|E128285:inner|});
                                       _ = new NetworkCredential("user", changed);
                                   };

                                   void Local()
                                   {
                                       var inside = "FAKE-local";
                                       _ = new NetworkCredential("user", {|E128285:inside|});
                                   }

                                   lambda();
                                   Local();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Resolves_LocalsDeclaredInTopLevelStatements()
    {
        return VerifyLenientAsync("""
                                  var secret = "FAKE-top";
                                  var changed = "FAKE-changed";
                                  changed = "other";
                                  _ = new NetworkCredential("user", {|E128285:secret|});
                                  _ = new NetworkCredential("user", changed);
                                  """);
    }
}
