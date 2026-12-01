using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NonPublicBclReflectionAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAMethodLookupAsksForNonPublicMembers()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System.Reflection;
                           class C
                           {
                               object M()
                               {
                                   return {|E128137:typeof(string).GetMethod("Empty", BindingFlags.NonPublic | BindingFlags.Static)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAFieldLookupAsksForNonPublicMembers()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System.Reflection;
                           class C
                           {
                               object M()
                               {
                                   return {|E128137:typeof(System.Collections.Generic.List<int>)
                                       .GetField("_size", BindingFlags.NonPublic | BindingFlags.Instance)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTypeComesFromNetStandard()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>(
            """
                       using System.Reflection;
                       class C
                       {
                           object M()
                           {
                               return {|E128137:typeof(string).GetMethod("Empty", BindingFlags.NonPublic | BindingFlags.Static)|};
                           }
                       }
                       """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsNotAFrameworkType()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System.Reflection;
                           class C
                           {
                               private void M()
                               {
                               }

                               object N()
                               {
                                   return typeof(C).GetMethod("M", BindingFlags.NonPublic | BindingFlags.Instance);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAUserAssemblyIsNamedLikeAFrameworkAssembly()
    {
        var test = new CSharpAnalyzerTest<NonPublicBclReflectionAnalyzer, DefaultVerifier>
        {
            TestCode = """
                       using System.Reflection;
                       class C
                       {
                           object M()
                           {
                               return typeof(Foo.Widget).GetField("_value", BindingFlags.NonPublic | BindingFlags.Instance);
                           }
                       }
                       """,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100
        };

        test.TestState.AdditionalProjects["System.Foo"].Sources.Add("namespace Foo { public class Widget { } }");
        test.TestState.AdditionalProjectReferences.Add("System.Foo");

        return test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLookupAsksForPublicMembers()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System.Reflection;
                           class C
                           {
                               object M()
                               {
                                   return typeof(string).GetMethod("IsNullOrEmpty", BindingFlags.Public | BindingFlags.Static);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTypeComesFromGetType()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class C
                           {
                               object M()
                               {
                                   return {|E128137:"".GetType().GetMethod("Empty", BindingFlags.NonPublic | BindingFlags.Static)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverIsNotATypeOfExpression()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class C
                           {
                               object M(Type type)
                               {
                                   return type.GetMethod("Empty", BindingFlags.NonPublic | BindingFlags.Static);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReceiverIsATypeLocal()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class C
                           {
                               object M()
                               {
                                   Type type = typeof(string);
                                   return {|E128137:type.GetMethod("Empty", BindingFlags.NonPublic | BindingFlags.Static)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WithoutOverflowing_WhenTheTypeLocalInitializesItself()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>(
            """
            using System;
            using System.Reflection;
            class C
            {
                object M()
                {
                    Type a = b;
                    Type b = a;
                    return a.GetMethod("Empty", BindingFlags.NonPublic | BindingFlags.Static);
                }
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheGetTypeReceiverIsStaticallyObject()
    {
        return AnalyzerTestRunner.VerifyAsync<NonPublicBclReflectionAnalyzer>("""
                           using System.Reflection;
                           class C
                           {
                               object M(object value)
                               {
                                   return value.GetType().GetField("_secret", BindingFlags.NonPublic | BindingFlags.Instance);
                               }
                           }
                           """);
    }
}
