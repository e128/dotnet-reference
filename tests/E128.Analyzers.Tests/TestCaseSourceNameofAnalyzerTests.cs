using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TestCaseSourceNameofAnalyzerTests
{
    private const string NUnitPreamble = """
        using System;
        using NUnit.Framework;

        namespace NUnit.Framework
        {
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class TestCaseSourceAttribute : Attribute
            {
                public TestCaseSourceAttribute(string sourceName)
                {
                }

                public TestCaseSourceAttribute(Type sourceType, string sourceName)
                {
                }
            }

            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class ValueSourceAttribute : Attribute
            {
                public ValueSourceAttribute(string sourceName)
                {
                }

                public ValueSourceAttribute(Type sourceType, string sourceName)
                {
                }
            }

            [AttributeUsage(AttributeTargets.All)]
            public sealed class TestAttribute : Attribute
            {
            }
        }

        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_TestCaseSourceStringLiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<TestCaseSourceNameofAnalyzer>(NUnitPreamble + """
                           class Tests
                           {
                               static int[] Cases = { 1, 2 };

                               [TestCaseSource({|E128375:"Cases"|})]
                               public void Works(int value)
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ValueSourceStringLiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<TestCaseSourceNameofAnalyzer>(NUnitPreamble + """
                           class Tests
                           {
                               static int[] Values = { 1, 2 };

                               [Test]
                               public void Works([ValueSource({|E128375:"Values"|})] int value)
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_NameofExpression()
    {
        return AnalyzerTestRunner.VerifyAsync<TestCaseSourceNameofAnalyzer>(NUnitPreamble + """
                           class Tests
                           {
                               static int[] Cases = { 1, 2 };

                               [TestCaseSource(nameof(Cases))]
                               public void Works(int value)
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ConstantExpressionIsNotALiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<TestCaseSourceNameofAnalyzer>(NUnitPreamble + """
                           class Tests
                           {
                               const string Name = "Cases";

                               static int[] Cases = { 1, 2 };

                               [TestCaseSource(Name)]
                               public void Works(int value)
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_SourceOnAnotherType()
    {
        return AnalyzerTestRunner.VerifyAsync<TestCaseSourceNameofAnalyzer>(NUnitPreamble + """
                           class Data
                           {
                               public static int[] Cases = { 1, 2 };
                           }

                           class Tests
                           {
                               [TestCaseSource(typeof(Data), "Cases")]
                               public void Works(int value)
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_UnrelatedAttributeWithSameName()
    {
        return AnalyzerTestRunner.VerifyAsync<TestCaseSourceNameofAnalyzer>(NUnitPreamble + """
                           namespace Other
                           {
                               [AttributeUsage(AttributeTargets.All)]
                               public sealed class TestCaseSourceAttribute : Attribute
                               {
                                   public TestCaseSourceAttribute(string name)
                                   {
                                   }
                               }

                               class Tests
                               {
                                   [TestCaseSource("Cases")]
                                   public void Works(int value)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenNoNUnitSourceAttributeExists()
    {
        return AnalyzerTestRunner.VerifyAsync<TestCaseSourceNameofAnalyzer>("""
                           using System;
                           class TestCaseSourceAttribute : Attribute
                           {
                               public TestCaseSourceAttribute(string name)
                               {
                               }
                           }

                           class Tests
                           {
                               [TestCaseSource("Cases")]
                               public void Works(int value)
                               {
                               }
                           }
                           """);
    }
}
