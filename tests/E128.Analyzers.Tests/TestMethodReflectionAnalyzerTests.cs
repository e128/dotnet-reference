using System.Threading.Tasks;
using E128.Analyzers.Maintainability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TestMethodReflectionAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_BindingFlags_FiresE128090()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var flags = {|E128090:BindingFlags|}.NonPublic;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_BareBindingFlagsType_FiresE128090()
    {
        // The type name reaches no member access, so the identifier action must report it.
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var type = typeof({|E128090:BindingFlags|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TheoryMethod_GetMethod_FiresE128090()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class TheoryAttribute : Attribute { }
                           class C
                           {
                               [Theory]
                               public void TestMethod()
                               {
                                   var m = {|E128090:typeof(string).GetMethod("ToString", BindingFlags.NonPublic)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonTestMethod_GetMethod_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           class C
                           {
                               public void Helper()
                               {
                                   var m = typeof(string).GetMethod("ToString");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_GetProperty_FiresE128090()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var p = {|E128090:typeof(string).GetProperty("Length", BindingFlags.NonPublic)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_GetField_FiresE128090()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var f = {|E128090:typeof(string).GetField("Empty", BindingFlags.NonPublic)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_AliasedBindingFlags_FiresE128090()
    {
        // The receiver text carries no "BindingFlags", so only the resolved symbol can match.
        // The report covers the receiver, as it does for a non-aliased receiver.
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using BF = System.Reflection.BindingFlags;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var flags = {|E128090:BF|}.Public;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_PublicOnlyReflection_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var m = typeof(string).GetMethod("ToString", BindingFlags.Public);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_TypeBuilderDerivedReceiver_FiresE128090()
    {
        // TypeBuilder derives from System.Type, so its reflection-shaped member counts too.
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           using System.Reflection.Emit;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var m = {|E128090:typeof(TypeBuilder).GetMethod("DefineType", BindingFlags.NonPublic)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_UserTypeNamedBindingFlags_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           class FactAttribute : Attribute { }
                           class BindingFlags
                           {
                               public const int NonPublic = 1;
                           }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var flags = BindingFlags.NonPublic;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FactMethod_GetFieldOnNonTypeReceiver_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           class FactAttribute : Attribute { }
                           class FieldReader
                           {
                               public string GetField() => string.Empty;
                           }
                           class C
                           {
                               [Fact]
                               public void TestMethod()
                               {
                                   var reader = new FieldReader();
                                   _ = reader.GetField();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SetupCode_BindingFlags_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<TestMethodReflectionAnalyzer>("""
                           using System;
                           using System.Reflection;
                           class FactAttribute : Attribute { }
                           class C
                           {
                               public C()
                               {
                                   var flags = BindingFlags.NonPublic;
                               }

                               [Fact]
                               public void TestMethod()
                               {
                               }
                           }
                           """);
    }
}
