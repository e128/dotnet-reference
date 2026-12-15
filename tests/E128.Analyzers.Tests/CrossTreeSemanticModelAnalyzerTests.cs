using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CrossTreeSemanticModelAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<CrossTreeSemanticModelAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenForeachReferenceFeedsTheModel()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class C
                           {
                               static bool IsTrue(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if ({|E128269:reference.GetSyntax(token)|} is VariableDeclaratorSyntax { Initializer.Value: { } value }
                                           && model.GetConstantValue(value, token).Value is true)
                                       {
                                           return true;
                                       }
                                   }

                                   return false;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAContextParameterExposesTheModel()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Run(SyntaxNodeAnalysisContext context, IFieldSymbol field)
                               {
                                   foreach (var reference in field.DeclaringSyntaxReferences)
                                   {
                                       _ = context.SemanticModel.GetDeclaredSymbol({|E128269:reference.GetSyntax(context.CancellationToken)|});
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALambdaParameterExposesTheModel()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Register(Action<Action<SyntaxNodeAnalysisContext>> register, ISymbol symbol)
                               {
                                   register(context =>
                                   {
                                       foreach (var reference in symbol.DeclaringSyntaxReferences)
                                       {
                                           _ = context.SemanticModel.GetDeclaredSymbol({|E128269:reference.GetSyntax(context.CancellationToken)|});
                                       }
                                   });
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReferenceComesFromAnIndex()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static SyntaxNode? Read(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   var node = {|E128269:symbol.DeclaringSyntaxReferences[0].GetSyntax(token)|};
                                   return model.GetDeclaredSymbol(node) is null ? null : node;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReferenceComesFromFirstOrDefault()
    {
        return VerifyAsync("""
                           using System.Linq;
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static SyntaxNode? Read(IFieldSymbol field, SemanticModel model, CancellationToken token)
                               {
                                   var node = field.DeclaringSyntaxReferences.FirstOrDefault()?{|E128269:.GetSyntax(token)|};
                                   return node is null || model.GetDeclaredSymbol(node) is null ? null : node;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReferenceComesFromFirst()
    {
        return VerifyAsync("""
                           using System.Linq;
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool Read(INamedTypeSymbol type, SemanticModel model, CancellationToken token)
                               {
                                   return model.GetDeclaredSymbol({|E128269:type.DeclaringSyntaxReferences.First().GetSyntax(token)|}) is null;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnceWhenTheLoopCallsGetSyntaxTwice()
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
                                       _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                                       _ = model.GetSymbolInfo(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopComparesTheTrees()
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
                                       if (reference.SyntaxTree != model.SyntaxTree)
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
    public Task Silent_WhenAnotherMethodOfTheTypeReadsSyntaxTree()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsLocal(ISymbol symbol, SemanticModel model)
                               {
                                   return symbol.Locations[0].SourceTree == model.SyntaxTree;
                               }

                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTypeReadsAnUnrelatedNodeTree()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Run(SyntaxNodeAnalysisContext context, IFieldSymbol field)
                               {
                                   _ = context.Options.AnalyzerConfigOptionsProvider.GetOptions(context.Node.SyntaxTree);
                                   foreach (var reference in field.DeclaringSyntaxReferences)
                                   {
                                       _ = context.SemanticModel.GetDeclaredSymbol({|E128269:reference.GetSyntax(context.CancellationToken)|});
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTreeIsReadButNeverCompared()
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
                                       var tree = reference.SyntaxTree;
                                       _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDeclaringNodeIsOnlyPatternChecked()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class C
                           {
                               static bool HasBody(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if (reference.GetSyntax(token) is PropertyDeclarationSyntax { AccessorList: null })
                                       {
                                           return model.Compilation is not null;
                                       }
                                   }

                                   return false;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeReadsTheTreeOfTheDeclaringNode()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static bool IsLocal(SyntaxReference reference, SemanticModel model, CancellationToken token)
                               {
                                   return reference.GetSyntax(token).SyntaxTree == model.SyntaxTree;
                               }

                               static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSymbolIsALocal()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(ILocalSymbol local, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in local.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSymbolIsAParameter()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(IParameterSymbol parameter, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in parameter.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSymbolIsARangeVariable()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(IRangeVariableSymbol range, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in range.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoModelIsInScope()
    {
        return VerifyAsync("""
                           using System.Linq;
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static SyntaxNode? Body(IMethodSymbol method, CancellationToken token)
                               {
                                   return method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(token);
                               }

                               static void Loop(ISymbol symbol, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       _ = reference.GetSyntax(token);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReferenceDoesNotComeFromDeclaringSyntaxReferences()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(SyntaxReference reference, SemanticModel model, CancellationToken token)
                               {
                                   _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCollectionIsNotTheSymbolProperty()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class Holder
                           {
                               internal List<SyntaxReference> DeclaringSyntaxReferences { get; } = [];
                           }

                           class C
                           {
                               static void Run(Holder holder, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in holder.DeclaringSyntaxReferences)
                                   {
                                       _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                                   }
                               }
                           }
                           """);
    }


    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheModelParameterIsNeverUsed()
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
                                       _ = reference.GetSyntax(token).GetLocation();
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAReferenceLocationFeedsReportDiagnostic()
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
                                       context.ReportDiagnostic(Diagnostic.Create(
                                           new DiagnosticDescriptor("X", "t", "m", "c", DiagnosticSeverity.Warning, true),
                                           {|E128269:reference.GetSyntax(context.CancellationToken)|}.GetLocation()));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAReferenceLocationFeedsDiagnosticCreate()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static Diagnostic? Report(ISymbol symbol, DiagnosticDescriptor rule, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       return Diagnostic.Create(rule, {|E128269:reference.GetSyntax(token)|}.GetLocation());
                                   }

                                   return null;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_Once_WhenTheModelIsReadAndTheLocationFeedsDiagnosticCreate()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.Diagnostics;

                           class C
                           {
                               static void Run(SyntaxNodeAnalysisContext context, ISymbol symbol)
                               {
                                   var model = context.SemanticModel;
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       context.ReportDiagnostic(Diagnostic.Create(
                                           new DiagnosticDescriptor("X", "t", "m", "c", DiagnosticSeverity.Warning, true),
                                           {|E128269:reference.GetSyntax(context.CancellationToken)|}.GetLocation()));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenContainsSyntaxTreeGuardsAModelSymbolRead()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static void Run(Compilation compilation, ISymbol symbol, SemanticModel model, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if (!compilation.ContainsSyntaxTree(reference.SyntaxTree))
                                       {
                                           continue;
                                       }

                                       model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDiagnosticCreateChecksContainsSyntaxTree()
    {
        return VerifyAsync("""
                           using System.Threading;
                           using Microsoft.CodeAnalysis;

                           class C
                           {
                               static Diagnostic? Report(Compilation compilation, ISymbol symbol, DiagnosticDescriptor rule, CancellationToken token)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       if (!compilation.ContainsSyntaxTree(reference.SyntaxTree))
                                       {
                                           continue;
                                       }

                                       return Diagnostic.Create(rule, reference.GetSyntax(token).GetLocation());
                                   }

                                   return null;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationHasNoRoslynReference()
    {
        return AnalyzerTestRunner.VerifyAsync<CrossTreeSemanticModelAnalyzer>("""
                           using System.Collections.Generic;

                           class SyntaxReference
                           {
                               internal object GetSyntax() => new object();
                           }

                           class Symbol
                           {
                               internal List<SyntaxReference> DeclaringSyntaxReferences { get; } = [];
                           }

                           class Model
                           {
                               internal void Use(object node) { }
                           }

                           class C
                           {
                               static void Run(Symbol symbol, Model model)
                               {
                                   foreach (var reference in symbol.DeclaringSyntaxReferences)
                                   {
                                       model.Use(reference.GetSyntax());
                                   }
                               }
                           }
                           """);
    }
}
