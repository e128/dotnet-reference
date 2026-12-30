using System;
using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FunctionPointerTypeAnalyzerTests
{

    private static AnalyzerTestOptions Options => new() { AllowUnsafe = true };

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        var exception = Assert.Throws<ArgumentNullException>(static () => new FunctionPointerTypeAnalyzer().Initialize(null!));
        Assert.Equal("context", exception.ParamName);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnAField()
    {
        return AnalyzerTestRunner.VerifyAsync<FunctionPointerTypeAnalyzer>("""
                           unsafe class C
                           {
                               {|E128200:delegate*<int, int>|} field;
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnAnUnmanagedPointer()
    {
        return AnalyzerTestRunner.VerifyAsync<FunctionPointerTypeAnalyzer>("""
                           unsafe class C
                           {
                               {|E128200:delegate* unmanaged[Cdecl]<int, void>|} field;
                           }
                           """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnALocal()
    {
        return AnalyzerTestRunner.VerifyAsync<FunctionPointerTypeAnalyzer>("""
                           unsafe class C
                           {
                               void M()
                               {
                                   {|E128200:delegate*<int, int>|} f = null;
                               }
                           }
                           """, options: Options);
    }

    [Theory]
    [InlineData("delegate*<int, int>", "")]
    [InlineData("delegate* unmanaged[Cdecl]<int, int>", "[UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]")]
    [Trait("Category", "CI")]
    public Task Reports_ThePolicyMessage_WhenTakingAStaticMethodAddress(string pointerType, string attribute)
    {
        var diagnostic = new DiagnosticResult(FunctionPointerTypeAnalyzer.DiagnosticId, DiagnosticSeverity.Warning)
            .WithLocation(0)
            .WithMessage($"Function pointer type '{pointerType}' requires an unsafe context. Prefer a managed delegate where the signature and calling convention allow it.");

        return AnalyzerTestRunner.VerifyAsync<FunctionPointerTypeAnalyzer>($$"""
                           using System.Runtime.CompilerServices;
                           using System.Runtime.InteropServices;

                           unsafe class C
                           {
                               {{attribute}}
                               static int Twice(int value) => value + value;

                               void M()
                               {
                                   {|#0:{{pointerType}}|} pointer = &Twice;
                                   _ = pointer(2);
                               }
                           }
                           """, diagnostic, Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeIsADelegate()
    {
        return AnalyzerTestRunner.VerifyAsync<FunctionPointerTypeAnalyzer>("""
                           class C
                           {
                               System.Func<int, int> field;
                           }
                           """, options: Options);
    }
}
