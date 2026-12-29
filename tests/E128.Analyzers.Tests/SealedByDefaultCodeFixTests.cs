using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SealedByDefaultCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        // CompilationEnd diagnostics are non-local by design.
        return CodeFixTestRunner.RunAsync<SealedByDefaultAnalyzer, SealedByDefaultCodeFixProvider>(
            source,
            fixedCode,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            options: new CodeFixTestOptions { FixAllIterations = 1 });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClassWithBase_FixAddsSealedModifier()
    {
        const string source = """
                              class Base { }
                              class {|E128005:Derived|} : Base { }
                              """;

        const string fixedCode = """
                                 class Base { }
                                 sealed class Derived : Base { }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PublicClassWithBase_FixAddsSealedAfterAccess()
    {
        const string source = """
                              public class Base { }
                              public class {|E128005:Derived|} : Base { }
                              """;

        const string fixedCode = """
                                 public class Base { }
                                 public sealed class Derived : Base { }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MultipleUnsealedClasses_FixAllAddsSealedToAll()
    {
        const string source = """
                              class Base { }
                              class {|E128005:A|} : Base { }
                              class {|E128005:B|} : Base { }
                              """;

        const string fixedCode = """
                                 class Base { }
                                 sealed class A : Base { }
                                 sealed class B : Base { }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClassDeclaringANewVirtualMember_OffersNoFix()
    {
        return CodeFixTestRunner.NoFixAsync<SealedByDefaultAnalyzer, SealedByDefaultCodeFixProvider>(
            """
            class Base { }
            class {|E128005:Derived|} : Base
            {
                public virtual void Run() { }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClassDeclaringANewProtectedMember_OffersNoFix()
    {
        return CodeFixTestRunner.NoFixAsync<SealedByDefaultAnalyzer, SealedByDefaultCodeFixProvider>(
            """
            class Base { }
            class {|E128005:Derived|} : Base
            {
                protected void Run() { }
            }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClassOverridingMembers_StillGetsTheFix()
    {
        return VerifyFixAsync(
            """
            class Base { protected virtual void Run() { } }
            class {|E128005:Derived|} : Base
            {
                protected override void Run() { }
            }
            """,
            """
            class Base { protected virtual void Run() { } }
            sealed class Derived : Base
            {
                protected override void Run() { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PartialClassInTwoDocuments_FixSealsOnlyTheReportedPart()
    {
        const string secondPart = """
                                  partial class Derived
                                  {
                                      void M() { }
                                  }
                                  """;

        return CodeFixTestRunner.RunAsync<SealedByDefaultAnalyzer, SealedByDefaultCodeFixProvider>(
            """
            class Base { }
            partial class {|E128005:Derived|} : Base { }
            """,
            """
            class Base { }
            sealed partial class Derived : Base { }
            """,
            behaviors: CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            options: new CodeFixTestOptions
            {
                FixAllIterations = 1,
                Documents = [("/0/Test1.cs", secondPart, secondPart)],
            });
    }
}
