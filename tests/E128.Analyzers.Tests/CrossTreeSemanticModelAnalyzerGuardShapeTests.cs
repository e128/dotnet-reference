using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CrossTreeSemanticModelAnalyzerGuardShapeTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CrossTreeSemanticModelAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnotherTypeDeclaresGetSyntax()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class Holder
                           {
                               internal SyntaxNode? GetSyntax(CancellationToken token) => null;
                           }

                           class C
                           {
                               static void Run(ISymbol symbol, Holder holder, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(holder.GetSyntax(token)!);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverIsNotTheLoopVariable()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(ISymbol symbol, SyntaxReference other, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(other.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAConditionalAccessCallsAnotherMember()
    {
        return VerifyAsync("""
                           using System.Linq;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static int Run(ISymbol symbol)
                               {
                                   return symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetHashCode() ?? 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLoopVariableIsAlsoPassedToAHelper()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Use(SyntaxReference reference)
                               {
                               }

                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       Use(reference);
                                       _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAContextIsPassedToAHelper()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Helper(SyntaxNodeAnalysisContext context)
                               {
                               }

                               static void Consume(SyntaxNode node)
                               {
                               }

                               static void Run(SyntaxNodeAnalysisContext context, ISymbol symbol)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       Helper(context);
                                       Consume({|E128269:reference.GetSyntax(context.CancellationToken)|});
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAContextOnlyProvidesTheCancellationToken()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Run(SyntaxNodeAnalysisContext context, ISymbol symbol)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       _ = reference.GetSyntax(context.CancellationToken).GetLocation();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheParameterModelPropertyIsNotPublicInstance()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class InternalHolder
                           {
                               internal InternalHolder(SemanticModel model)
                               {
                                   SemanticModel = model;
                               }

                               internal SemanticModel SemanticModel { get; }
                           }

                           class StaticHolder
                           {
                               public static SemanticModel SemanticModel { get; set; } = null!;
                           }

                           class C
                           {
                               static void Consume(object value, SyntaxNode node)
                               {
                               }

                               static void Internal(InternalHolder holder, ISymbol symbol, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       _ = holder.SemanticModel.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }

                               static void Static(StaticHolder holder, ISymbol symbol, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       Consume(holder, reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTreeIsComparedThroughEquals()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if (reference.SyntaxTree.Equals(model.SyntaxTree))
                                       {
                                           _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTreeIsComparedThroughReferenceEquals()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if (object.ReferenceEquals(reference.SyntaxTree, model.SyntaxTree))
                                       {
                                           _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheModelIsResolvedForTheReferenceTree()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(Compilation compilation, ISymbol symbol, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       var model = compilation.GetSemanticModel(reference.SyntaxTree);
                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTreeIsReadThroughAConditionalAccess()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if (reference?.SyntaxTree != model.SyntaxTree)
                                       {
                                           continue;
                                       }

                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTreeComparisonIsParenthesized()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if ((reference.SyntaxTree) == model.SyntaxTree)
                                       {
                                           _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                       }
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTreeOnlyFeedsUnrelatedMembersAndCalls()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Log(SyntaxTree tree)
                               {
                               }

                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       Log(reference.SyntaxTree);
                                       _ = reference.SyntaxTree.FilePath.Length;
                                       _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_Once_WhenANestedLambdaShadowsTheModelParameter()
    {
        return VerifyAsync("""
                           using System;
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Invoke(Action<SemanticModel> action)
                               {
                               }

                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   Invoke(model =>
                                   {
                                       foreach (var reference in symbol.DeclaringSyntaxReferences)
                                       {
                                           _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                                       }
                                   });
                               }
                           }
                           """);
    }
}
