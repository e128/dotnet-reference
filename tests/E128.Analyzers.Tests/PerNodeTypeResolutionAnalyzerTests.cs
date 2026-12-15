using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PerNodeTypeResolutionAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<PerNodeTypeResolutionAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LookupInMethodWithSyntaxNodeContext()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Analyze(SyntaxNodeAnalysisContext context)
                               {
                                   var target = {|E128377:context.Compilation.GetTypeByMetadataName("System.String")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LookupInLambdaRegisteredAsNodeAction()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Start(CompilationStartAnalysisContext start)
                               {
                                   start.RegisterSyntaxNodeAction(
                                       nodeContext =>
                                       {
                                           var target = {|E128377:nodeContext.Compilation.GetTypeByMetadataName("System.String")|};
                                       },
                                       SyntaxKind.InvocationExpression);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_PluralLookupInMethodWithSymbolContext()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Analyze(SymbolAnalysisContext context)
                               {
                                   var targets = {|E128377:context.Compilation.GetTypesByMetadataName("System.String")|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LookupInLocalFunctionWithOperationContext()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Register()
                               {
                                   void Analyze(OperationAnalysisContext context)
                                   {
                                       var target = {|E128377:context.Compilation.GetTypeByMetadataName("System.String")|};
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallToHelperThatResolves()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static INamedTypeSymbol Resolve(Compilation compilation)
                               {
                                   return compilation.GetTypeByMetadataName("System.String");
                               }

                               static void Analyze(OperationAnalysisContext context)
                               {
                                   var target = {|E128377:Resolve(context.Compilation)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_LookupInCompilationStartMethod()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Start(CompilationStartAnalysisContext context)
                               {
                                   var target = context.Compilation.GetTypeByMetadataName("System.String");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_LookupInCompilationEndMethod()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void End(CompilationAnalysisContext context)
                               {
                                   var target = context.Compilation.GetTypeByMetadataName("System.String");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_LookupCapturedBeforeRegistration()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Start(CompilationStartAnalysisContext start)
                               {
                                   var target = start.Compilation.GetTypeByMetadataName("System.String");
                                   start.RegisterSyntaxNodeAction(
                                       nodeContext => Check(nodeContext, target),
                                       SyntaxKind.InvocationExpression);
                               }

                               static void Check(SyntaxNodeAnalysisContext context, INamedTypeSymbol target)
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_LookupInPlainHelper()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static INamedTypeSymbol Resolve(Compilation compilation)
                               {
                                   return compilation.GetTypeByMetadataName("System.String");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_LookupOnUnrelatedType()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class Finder
                           {
                               public object GetTypeByMetadataName(string name)
                               {
                                   return null;
                               }
                           }

                           class C
                           {
                               static void Analyze(SyntaxNodeAnalysisContext context, Finder finder)
                               {
                                   var target = finder.GetTypeByMetadataName("System.String");
                               }
                           }
                           """);
    }
}
