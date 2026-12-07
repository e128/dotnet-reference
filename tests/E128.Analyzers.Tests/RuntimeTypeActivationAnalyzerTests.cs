using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RuntimeTypeActivationAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenActivatorCreatesAResolvedType()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeTypeActivationAnalyzer>("""
                           using System;

                           class C
                           {
                               void M(string typeName)
                               {
                                   _ = Activator.CreateInstance({|E128293:Type.GetType(typeName)|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheResolvedTypeComesFromALocal()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeTypeActivationAnalyzer>("""
                           using System;

                           class C
                           {
                               void M(string typeName)
                               {
                                   var type = Type.GetType(typeName);
                                   _ = Activator.CreateInstance({|E128293:type|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssemblyLoadReceivesBytes()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeTypeActivationAnalyzer>("""
                           using System.Reflection;

                           class C
                           {
                               void M(byte[] bytes)
                               {
                                   _ = {|E128293:Assembly.Load(bytes)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssemblyLoadContextReadsAStream()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeTypeActivationAnalyzer>("""
                           using System.IO;
                           using System.Runtime.Loader;

                           class C
                           {
                               void M(Stream stream)
                               {
                                   _ = {|E128293:AssemblyLoadContext.Default.LoadFromStream(stream)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeNameIsALiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeTypeActivationAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   _ = Activator.CreateInstance(Type.GetType("System.String"));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBytesAreALiteralArray()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeTypeActivationAnalyzer>("""
                           using System.Reflection;

                           class C
                           {
                               void M()
                               {
                                   _ = Assembly.Load(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForATypeofArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeTypeActivationAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   _ = Activator.CreateInstance(typeof(string));
                               }
                           }
                           """);
    }
}
