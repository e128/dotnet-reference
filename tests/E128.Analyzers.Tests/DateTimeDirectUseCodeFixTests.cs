using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DateTimeDirectUseCodeFixTests
{
    private static readonly DiagnosticDescriptor Descriptor = new(
        "E128003",
        "Use TimeProvider instead of DateTime/DateTimeOffset direct access",
        "message",
        "E128-Design",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<DateTimeDirectUseAnalyzer, DateTimeDirectUseCodeFixProvider>(source, fixedCode);
    }

    private static async Task<int> CountOfferedActionsAsync(string source, Func<SyntaxNode, Location> selectLocation)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        using var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("TestProject", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(references);
        var document = project.AddDocument("Test.cs", SourceText.From(source));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        Assert.NotNull(root);
        var diagnostic = Diagnostic.Create(Descriptor, selectLocation(root));

        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken);
        await new DateTimeDirectUseCodeFixProvider().RegisterCodeFixesAsync(context);

        return actions.Count;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesDateTimeUtcNow_WithTimeProviderSystem()
    {
        const string source = """
                              using System;
                              class C
                              {
                                  void M()
                                  {
                                      var x = {|E128003:DateTime.UtcNow|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System;
                                 class C
                                 {
                                     void M()
                                     {
                                         var x = TimeProvider.System.GetUtcNow().UtcDateTime;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesDateTimeNow_WithTimeProviderSystemGetLocalNow()
    {
        const string source = """
                              using System;
                              class C
                              {
                                  void M()
                                  {
                                      var x = {|E128003:DateTime.Now|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System;
                                 class C
                                 {
                                     void M()
                                     {
                                         var x = TimeProvider.System.GetLocalNow().LocalDateTime;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesDateTimeToday_WithTimeProviderSystemGetLocalNowDate()
    {
        const string source = """
                              using System;
                              class C
                              {
                                  void M()
                                  {
                                      var x = {|E128003:DateTime.Today|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System;
                                 class C
                                 {
                                     void M()
                                     {
                                         var x = TimeProvider.System.GetLocalNow().LocalDateTime.Date;
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesDateTimeOffsetNow_WithTimeProviderSystemGetLocalNow()
    {
        const string source = """
                              using System;
                              class C
                              {
                                  void M()
                                  {
                                      DateTimeOffset x = {|E128003:DateTimeOffset.Now|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System;
                                 class C
                                 {
                                     void M()
                                     {
                                         DateTimeOffset x = TimeProvider.System.GetLocalNow();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesDateTimeOffsetUtcNow_WithTimeProviderSystemGetUtcNow()
    {
        const string source = """
                              using System;
                              class C
                              {
                                  void M()
                                  {
                                      DateTimeOffset x = {|E128003:DateTimeOffset.UtcNow|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System;
                                 class C
                                 {
                                     void M()
                                     {
                                         DateTimeOffset x = TimeProvider.System.GetUtcNow();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsNotOffered_WhenTheDiagnosticDoesNotCoverAMemberAccess()
    {
        Assert.Equal(
            0,
            await CountOfferedActionsAsync(
                """
                using System;
                class C
                {
                    void M()
                    {
                        var x = DateTime.UtcNow;
                    }
                }
                """,
                static root => root.DescendantNodes()
                    .OfType<IdentifierNameSyntax>()
                    .First(static node => node.Identifier.ValueText.Equals("DateTime", StringComparison.Ordinal))
                    .GetLocation()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsNotOffered_ForAnUnsupportedDateTimeMember()
    {
        Assert.Equal(
            0,
            await CountOfferedActionsAsync(
                """
                using System;
                class C
                {
                    void M()
                    {
                        var x = DateTime.MinValue;
                    }
                }
                """,
                static root => root.DescendantNodes()
                    .OfType<MemberAccessExpressionSyntax>()
                    .First()
                    .GetLocation()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsNotOffered_ForAnUnsupportedDateTimeOffsetMember()
    {
        Assert.Equal(
            0,
            await CountOfferedActionsAsync(
                """
                using System;
                class C
                {
                    void M()
                    {
                        var x = DateTimeOffset.MinValue;
                    }
                }
                """,
                static root => root.DescendantNodes()
                    .OfType<MemberAccessExpressionSyntax>()
                    .First()
                    .GetLocation()));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Fix_IsNotOffered_ForAnUnrelatedTypeMember()
    {
        Assert.Equal(
            0,
            await CountOfferedActionsAsync(
                """
                using System;
                class Clock
                {
                    public static DateTime Now => DateTime.UtcNow;
                }
                class C
                {
                    void M()
                    {
                        var x = Clock.Now;
                    }
                }
                """,
                static root => root.DescendantNodes()
                    .OfType<MemberAccessExpressionSyntax>()
                    .Single(static member => member.Expression.ToString().Equals("Clock", StringComparison.Ordinal))
                    .GetLocation()));
    }
}
