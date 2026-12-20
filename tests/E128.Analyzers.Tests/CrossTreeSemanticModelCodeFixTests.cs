using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CrossTreeSemanticModelCodeFixTests
{
    private const string Usings = "using System.Threading;\nusing Microsoft.CodeAnalysis;\n\n";

    private static readonly CodeFixTestOptions Options = new() { AdditionalReferences = RoslynApiReferences.All };

    private static Task FixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<CrossTreeSemanticModelAnalyzer, CrossTreeSemanticModelCodeFixProvider>(
            source,
            fixedCode,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Foreach_GetsAGuardWithTheModelParameter()
    {
        return FixAsync(
            """
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    foreach (var reference in symbol.DeclaringSyntaxReferences)
                    {
                        _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                    }
                }
            }
            """,
            """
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
    public Task Foreach_GetsAGuardWithTheContextModel()
    {
        return FixAsync(
            """
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.Diagnostics;

            class C
            {
                static void Run(SyntaxNodeAnalysisContext context, IFieldSymbol field)
                {
                    foreach (var reference in field.DeclaringSyntaxReferences)
                    {
                        var node = {|E128269:reference.GetSyntax(context.CancellationToken)|};
                        _ = context.SemanticModel.GetDeclaredSymbol(node);
                    }
                }
            }
            """,
            """
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.Diagnostics;

            class C
            {
                static void Run(SyntaxNodeAnalysisContext context, IFieldSymbol field)
                {
                    foreach (var reference in field.DeclaringSyntaxReferences)
                    {
                        if (reference.SyntaxTree != context.SemanticModel.SyntaxTree)
                        {
                            continue;
                        }

                        var node = reference.GetSyntax(context.CancellationToken);
                        _ = context.SemanticModel.GetDeclaredSymbol(node);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Foreach_WithAShadowedLambdaModelParameter_GetsAGuard()
    {
        return FixAsync(
            """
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
            """,
            """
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
                            if (reference.SyntaxTree != model.SyntaxTree)
                            {
                                continue;
                            }

                            _ = model.GetDeclaredSymbol(reference.GetSyntax(token));
                        }
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Foreach_WithASingleStatementBody_GetsABlock()
    {
        return FixAsync(
            """
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    foreach (var reference in symbol.DeclaringSyntaxReferences)
                        _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                }
            }
            """,
            """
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
    public Task Foreach_WithTwoCallsInOneLoop_GetsOneGuard()
    {
        return FixAsync(
            """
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
            """,
            """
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
                        _ = model.GetSymbolInfo(reference.GetSyntax(token));
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FixAll_GuardsEveryLoopInTheDocument()
    {
        return FixAsync(
            Usings + """
            class First
            {
                static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    foreach (var reference in symbol.DeclaringSyntaxReferences)
                    {
                        _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                    }
                }
            }

            class Second
            {
                static void Run(IFieldSymbol field, SemanticModel model, CancellationToken token)
                {
                    foreach (var reference in field.DeclaringSyntaxReferences)
                    {
                        _ = model.GetSymbolInfo({|E128269:reference.GetSyntax(token)|});
                    }
                }
            }
            """,
            Usings + """
            class First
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

            class Second
            {
                static void Run(IFieldSymbol field, SemanticModel model, CancellationToken token)
                {
                    foreach (var reference in field.DeclaringSyntaxReferences)
                    {
                        if (reference.SyntaxTree != model.SyntaxTree)
                        {
                            continue;
                        }

                        _ = model.GetSymbolInfo(reference.GetSyntax(token));
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Foreach_WithAnEscapedKeywordVariable_GetsAGuard()
    {
        return FixAsync(
            """
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    foreach (var @ref in symbol.DeclaringSyntaxReferences)
                    {
                        _ = model.GetDeclaredSymbol({|E128269:@ref.GetSyntax(token)|});
                    }
                }
            }
            """,
            """
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    foreach (var @ref in symbol.DeclaringSyntaxReferences)
                    {
                        if (@ref.SyntaxTree != model.SyntaxTree)
                        {
                            continue;
                        }

                        _ = model.GetDeclaredSymbol(@ref.GetSyntax(token));
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Foreach_WithTheModelInsideALambda_GetsNoFix()
    {
        return CodeFixTestRunner.NoFixAsync<CrossTreeSemanticModelAnalyzer, CrossTreeSemanticModelCodeFixProvider>(
            """
            using System;
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.Diagnostics;

            class C
            {
                static void Run(ISymbol symbol, Action<Action<SyntaxNodeAnalysisContext>> register)
                {
                    foreach (var reference in symbol.DeclaringSyntaxReferences)
                    {
                        register(ctx => _ = ctx.SemanticModel.GetDeclaredSymbol({|E128269:reference.GetSyntax(ctx.CancellationToken)|}));
                    }
                }
            }
            """,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Foreach_WhoseVariableHasAnotherUse_GetsNoFix()
    {
        return CodeFixTestRunner.NoFixAsync<CrossTreeSemanticModelAnalyzer, CrossTreeSemanticModelCodeFixProvider>(
            """
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static int Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    var total = 0;
                    foreach (var reference in symbol.DeclaringSyntaxReferences)
                    {
                        total += reference.Span.Length;
                        _ = model.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                    }

                    return total;
                }
            }
            """,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Foreach_WithTwoModelsInScope_GetsNoFix()
    {
        return CodeFixTestRunner.NoFixAsync<CrossTreeSemanticModelAnalyzer, CrossTreeSemanticModelCodeFixProvider>(
            """
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static void Run(ISymbol symbol, SemanticModel first, SemanticModel second, CancellationToken token)
                {
                    foreach (var reference in symbol.DeclaringSyntaxReferences)
                    {
                        _ = first.GetDeclaredSymbol({|E128269:reference.GetSyntax(token)|});
                        _ = second.GetDeclaredSymbol(reference.GetSyntax(token));
                    }
                }
            }
            """,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Index_GetsNoFix()
    {
        return CodeFixTestRunner.NoFixAsync<CrossTreeSemanticModelAnalyzer, CrossTreeSemanticModelCodeFixProvider>(
            """
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    _ = model.GetDeclaredSymbol({|E128269:symbol.DeclaringSyntaxReferences[0].GetSyntax(token)|});
                }
            }
            """,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FirstOrDefault_GetsNoFix()
    {
        return CodeFixTestRunner.NoFixAsync<CrossTreeSemanticModelAnalyzer, CrossTreeSemanticModelCodeFixProvider>(
            """
            using System.Linq;
            using System.Threading;
            using Microsoft.CodeAnalysis;

            class C
            {
                static void Run(ISymbol symbol, SemanticModel model, CancellationToken token)
                {
                    var node = symbol.DeclaringSyntaxReferences.FirstOrDefault()?{|E128269:.GetSyntax(token)|};
                    _ = node is null ? null : model.GetDeclaredSymbol(node);
                }
            }
            """,
            Options);
    }
}
