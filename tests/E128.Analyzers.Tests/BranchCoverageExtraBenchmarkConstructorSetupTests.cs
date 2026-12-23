using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraBenchmarkConstructorSetupTests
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

    private static Task VerifyAsync(string code, params string[] extraSources)
    {
        return AnalyzerTestRunner.VerifyAsync<BenchmarkConstructorSetupAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [Stub, .. extraSources] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_Throws_WhenContextIsNull()
    {
        var analyzer = new BenchmarkConstructorSetupAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForExpressionBodiedBenchmarkAndConstructor()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker() => _ = File.Exists("config.txt");
                           }

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run() => {|E128425:new Worker()|}.GetHashCode();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ForExplicitEmptyConstructor()
    {
        return VerifyAsync("""
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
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

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ForNonBenchmarkAttribute()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = File.Exists("config.txt");
                               }
                           }

                           internal sealed class Benchmarks
                           {
                               [Obsolete("Not a benchmark.")]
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
    public Task NoReport_WhenSideEffectSitsInTheBaseConstructor()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal class BaseWorker
                           {
                               public BaseWorker()
                               {
                                   _ = File.Exists("config.txt");
                               }
                           }

                           internal sealed class Worker : BaseWorker
                           {
                               public Worker()
                                   : base()
                               {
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

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForSameTypeChainedConstructorWithSideEffect()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                                   : this(0)
                               {
                               }

                               public Worker(int value)
                               {
                                   _ = File.Exists(value.ToString());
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
    public Task NoReport_WhenConstructorChainExceedsMaxDepth()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                                   : this(1)
                               {
                               }

                               public Worker(int first)
                                   : this(first, 2)
                               {
                               }

                               public Worker(int first, int second)
                                   : this(first, second, 3)
                               {
                               }

                               public Worker(int first, int second, int third)
                                   : this(first, second, third, 4)
                               {
                               }

                               public Worker(int first, int second, int third, int fourth)
                               {
                                   _ = first + second + third + fourth;
                                   _ = File.Exists("config.txt");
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

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenHelperIsOnlyReachableAtDepthOne()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                                   : this(1)
                               {
                               }

                               public Worker(int first)
                                   : this(first, 2)
                               {
                               }

                               public Worker(int first, int second)
                               {
                                   _ = first + second;
                                   _ = Resolve();
                               }

                               private static string Resolve()
                               {
                                   return File.Exists("config.txt") ? "a" : "b";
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

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForFileInfoCreationInConstructor()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = new object();
                                   _ = new FileInfo("config.txt");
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
    public Task NoReport_WhenConstructorIsDeclaredInAnotherSourceTree()
    {
        const string remoteWorker = """
                                    using System.IO;

                                    internal sealed class RemoteWorker
                                    {
                                        public RemoteWorker()
                                        {
                                            _ = File.Exists("config.txt");
                                        }
                                    }
                                    """;

        return VerifyAsync("""
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Benchmarks
                           {
                               [Benchmark]
                               public int Run()
                               {
                                   var worker = new RemoteWorker();
                                   return worker.GetHashCode();
                               }
                           }
                           """,
            remoteWorker);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ForRecursiveHelperThatDoesNoSideEffect()
    {
        return VerifyAsync("""
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   Recurse();
                               }

                               private static void Recurse()
                               {
                                   Recurse();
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

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForExpressionBodiedSameTypeHelper()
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

                               private static bool Resolve() => File.Exists("config.txt");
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
    public Task NoReport_ForSameTypeHelperWithoutSideEffect()
    {
        return VerifyAsync("""
                           using BenchmarkDotNet.Attributes;

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = Compute();
                               }

                               private static int Compute()
                               {
                                   return 42;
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

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ForHelperOnAnotherType()
    {
        return VerifyAsync("""
                           using System.IO;
                           using BenchmarkDotNet.Attributes;

                           internal static class Helper
                           {
                               public static string Read()
                               {
                                   return File.ReadAllText("config.txt");
                               }
                           }

                           internal sealed class Worker
                           {
                               public Worker()
                               {
                                   _ = Helper.Read();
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
