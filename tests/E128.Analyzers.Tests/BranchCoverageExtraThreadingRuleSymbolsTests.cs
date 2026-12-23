using System.Linq;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraThreadingRuleSymbolsTests
{
    private static CSharpCompilation Compile(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "ThreadingSymbolsFixture",
            [tree],
            HostReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(
            compilation.GetDiagnostics(cancellationToken),
            static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
        return compilation;
    }

    private static INamedTypeSymbol Type(CSharpCompilation compilation, string metadataName)
    {
        return Assert.IsType<INamedTypeSymbol>(compilation.GetTypeByMetadataName(metadataName), exactMatch: false);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsAwaitable_ReturnsFalse_ForNullTypeParameterAndErrorTypes()
    {
        var compilation = Compile("""
                                  public class Box<T>
                                  {
                                      public T Value;
                                  }
                                  """);
        var typeParameter = Type(compilation, "Box`1").TypeParameters[0];
        Assert.False(ThreadingRuleSymbols.IsAwaitable(null));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(typeParameter));

        var errorTree = CSharpSyntaxTree.ParseText(
            "public class ErrorHolder { public MissingType Value; }",
            cancellationToken: TestContext.Current.CancellationToken);
        var errorCompilation = CSharpCompilation.Create(
            "ErrorFixture",
            [errorTree],
            HostReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var model = errorCompilation.GetSemanticModel(errorTree);
        var field = errorTree.GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<FieldDeclarationSyntax>()
            .Single();
        var fieldSymbol = Assert.IsType<IFieldSymbol>(
            model.GetDeclaredSymbol(field.Declaration.Variables[0], TestContext.Current.CancellationToken),
            exactMatch: false);
        Assert.Equal(TypeKind.Error, fieldSymbol.Type.TypeKind);
        Assert.False(ThreadingRuleSymbols.IsAwaitable(fieldSymbol.Type));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsAwaitable_RejectsInvalidGetAwaiterCandidates()
    {
        var compilation = Compile("""
                                  using System;
                                  using System.Runtime.CompilerServices;

                                  public class GoodAwaiter : INotifyCompletion
                                  {
                                      public bool IsCompleted => true;
                                      public void OnCompleted(Action continuation) { }
                                      public void GetResult() { }
                                  }

                                  public class ValidType { public GoodAwaiter GetAwaiter() => new(); }
                                  public class StaticType { public static GoodAwaiter GetAwaiter() => new(); }
                                  public class GenericType { public GoodAwaiter GetAwaiter<T>() => new(); }
                                  public class ParameterType { public GoodAwaiter GetAwaiter(int value) => new(); }
                                  public class NonPublicType { internal GoodAwaiter GetAwaiter() => new(); }
                                  """);

        Assert.True(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "ValidType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "StaticType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "GenericType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "ParameterType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "NonPublicType")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsAwaitable_RejectsMalformedAwaiterShapes()
    {
        var compilation = Compile("""
                                  using System;
                                  using System.Runtime.CompilerServices;

                                  public class NoNotifyAwaiter
                                  {
                                      public bool IsCompleted => true;
                                      public void GetResult() { }
                                  }

                                  public class IntCompletedAwaiter : INotifyCompletion
                                  {
                                      public int IsCompleted => 1;
                                      public void OnCompleted(Action continuation) { }
                                      public void GetResult() { }
                                  }

                                  public class NoGetterAwaiter : INotifyCompletion
                                  {
                                      public bool IsCompleted { set { } }
                                      public void OnCompleted(Action continuation) { }
                                      public void GetResult() { }
                                  }

                                  public class StaticResultAwaiter : INotifyCompletion
                                  {
                                      public bool IsCompleted => true;
                                      public void OnCompleted(Action continuation) { }
                                      public static void GetResult() { }
                                  }

                                  public class ParameterResultAwaiter : INotifyCompletion
                                  {
                                      public bool IsCompleted => true;
                                      public void OnCompleted(Action continuation) { }
                                      public void GetResult(int value) { }
                                  }

                                  public class NoNotifyType { public NoNotifyAwaiter GetAwaiter() => new(); }
                                  public class IntCompletedType { public IntCompletedAwaiter GetAwaiter() => new(); }
                                  public class NoGetterType { public NoGetterAwaiter GetAwaiter() => new(); }
                                  public class StaticResultType { public StaticResultAwaiter GetAwaiter() => new(); }
                                  public class ParameterResultType { public ParameterResultAwaiter GetAwaiter() => new(); }
                                  """);

        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "NoNotifyType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "IntCompletedType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "NoGetterType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "StaticResultType")));
        Assert.False(ThreadingRuleSymbols.IsAwaitable(Type(compilation, "ParameterResultType")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void ImplementsOrOverridesVisibleMember_HandlesOverrideAndInterfaceShapes()
    {
        var compilation = Compile("""
                                  using System;

                                  public class BaseVisible
                                  {
                                      public virtual void M() { }
                                      internal virtual void Hidden() { }
                                  }

                                  public class DerivedVisible : BaseVisible
                                  {
                                      public override void M() { }
                                      internal override void Hidden() { }
                                  }

                                  public interface IVisible { void Do(); }
                                  public class ImplVisible : IVisible { public void Do() { } }
                                  public class ImplExplicitVisible : IVisible { void IVisible.Do() { } }
                                  public class ImplExplicitWithOverload : IVisible
                                  {
                                      void IVisible.Do() { }
                                      public void Do(int value) { }
                                  }
                                  internal interface IHidden { void Do(); }
                                  internal class ImplHidden : IHidden { public void Do() { } }
                                  """);

        var baseVisible = Type(compilation, "BaseVisible");
        var derivedVisible = Type(compilation, "DerivedVisible");
        Assert.True(ThreadingRuleSymbols.IsExternallyVisible(Method(baseVisible, "M")));
        Assert.False(ThreadingRuleSymbols.IsExternallyVisible(Method(baseVisible, "Hidden")));
        Assert.False(ThreadingRuleSymbols.IsExternallyVisible(Method(derivedVisible, "Hidden")));
        Assert.True(ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(Method(derivedVisible, "M")));
        Assert.False(ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(Method(derivedVisible, "Hidden")));

        var visibleImplementation = Method(Type(compilation, "ImplVisible"), "Do");
        Assert.True(ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(visibleImplementation));

        var explicitVisible = ExplicitImplementation(Type(compilation, "ImplExplicitVisible"));
        Assert.True(ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(explicitVisible));

        var overloaded = Method(Type(compilation, "ImplExplicitWithOverload"), "Do", parameterCount: 1);
        Assert.False(ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(overloaded));

        var hiddenImplementation = Method(Type(compilation, "ImplHidden"), "Do");
        Assert.False(ThreadingRuleSymbols.ImplementsOrOverridesVisibleMember(hiddenImplementation));
    }

    private static IMethodSymbol Method(INamedTypeSymbol type, string name, int parameterCount = 0)
    {
        return Assert.Single(
            type.GetMembers(name).OfType<IMethodSymbol>(),
            method => method.Parameters.Length == parameterCount);
    }

    private static IMethodSymbol ExplicitImplementation(INamedTypeSymbol type)
    {
        return Assert.Single(
            type.GetMembers().OfType<IMethodSymbol>(),
            static method => method.MethodKind is MethodKind.ExplicitInterfaceImplementation);
    }
}
