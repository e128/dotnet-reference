using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AddIDisposableInterfaceAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<AddIDisposableInterfaceAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPublicDisposeHasNoInterface()
    {
        return VerifyAsync("""
                           namespace Sample;
                           public sealed class Example
                           {
                               public void {|E128388:Dispose|}() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeImplementsIDisposable()
    {
        return VerifyAsync("""
                           using System;
                           namespace Sample;
                           public sealed class Example : IDisposable
                           {
                               public void Dispose() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDisposeTakesAParameter()
    {
        return VerifyAsync("""
                           namespace Sample;
                           public sealed class Example
                           {
                               public void Dispose(bool disposing) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAliasedInterfaceIsDeclaredOnAnotherPart()
    {
        return VerifyAsync("""
                           using Contract = System.IDisposable;
                           public sealed partial class Owner : Contract { }
                           public sealed partial class Owner { public void Dispose() { } }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnceForOverrideOfReportedBase()
    {
        return VerifyAsync("""
                           public class Base { public virtual void {|E128388:Dispose|}() { } }
                           public sealed class Derived : Base { public override void Dispose() { } }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenIDisposableIsAUserDefinedNamesake()
    {
        return VerifyAsync("""
                           public interface IDisposable { void Dispose(); }
                           public sealed class Owner : IDisposable { public void {|E128388:Dispose|}() { } }
                           """);
    }
}
