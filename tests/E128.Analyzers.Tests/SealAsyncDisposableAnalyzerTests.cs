using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SealAsyncDisposableAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<SealAsyncDisposableAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeIsSealed()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public sealed class C : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync()
                               {
                                   return ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSealedPartialTypeIsDeclaredAcrossParts()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public sealed partial class C : IAsyncDisposable
                           {
                           }

                           public sealed partial class C
                           {
                               public ValueTask DisposeAsync()
                               {
                                   return ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenVirtualDisposeAsyncCoreExists()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class C : IAsyncDisposable
                           {
                               public async ValueTask DisposeAsync()
                               {
                                   await this.DisposeAsyncCore();
                                   GC.SuppressFinalize(this);
                               }

                               protected virtual ValueTask DisposeAsyncCore()
                               {
                                   return ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExternallyVisibleClassHasNoHook()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class {|E128392:C|} : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync()
                               {
                                   return ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeImplementsBothDisposableInterfaces()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class C : IDisposable, IAsyncDisposable
                           {
                               public void Dispose()
                               {
                               }

                               public ValueTask DisposeAsync()
                               {
                                   return ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeIsInternal()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           internal class C : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync()
                               {
                                   return ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPartialTypeUsesAliasAndNonVirtualHook()
    {
        return VerifyAsync("""
                           using System.Threading.Tasks;
                           using Contract = System.IAsyncDisposable;
                           public partial class {|E128392:Owner|} : Contract
                           {
                               ValueTask Contract.DisposeAsync() => ValueTask.CompletedTask;
                           }
                           public partial class Owner
                           {
                               protected ValueTask DisposeAsyncCore() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeAsyncIsVirtual()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;
                           public class Owner : IAsyncDisposable
                           {
                               public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPublicNestedClassSitsInInternalType()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;
                           internal class Outer
                           {
                               public class Owner : IAsyncDisposable
                               {
                                   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBenchmarkClassRequiresUnsealed()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           namespace BenchmarkDotNet.Attributes
                           {
                               public class BenchmarkAttribute : Attribute { }
                           }

                           namespace Sample
                           {
                               using BenchmarkDotNet.Attributes;

                               public class RoundTrip : IAsyncDisposable
                               {
                                   [Benchmark]
                                   public int Run() => 1;

                                   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeDerivesFromDispatchProxy()
    {
        return VerifyAsync("""
                           using System;
                           using System.Reflection;
                           using System.Threading.Tasks;

                           public class Fake : DispatchProxy, IAsyncDisposable
                           {
                               protected override object? Invoke(MethodInfo? method, object?[]? args) => 1;

                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncDisposableComesThroughDerivedInterface()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public interface IWorker : IAsyncDisposable
                           {
                           }

                           public class {|E128392:C|} : IWorker
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAsyncDisposableComesFromBaseClass()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class {|E128392:Base|} : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                           }

                           public class {|E128392:Derived|} : Base
                           {
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPlainAsyncDisposableClassHasNoHook()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class {|E128392:Widget|} : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyWrongShapedHooksExist()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class {|E128392:C|} : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                               private static ValueTask DisposeAsyncCore(int value) => ValueTask.CompletedTask;
                               private ValueTask DisposeAsyncCore(int first, int second) => ValueTask.CompletedTask;
                               private ValueTask<T> DisposeAsyncCore<T>() => ValueTask.FromResult(default(T)!);
                               private Task DisposeAsyncCore() => Task.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenHookNameIsAField()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class {|E128392:C|} : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                               protected int DisposeAsyncCore;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyHookIsProtectedAndNonVirtual()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class {|E128392:C|} : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                               protected ValueTask DisposeAsyncCore() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyHookIsInternalVirtual()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class {|E128392:C|} : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                               internal virtual ValueTask DisposeAsyncCore() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenProtectedInternalVirtualHookExists()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public class C : IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                               protected internal virtual ValueTask DisposeAsyncCore() => ValueTask.CompletedTask;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBaseClassDeclaresVirtualHook()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading.Tasks;

                           public abstract class Base
                           {
                               protected virtual ValueTask DisposeAsyncCore() => ValueTask.CompletedTask;
                           }

                           public class C : Base, IAsyncDisposable
                           {
                               public ValueTask DisposeAsync() => this.DisposeAsyncCore();
                           }
                           """);
    }
}
