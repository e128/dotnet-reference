using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AssemblyGetTypesWithoutHandlerAnalyzerTests
{
    private const string Prelude = """
        using System;
        using System.Linq;
        using System.Reflection;

        class C
        {
        """;

    private static Task VerifyAsync(string members)
    {
        return AnalyzerTestRunner.VerifyAsync<AssemblyGetTypesWithoutHandlerAnalyzer>(
            Prelude + members + "\n}\n");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_UnguardedCall()
    {
        return VerifyAsync("""
                void M(Assembly assembly)
                {
                    var types = {|E128397:assembly.GetTypes()|};
                    foreach (var type in types) { }
                }

                Type[] N() => {|E128397:Assembly.GetExecutingAssembly().GetTypes()|};

                Type[] O() => {|E128397:typeof(C).Assembly.GetTypes()|};
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ConditionalAccessCall()
    {
        return VerifyAsync("""
                Type[]? M(Assembly? assembly) => {|E128397:assembly?.GetTypes()|};
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_TryThatCatchesOnlyUnrelatedException()
    {
        return VerifyAsync("""
                Type[] M(Assembly assembly)
                {
                    try { return {|E128397:assembly.GetTypes()|}; }
                    catch (InvalidOperationException) { return Array.Empty<Type>(); }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallInCatchOrFinallyBlockOfGuardedTry()
    {
        return VerifyAsync("""
                Type[] M(Assembly assembly)
                {
                    try { return Array.Empty<Type>(); }
                    catch (ReflectionTypeLoadException) { return {|E128397:assembly.GetTypes()|}; }
                    finally { _ = {|E128397:assembly.GetTypes()|}; }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallInLambdaOutsideTryScope()
    {
        return VerifyAsync("""
                Func<Type[]> M(Assembly assembly)
                {
                    try { return () => {|E128397:assembly.GetTypes()|}; }
                    catch (ReflectionTypeLoadException) { return null; }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CatchAllThatRethrows()
    {
        return VerifyAsync("""
                Type[] M(Assembly assembly)
                {
                    try { return {|E128397:assembly.GetTypes()|}; }
                    catch (Exception) { throw; }
                }

                Type[] N(Assembly assembly)
                {
                    try { return {|E128397:assembly.GetTypes()|}; }
                    catch { throw; }
                }

                Type[] O(Assembly assembly)
                {
                    try { return {|E128397:assembly.GetTypes()|}; }
                    catch (ReflectionTypeLoadException) { throw; }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLoadExceptionIsCaught()
    {
        return VerifyAsync("""
                Type[] M(Assembly assembly)
                {
                    Type[] types;
                    try { types = assembly.GetTypes(); }
                    catch (ReflectionTypeLoadException ex) { types = ex.Types.OfType<Type>().ToArray(); }
                    return types;
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForBaseExceptionHandler()
    {
        return VerifyAsync("""
                Type[] M(Assembly assembly)
                {
                    try { return assembly.GetTypes(); }
                    catch (SystemException) { return Array.Empty<Type>(); }
                }

                Type[] N(Assembly assembly)
                {
                    try { return assembly.GetTypes(); }
                    catch (Exception) { return Array.Empty<Type>(); }
                }

                Type[] O(Assembly assembly)
                {
                    try { return assembly.GetTypes(); }
                    catch { return Array.Empty<Type>(); }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FilteredClauseAndStaysSilentForNestedTry()
    {
        return VerifyAsync("""
                Type[] M(Assembly assembly, bool strict)
                {
                    try
                    {
                        if (strict)
                        {
                            return {|E128397:assembly.GetTypes()|};
                        }

                        return Array.Empty<Type>();
                    }
                    catch (ReflectionTypeLoadException) when (!strict) { return Array.Empty<Type>(); }
                }

                Type[] N(Assembly assembly)
                {
                    try
                    {
                        try { return assembly.GetTypes(); }
                        finally { }
                    }
                    catch (ReflectionTypeLoadException) { return Array.Empty<Type>(); }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForOtherReflectionMembers()
    {
        return VerifyAsync("""
                void M(Assembly assembly, Module module)
                {
                    _ = assembly.GetExportedTypes();
                    _ = assembly.DefinedTypes;
                    _ = assembly.GetType("N.T");
                    _ = module.GetTypes();
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForProjectMethodNamedGetTypes()
    {
        return VerifyAsync("""
                static class Helper
                {
                    public static Type[] GetTypes(Assembly assembly) => Array.Empty<Type>();
                }

                interface IScanner { Type[] GetTypes(); }

                Type[] M(Assembly assembly, IScanner scanner) => Helper.GetTypes(assembly).Concat(scanner.GetTypes()).ToArray();
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCodeIsGenerated()
    {
        return AnalyzerTestRunner.VerifyAsync<AssemblyGetTypesWithoutHandlerAnalyzer>("""
            // <auto-generated/>
            using System;
            using System.Reflection;

            class C
            {
                Type[] M(Assembly assembly) => assembly.GetTypes();
            }
            """);
    }
}
