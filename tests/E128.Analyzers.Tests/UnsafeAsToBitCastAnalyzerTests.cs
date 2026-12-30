using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnsafeAsToBitCastAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBothTypesHaveTheSameSize()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           class C
                           {
                               void M()
                               {
                                   int value = 1;
                                   float result = {|E128112:Unsafe.As<int, float>(ref value)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSizesDiffer()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           class C
                           {
                               void M()
                               {
                                   int value = 1;
                                   long result = Unsafe.As<int, long>(ref value);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTargetIsAReferenceType()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           class C
                           {
                               void M()
                               {
                                   int value = 1;
                                   object result = {|E128112:Unsafe.As<int, object>(ref value)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSourceIsAReferenceType()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           class C
                           {
                               void M()
                               {
                                   object value = new();
                                   int result = {|E128112:Unsafe.As<object, int>(ref value)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResultIsUsedAsAReference()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           class C
                           {
                               static void Use(ref float value)
                               {
                               }

                               void M()
                               {
                                   int value = 1;
                                   Unsafe.As<int, float>(ref value) = 1f;
                                   ref float alias = ref Unsafe.As<int, float>(ref value);
                                   Use(ref Unsafe.As<int, float>(ref value));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCalledThroughUsingStatic()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using static System.Runtime.CompilerServices.Unsafe;
                           class C
                           {
                               float M(int value)
                               {
                                   return {|E128112:As<int, float>(ref value)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenACharAndAShortShareTheirSize()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           class C
                           {
                               short M(char value)
                               {
                                   return {|E128112:Unsafe.As<char, short>(ref value)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenATypeHasAPointerDependentSize()
    {
        return AnalyzerTestRunner.VerifyAsync<UnsafeAsToBitCastAnalyzer>("""
                           using System.Runtime.CompilerServices;
                           class C
                           {
                               nint M(long value)
                               {
                                   return Unsafe.As<long, nint>(ref value);
                               }
                           }
                           """);
    }
}
