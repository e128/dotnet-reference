using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BenchmarkConstructorSetupAnalyzerTests
{
    private const string Stub = """
                               using System;

                               namespace BenchmarkDotNet.Attributes
                               {
                                   [AttributeUsage(AttributeTargets.Method)]
                                   public sealed class BenchmarkAttribute : Attribute
                                   {
                                   }
                               }
                               """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<BenchmarkConstructorSetupAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [Stub] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConstructorCallsProcessStart()
    {
        return VerifyAsync("""
                           using System.Diagnostics;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = Process.Start("tool");
                               }
                           }

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   var worker = {|E128425:new Worker()|};
                                   return worker.GetHashCode();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConstructorCallsFileIo()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = File.ReadAllText("config.txt");
                               }
                           }

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   var worker = {|E128425:new Worker()|};
                                   return worker.GetHashCode();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenConstructorCallsSameTypeHelperWithFileIo()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = Resolve();
                               }

                               private static string Resolve()
                               {
                                   return File.Exists("tool") ? "tool" : "other";
                               }
                           }

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   var worker = {|E128425:new Worker()|};
                                   return worker.GetHashCode();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBenchmarkUsesTargetTypedCreation()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = File.Exists("tool");
                               }
                           }

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   Worker worker = {|E128425:new()|};
                                   return worker.GetHashCode();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenConstructorHasNoSideEffects()
    {
        return VerifyAsync("""
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public int Value { get; set; }
                           }

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   var worker = new Worker { Value = 1 };
                                   return worker.Value;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenTypeIsNotSourceDeclared()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   var values = new List<int> { 1, 2, 3 };
                                   return values.Count;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenMethodIsNotMarkedWithBenchmark()
    {
        return VerifyAsync("""
                           using System.Diagnostics;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = Process.Start("tool");
                               }
                           }

                           internal sealed class Benchmarks
                           {
                               public int Run()
                               {
                                   var worker = new Worker();
                                   return worker.GetHashCode();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenBenchmarkAttributeTypeIsAbsent()
    {
        return AnalyzerTestRunner.VerifyAsync<BenchmarkConstructorSetupAnalyzer>("""
                           using System;
                           using System.Diagnostics;

                           internal sealed class BenchmarkAttribute : Attribute
                           {
                           }

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = Process.Start("tool");
                               }
                           }

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   var worker = new Worker();
                                   return worker.GetHashCode();
                               }
                           }
                           """);
    }
}
