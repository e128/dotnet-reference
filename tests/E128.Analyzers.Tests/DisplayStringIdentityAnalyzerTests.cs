using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisplayStringIdentityAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DisplayStringIdentityAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_EqualityAgainstLiteral()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol type)
                               {
                                   return {|E128376:type.ToDisplayString()|} == "System.String";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InequalityAgainstLiteralOnNamedType()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsNotString(INamedTypeSymbol type)
                               {
                                   return "System.String" != {|E128376:type.ToDisplayString()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_StringEqualsWithLiteral()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol type)
                               {
                                   return string.Equals({|E128376:type.ToDisplayString()|}, "System.String", StringComparison.Ordinal);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_HashSetContains()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static readonly HashSet<string> Known = new HashSet<string>();

                               static bool IsKnown(ITypeSymbol type)
                               {
                                   return Known.Contains({|E128376:type.ToDisplayString()|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_SwitchOnDisplayString()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol type)
                               {
                                   switch ({|E128376:type.ToDisplayString()|})
                                   {
                                       case "System.String":
                                           return true;
                                       default:
                                           return false;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_StartsWith()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsSystemType(ITypeSymbol type)
                               {
                                   return {|E128376:type.ToDisplayString()|}.StartsWith("System.");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LocalThatReachesAComparison()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol type)
                               {
                                   var name = {|E128376:type.ToDisplayString()|};
                                   return name == "System.String";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_NamespaceSymbolReceiver()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsSystem(INamespaceSymbol ns)
                               {
                                   return ns.ToDisplayString() == "System";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_MessageFormatting()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static string Describe(ITypeSymbol type)
                               {
                                   return $"Unexpected type {type.ToDisplayString()}";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ResultPassedToMethodThatDoesNotCompare()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Log(string message)
                               {
                               }

                               static void Run(ITypeSymbol type)
                               {
                                   Log(type.ToDisplayString());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ComparisonBetweenTwoDisplayStrings()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool Same(ITypeSymbol left, ITypeSymbol right)
                               {
                                   return left.ToDisplayString() == right.ToDisplayString();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_LocalUsedOnlyInFormatting()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static string Describe(ITypeSymbol type)
                               {
                                   var name = type.ToDisplayString();
                                   return $"Type {name}";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenCompilationDoesNotReferenceRoslyn()
    {
        return AnalyzerTestRunner.VerifyAsync<DisplayStringIdentityAnalyzer>("""
                           class C
                           {
                               static bool IsString(object value)
                               {
                                   return value.ToString() == "System.String";
                               }
                           }
                           """);
    }
}
