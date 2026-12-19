using System;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisposalSymbolsBranchCoverageTests
{
    private const string Source = """
        using System;
        using System.Threading.Tasks;

        class Plain { }
        class Resource : IDisposable { public void Dispose() { } }
        class AsyncOnly : IAsyncDisposable { public ValueTask DisposeAsync() => default; }
        interface IBoth : IDisposable { }
        class ViaInterface : IBoth { public void Dispose() { } }
        class Constrained<T, U, V, W> where T : IDisposable where U : T where V : class, ICloneable where W : struct { }

        interface IOther { void Dispose(); }
        class ExplicitOwner : IDisposable, IOther
        {
            void IDisposable.Dispose() { }
            void IOther.Dispose() { }
        }
        class Unrelated { public void Dispose() { } }

        class Base : IDisposable
        {
            public virtual void Dispose() { }
            protected virtual void Dispose(bool disposing) { }
        }
        class Derived : Base
        {
            public override void Dispose() { }
            protected override void Dispose(bool disposing) { Dispose(true); }
        }
        class DerivedCaller : Base
        {
            void Run() { base.Dispose(true); }
        }

        class Caller : IDisposable
        {
            Caller other;
            public void Dispose() { Dispose(true); this.Dispose(true); other.Dispose(true); Dispose(); }
            void Dispose(bool disposing) { }
            void Check() { ((IDisposable)this).Dispose(); }
        }
        struct Boxed : IDisposable
        {
            public void Dispose() { ((IDisposable)this).Dispose(); }
        }
        class Holder { }
        class Wrapper
        {
            public static implicit operator Holder(Wrapper wrapper) => null;
            Holder Make() { Holder held = this; return held; }
        }

        class NoFinalizer { }
        class WithFinalizer { ~WithFinalizer() { } }
        class InheritsFinalizer : WithFinalizer { }
        class FinalizeWithParameter { void Finalize(int value) { } }
        class HiddenFinalize { public new void Finalize() { } }
        class FinalizeField { public int Finalize; }

        class Shapes
        {
            public void Dispose(bool flag) { }
            public static void Dispose(int flag) { }
            public void Dispose(int flag, int more) { }
            public int Dispose(string flag) => 0;
            public void Close(bool flag) { }
            public static void Dispose(long flag) { }
            public void Dispose(long flag, bool second) { }
        }
        """;

    private static (CSharpCompilation Compilation, SemanticModel Model, SyntaxNode Root) Compile()
    {
        var tree = CSharpSyntaxTree.ParseText(Source, cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create(
            "DisposalProbe",
            [tree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        return (compilation, compilation.GetSemanticModel(tree), tree.GetRoot(TestContext.Current.CancellationToken));
    }

    private static DisposalSymbols CreateSymbols(Compilation compilation)
    {
        return Assert.IsType<DisposalSymbols>(DisposalSymbols.Create(compilation));
    }

    private static INamedTypeSymbol Type(Compilation compilation, string name)
    {
        return Assert.IsType<INamedTypeSymbol>(compilation.GetTypeByMetadataName(name), exactMatch: false);
    }

    private static IInvocationOperation Invocation(
        SemanticModel model,
        SyntaxNode root,
        string typeName,
        string text)
    {
        var declaration = root.DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .Single(type => string.Equals(type.Identifier.ValueText, typeName, StringComparison.Ordinal));
        var node = declaration.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .First(call => string.Equals(call.ToString(), text, StringComparison.Ordinal));
        return Assert.IsType<IInvocationOperation>(
            model.GetOperation(node, TestContext.Current.CancellationToken), exactMatch: false);
    }

    private static IMethodSymbol Method(INamedTypeSymbol type, string name, int parameterCount, bool wantStatic = false)
    {
        return type.GetMembers(name)
            .OfType<IMethodSymbol>()
            .First(method => method.Parameters.Length == parameterCount && method.IsStatic == wantStatic);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Create_ReturnsNullWhenTheCompilationHasNoIDisposable()
    {
        var empty = CSharpCompilation.Create("Empty");

        Assert.Null(DisposalSymbols.Create(empty));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Create_ResolvesTheDisposeMethods()
    {
        var (compilation, _, _) = Compile();
        var symbols = CreateSymbols(compilation);

        Assert.Equal("Dispose", symbols.DisposeMethod?.Name);
        Assert.Equal("DisposeAsync", symbols.DisposeAsyncMethod?.Name);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsDisposable_MatchesTheContractItsImplementersAndConstrainedParameters()
    {
        var (compilation, _, _) = Compile();
        var symbols = CreateSymbols(compilation);
        var constrained = Type(compilation, "Constrained`4").TypeParameters;

        Assert.False(symbols.IsDisposable(null));
        Assert.True(symbols.IsDisposable(compilation.GetTypeByMetadataName("System.IDisposable")));
        Assert.True(symbols.IsDisposable(Type(compilation, "Resource")));
        Assert.True(symbols.IsDisposable(Type(compilation, "ViaInterface")));
        Assert.False(symbols.IsDisposable(Type(compilation, "Plain")));
        Assert.False(symbols.IsDisposable(Type(compilation, "AsyncOnly")));
        Assert.True(symbols.IsDisposable(constrained[0]));
        Assert.True(symbols.IsDisposable(constrained[1]));
        Assert.False(symbols.IsDisposable(constrained[2]));
        Assert.False(symbols.IsDisposable(constrained[3]));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void DeclaresAsyncDisposable_MatchesOnlyTypesThatImplementTheContract()
    {
        var (compilation, _, _) = Compile();
        var symbols = CreateSymbols(compilation);

        Assert.True(symbols.DeclaresAsyncDisposable(Type(compilation, "AsyncOnly")));
        Assert.False(symbols.DeclaresAsyncDisposable(Type(compilation, "Resource")));
        Assert.False(symbols.DeclaresAsyncDisposable(Type(compilation, "Plain")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsSuppressFinalize_MatchesOnlyTheGcMethod()
    {
        var (compilation, _, _) = Compile();
        var symbols = CreateSymbols(compilation);
        var gc = Type(compilation, "System.GC");

        Assert.True(symbols.IsSuppressFinalize(Method(gc, "SuppressFinalize", 1, wantStatic: true)));
        Assert.False(symbols.IsSuppressFinalize(Method(gc, "Collect", 0, wantStatic: true)));
        Assert.False(symbols.IsSuppressFinalize(Method(Type(compilation, "Resource"), "Dispose", 0)));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsValueTask_MatchesTheNonGenericAndGenericForms()
    {
        var (compilation, _, _) = Compile();
        var symbols = CreateSymbols(compilation);
        var integer = compilation.GetSpecialType(SpecialType.System_Int32);
        var valueTaskOfInt = Type(compilation, "System.Threading.Tasks.ValueTask`1").Construct(integer);
        var taskOfInt = Type(compilation, "System.Threading.Tasks.Task`1").Construct(integer);

        Assert.True(symbols.IsValueTask(Type(compilation, "System.Threading.Tasks.ValueTask")));
        Assert.True(symbols.IsValueTask(valueTaskOfInt));
        Assert.False(symbols.IsValueTask(taskOfInt));
        Assert.False(symbols.IsValueTask(integer));
        Assert.False(symbols.IsValueTask(null));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ImplementsDispose_RecognizesImplicitExplicitOverriddenAndContractMethods()
    {
        var (compilation, _, _) = Compile();
        var symbols = CreateSymbols(compilation);
        var contract = Assert.IsType<IMethodSymbol>(symbols.DisposeMethod, exactMatch: false);
        var resource = Type(compilation, "Resource");
        var owner = Type(compilation, "ExplicitOwner");
        var derived = Type(compilation, "Derived");
        var explicitMethods = owner.GetMembers().OfType<IMethodSymbol>()
            .Where(static method => method.ExplicitInterfaceImplementations.Length is 1)
            .ToDictionary(static method => method.ExplicitInterfaceImplementations[0].ContainingType.Name, StringComparer.Ordinal);

        Assert.True(symbols.ImplementsDispose(contract, resource));
        Assert.True(symbols.ImplementsDispose(Method(resource, "Dispose", 0), resource));
        Assert.True(symbols.ImplementsDispose(explicitMethods["IDisposable"], owner));
        Assert.False(symbols.ImplementsDispose(explicitMethods["IOther"], owner));
        Assert.True(symbols.ImplementsDispose(Method(derived, "Dispose", 0), derived));
        Assert.False(symbols.ImplementsDispose(Method(derived, "Dispose", 1), derived));
        var unrelated = Type(compilation, "Unrelated");
        Assert.False(symbols.ImplementsDispose(Method(unrelated, "Dispose", 0), unrelated));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsDisposeBool_RequiresAnInstanceVoidDisposeWithOneBoolean()
    {
        var (compilation, _, _) = Compile();
        var shapes = Type(compilation, "Shapes");

        Assert.True(DisposalSymbols.IsDisposeBool(Method(shapes, "Dispose", 1)));
        Assert.False(DisposalSymbols.IsDisposeBool(Method(shapes, "Dispose", 1, wantStatic: true)));
        Assert.False(DisposalSymbols.IsDisposeBool(Method(shapes, "Dispose", 2)));
        Assert.False(DisposalSymbols.IsDisposeBool(Method(shapes, "Close", 1)));
        var nonVoid = shapes.GetMembers("Dispose").OfType<IMethodSymbol>().First(static method => !method.ReturnsVoid);
        Assert.False(DisposalSymbols.IsDisposeBool(nonVoid));
        var integerParameter = shapes.GetMembers("Dispose").OfType<IMethodSymbol>()
            .First(static method => method.IsStatic && method.Parameters[0].Type.SpecialType is SpecialType.System_Int64);
        Assert.False(DisposalSymbols.IsDisposeBool(integerParameter));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void CallsOwnDisposeBool_RequiresAThisReceiverOnTheSameType()
    {
        var (compilation, model, root) = Compile();
        var caller = Type(compilation, "Caller");
        var derivedCaller = Type(compilation, "DerivedCaller");

        Assert.True(DisposalSymbols.CallsOwnDisposeBool(Invocation(model, root, "Caller", "Dispose(true)"), caller));
        Assert.True(DisposalSymbols.CallsOwnDisposeBool(Invocation(model, root, "Caller", "this.Dispose(true)"), caller));
        Assert.False(DisposalSymbols.CallsOwnDisposeBool(Invocation(model, root, "Caller", "other.Dispose(true)"), caller));
        Assert.False(DisposalSymbols.CallsOwnDisposeBool(Invocation(model, root, "Caller", "Dispose()"), caller));
        Assert.False(DisposalSymbols.CallsOwnDisposeBool(
            Invocation(model, root, "DerivedCaller", "base.Dispose(true)"),
            derivedCaller));
        Assert.True(DisposalSymbols.CallsOwnDisposeBool(
            Invocation(model, root, "Derived", "Dispose(true)"),
            Type(compilation, "Derived")));
        Assert.False(DisposalSymbols.CallsOwnDisposeBool(
            Invocation(model, root, "Derived", "Dispose(true)"),
            Type(compilation, "Base")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsThis_SeesThroughReferenceConversionsOnly()
    {
        var (_, model, root) = Compile();
        var referenceCast = Invocation(model, root, "Caller", "((IDisposable)this).Dispose()");
        var boxingCast = Invocation(model, root, "Boxed", "((IDisposable)this).Dispose()");
        var plainReceiver = Invocation(model, root, "Caller", "other.Dispose(true)");
        var wrapper = root.DescendantNodes().OfType<VariableDeclaratorSyntax>()
            .Single(static declarator => string.Equals(declarator.Identifier.ValueText, "held", StringComparison.Ordinal));
        var userConversion = Assert.IsType<IVariableDeclaratorOperation>(
            model.GetOperation(wrapper, TestContext.Current.CancellationToken), exactMatch: false).Initializer?.Value;

        Assert.False(DisposalSymbols.IsThis(null));
        Assert.True(DisposalSymbols.IsThis(referenceCast.Instance));
        Assert.False(DisposalSymbols.IsThis(boxingCast.Instance));
        Assert.False(DisposalSymbols.IsThis(plainReceiver.Instance));
        Assert.False(DisposalSymbols.IsThis(userConversion));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void HasFinalizerInChain_WalksBaseTypesAndIgnoresLookalikeMembers()
    {
        var (compilation, _, _) = Compile();

        Assert.True(DisposalSymbols.HasFinalizerInChain(Type(compilation, "WithFinalizer")));
        Assert.True(DisposalSymbols.HasFinalizerInChain(Type(compilation, "InheritsFinalizer")));
        Assert.False(DisposalSymbols.HasFinalizerInChain(Type(compilation, "NoFinalizer")));
        Assert.False(DisposalSymbols.HasFinalizerInChain(Type(compilation, "FinalizeWithParameter")));
        Assert.False(DisposalSymbols.HasFinalizerInChain(Type(compilation, "HiddenFinalize")));
        Assert.False(DisposalSymbols.HasFinalizerInChain(Type(compilation, "FinalizeField")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SuppressFinalizeAnalyzer_ReportsAnOverrideOfAnInheritedDispose()
    {
        return AnalyzerTestRunner.VerifyAsync<SuppressFinalizeOnSealedTypeAnalyzer>("""
            using System;
            public class Parent : IDisposable
            {
                public virtual void Dispose() { }
            }
            public sealed class Child : Parent
            {
                public override void Dispose() { {|E128391:GC.SuppressFinalize(this)|}; }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SuppressFinalizeAnalyzer_ReportsWhenOnlyAFinalizeLookalikeExists()
    {
        return AnalyzerTestRunner.VerifyAsync<SuppressFinalizeOnSealedTypeAnalyzer>("""
            using System;
            public sealed class Owner : IDisposable
            {
                public void Dispose() { {|E128391:GC.SuppressFinalize(this)|}; }

                private void Finalize(int value) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SuppressFinalizeAnalyzer_IgnoresADisposeThatDoesNotImplementTheInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<SuppressFinalizeOnSealedTypeAnalyzer>("""
            using System;
            public sealed class Owner
            {
                public void Dispose() { GC.SuppressFinalize(this); }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SuppressFinalizeAnalyzer_IgnoresAnExplicitImplementationOfAnotherInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<SuppressFinalizeOnSealedTypeAnalyzer>("""
            using System;
            public interface IOther { void Dispose(); }
            public sealed class Owner : IDisposable, IOther
            {
                public void Dispose() { }

                void IOther.Dispose() { GC.SuppressFinalize(this); }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_ReportsADisposeInsideALambda()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System;
            using System.IO;

            sealed class C
            {
                void M()
                {
                    Action run = () =>
                    {
                        var stream = new MemoryStream();
                        {|E128358:stream.Dispose()|};
                    };
                    run();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_ReportsADisposeInsideALocalFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                void M()
                {
                    void Local()
                    {
                        var stream = new MemoryStream();
                        {|E128358:stream.Dispose()|};
                    }

                    Local();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_ReportsADisposeInsideAnAccessor()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                int Size
                {
                    get
                    {
                        var stream = new MemoryStream();
                        {|E128358:stream.Dispose()|};
                        return 1;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_ReportsWhenTheLocalIsOnlyBorrowedBeforeTheDispose()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                static void Use(Stream stream) { }

                void M()
                {
                    var stream = new MemoryStream();
                    Use(stream);
                    ((Stream)stream).WriteByte(1);
                    {|E128358:stream.Dispose()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_IgnoresLocalsThatAreNotPlainDeclarationsWithInitializers()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                void Pattern(object value)
                {
                    if (value is MemoryStream stream)
                    {
                        stream.Dispose();
                    }
                }

                void Loop()
                {
                    for (var stream = new MemoryStream(); stream.Length < 0;)
                    {
                        stream.Dispose();
                    }
                }

                void UsingDeclaration()
                {
                    using var stream = new MemoryStream();
                    stream.Dispose();
                }

                void Uninitialized()
                {
                    MemoryStream stream;
                    stream = new MemoryStream();
                    stream.Dispose();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_IgnoresAReceiverThatIsNotAReferenceTypeLocal()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System;
            using System.IO;

            struct Slim : IDisposable
            {
                public void Dispose() { }
            }

            sealed class C
            {
                static MemoryStream Make() => new MemoryStream();

                void M()
                {
                    var slim = new Slim();
                    slim.Dispose();
                    Make().Dispose();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_IgnoresValuesThatDoNotComeFromACreation()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                static MemoryStream Make() => new MemoryStream();

                void SameBlock()
                {
                    var stream = Make();
                    stream.Dispose();
                }

                void NotAFileFactory()
                {
                    var handle = File.OpenHandle(string.Empty);
                    handle.Dispose();
                }

                void InFinally()
                {
                    var stream = Make();
                    try
                    {
                        stream.WriteByte(1);
                    }
                    finally
                    {
                        stream.Dispose();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_IgnoresADisposeThatIsNotTheOnlyStatementOfATryFinally()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System;
            using System.IO;

            sealed class C
            {
                void Conditional(bool flag)
                {
                    var stream = new MemoryStream();
                    if (flag)
                    {
                        stream.Dispose();
                    }
                }

                void WithCatch()
                {
                    var stream = new MemoryStream();
                    try
                    {
                        stream.WriteByte(1);
                    }
                    catch (InvalidOperationException)
                    {
                    }
                    finally
                    {
                        stream.Dispose();
                    }
                }

                void TwoStatements()
                {
                    var stream = new MemoryStream();
                    try
                    {
                        stream.WriteByte(1);
                    }
                    finally
                    {
                        stream.Flush();
                        stream.Dispose();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_IgnoresDispose_WhenTryIsNestedInAConditional()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                void NestedTry(bool flag)
                {
                    var stream = new MemoryStream();
                    if (flag)
                    {
                        try
                        {
                            stream.WriteByte(1);
                        }
                        finally
                        {
                            stream.Dispose();
                        }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_IgnoresAFinallyWhenTheLocalEscapesOrIsUsedAfterwards()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                void AliasedBeforeTry()
                {
                    var stream = new MemoryStream();
                    var alias = stream;
                    try
                    {
                        alias.WriteByte(1);
                    }
                    finally
                    {
                        stream.Dispose();
                    }
                }

                void UsedAfterTry()
                {
                    var stream = new MemoryStream();
                    try
                    {
                        stream.WriteByte(1);
                    }
                    finally
                    {
                        stream.Dispose();
                    }

                    stream.ReadByte();
                }

                void AliasedInsideTry()
                {
                    var stream = new MemoryStream();
                    try
                    {
                        var alias = stream;
                        alias.WriteByte(1);
                    }
                    finally
                    {
                        stream.Dispose();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PreferUsing_IgnoresALocalThatIsMutatedOrPassedByReference()
    {
        return AnalyzerTestRunner.VerifyAsync<PreferUsingAnalyzer>("""
            using System.IO;

            sealed class C
            {
                static void Reset(ref MemoryStream stream) { }

                void Assigned()
                {
                    var stream = new MemoryStream();
                    stream.Position = 0;
                    stream.Dispose();
                }

                void ByReference()
                {
                    var stream = new MemoryStream();
                    Reset(ref stream);
                    stream.Dispose();
                }
            }
            """);
    }
}
