using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnsafeAsPointerEscapeAnalyzerTests
{
    private static AnalyzerTestOptions Options => new() { AllowUnsafe = true };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePointerIsNotPinned()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 void M(int[] values)
                                                                                 {
                                                                                     void* pointer = {|E128125:Unsafe.AsPointer(ref values[0])|};
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallIsInsideAFixedBlock()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 void M(int[] values)
                                                                                 {
                                                                                     fixed (int* pointer = values)
                                                                                     {
                                                                                         void* other = Unsafe.AsPointer(ref pointer[0]);
                                                                                     }
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStackLocalLivesInAnAsyncMethod()
    {
        // An async member moves its locals into a heap state machine, which moves during a collection.
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             using System.Threading.Tasks;
                                                                             class C
                                                                             {
                                                                                 async Task M(int parameter)
                                                                                 {
                                                                                     unsafe
                                                                                     {
                                                                                         void* pointer = {|E128125:Unsafe.AsPointer(ref parameter)|};
                                                                                     }

                                                                                     await Task.Yield();
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePointerIsReturnedFromTheMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 void* M()
                                                                                 {
                                                                                     int local = 1;
                                                                                     return {|E128125:Unsafe.AsPointer(ref local)|};
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePointerIsStoredInAField()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 private void* _pointer;

                                                                                 void M()
                                                                                 {
                                                                                     int local = 1;
                                                                                     _pointer = {|E128125:Unsafe.AsPointer(ref local)|};
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePointerTargetsAStackLocal()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 void M(int parameter)
                                                                                 {
                                                                                     int local = 1;
                                                                                     void* first = Unsafe.AsPointer(ref local);
                                                                                     void* second = Unsafe.AsPointer(ref parameter);
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStackPointerOnlyFlowsIntoACallInsideAReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 int M()
                                                                                 {
                                                                                     int x = 0;
                                                                                     return Sum((int*)Unsafe.AsPointer(ref x));
                                                                                 }

                                                                                 static int Sum(int* values) => 0;
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStackPointerOnlyFlowsIntoACallInsideAnExpressionBody()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 static int F(int a) => Read(Unsafe.AsPointer(ref a));

                                                                                 static int Read(void* source) => 0;
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAFieldReceivesTheResultOfACallThatTookThePointer()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 private int _field;

                                                                                 void M()
                                                                                 {
                                                                                     int x = 0;
                                                                                     _field = Use(Unsafe.AsPointer(ref x));
                                                                                 }

                                                                                 static int Use(void* source) => 0;
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheCastPointerIsReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 int* M()
                                                                                 {
                                                                                     int x = 0;
                                                                                     return (int*){|E128125:Unsafe.AsPointer(ref x)|};
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThePointerIsStoredThroughAPointerIndirection()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsPointerEscapeAnalyzer>("""
                                                                             using System.Runtime.CompilerServices;
                                                                             unsafe class C
                                                                             {
                                                                                 void M(void** destination)
                                                                                 {
                                                                                     int x = 0;
                                                                                     *destination = {|E128125:Unsafe.AsPointer(ref x)|};
                                                                                 }
                                                                             }
                                                                             """, options: Options);
    }
}
