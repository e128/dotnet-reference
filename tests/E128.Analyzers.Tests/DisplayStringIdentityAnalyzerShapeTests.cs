using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisplayStringIdentityAnalyzerShapeTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DisplayStringIdentityAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReceiverIsNullConditional()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol? type)
                               {
                                   return type?{|E128376:.ToDisplayString()|} == "System.String";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheDisplayStringIsParenthesized()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol type)
                               {
                                   return ({|E128376:type.ToDisplayString()|}) == "System.String";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStringEqualsIsCalledOnTheLiteral()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol type)
                               {
                                   return "System.String".Equals({|E128376:type.ToDisplayString()|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInstanceEqualsReceivesALiteral()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsString(ITypeSymbol type)
                               {
                                   return {|E128376:type.ToDisplayString()|}.Equals("System.String");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInstanceEqualsReceivesAVariable()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool Same(ITypeSymbol type, string other)
                               {
                                   return type.ToDisplayString().Equals(other);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStaticEqualsComparesTwoVariables()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool Same(ITypeSymbol type, string? other)
                               {
                                   return string.Equals(type.ToDisplayString(), other);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStringIsConcatenated()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static string Tag(ITypeSymbol type)
                               {
                                   return type.ToDisplayString() + "!";
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnExtensionMethodReceivesTheString()
    {
        return VerifyAsync("""
                           using System.Linq;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool HasText(ITypeSymbol type)
                               {
                                   return type.ToDisplayString().Any();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherStringMethodReceivesTheString()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static string Shout(ITypeSymbol type)
                               {
                                   return type.ToDisplayString().ToUpperInvariant();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDisplayStringIsOnlyTheConditionalReceiver()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static int? Length(ITypeSymbol type)
                               {
                                   return type.ToDisplayString()?.Length;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAFieldInitializerStoresTheString()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               private static readonly string Name = Make().ToDisplayString();

                               private static ITypeSymbol Make() => null!;

                               static bool IsString(string value)
                               {
                                   return value == Name;
                               }
                           }
                           """);
    }
}
