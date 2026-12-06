using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReferenceTypeInFinalizerAnalyzerTests
{
    private const string LoggerStub = """
                                      public sealed class Logger
                                      {
                                          public void Log(string message) { }
                                      }
                                      """;

    private static readonly AnalyzerTestOptions Options = new() { Sources = [LoggerStub] };

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<ReferenceTypeInFinalizerAnalyzer>(code, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFinalizerReadsAReferenceField()
    {
        return VerifyAsync("""
                           public sealed class C
                           {
                               private readonly string name = string.Empty;

                               ~C()
                               {
                                   _ = {|E128291:name|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFinalizerCallsAMethodOnAReferenceField()
    {
        return VerifyAsync("""
                           public sealed class C
                           {
                               private readonly Logger logger = new Logger();

                               ~C()
                               {
                                   {|E128291:logger.Log("x")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFinalizerReadsAValueField()
    {
        return VerifyAsync("""
                           public sealed class C
                           {
                               private readonly int count;

                               ~C()
                               {
                                   _ = count;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFinalizerCallsDisposeFalse()
    {
        return VerifyAsync("""
                           public sealed class C : System.IDisposable
                           {
                               public void Dispose() => Dispose(true);

                               ~C()
                               {
                                   Dispose(false);
                               }

                               private void Dispose(bool disposing)
                               {
                                   if (disposing)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFinalizerCallsAPInvokeMethod()
    {
        return VerifyAsync("""
                           public sealed class C
                           {
                               [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "free")]
                               private static extern void NativeFree(System.IntPtr pointer);

                               ~C()
                               {
                                   NativeFree(System.IntPtr.Zero);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFinalizerCallsMarshal()
    {
        return VerifyAsync("""
                           public sealed class C
                           {
                               ~C()
                               {
                                   System.Runtime.InteropServices.Marshal.FreeHGlobal(System.IntPtr.Zero);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeBoolTouchesReferencesInsideTheDisposingBranch()
    {
        return VerifyAsync("""
                           public sealed class C : System.IDisposable
                           {
                               private readonly Logger logger = new Logger();

                               public void Dispose() => Dispose(true);

                               private void Dispose(bool disposing)
                               {
                                   if (disposing)
                                   {
                                       logger.Log("disposed");
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDisposeBoolTouchesReferencesOutsideTheDisposingBranch()
    {
        return VerifyAsync("""
                           public sealed class C : System.IDisposable
                           {
                               private readonly Logger logger = new Logger();

                               public void Dispose() => Dispose(true);

                               private void Dispose(bool disposing)
                               {
                                   if (disposing)
                                   {
                                       logger.Log("disposed");
                                   }

                                   {|E128291:logger.Log("finalized")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeBoolTouchesAValueFieldOutsideTheDisposingBranch()
    {
        return VerifyAsync("""
                           public sealed class C : System.IDisposable
                           {
                               private readonly int count;

                               public void Dispose() => Dispose(true);

                               private void Dispose(bool disposing)
                               {
                                   if (disposing)
                                   {
                                   }

                                   _ = count;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenDisposeBoolHasNoDisposingBranch()
    {
        return VerifyAsync("""
                           public sealed class C : System.IDisposable
                           {
                               private readonly Logger logger = new Logger();

                               public void Dispose() => Dispose(true);

                               private void Dispose(bool disposing)
                               {
                                   {|E128291:logger.Log("finalized")|};
                               }
                           }
                           """);
    }
}
