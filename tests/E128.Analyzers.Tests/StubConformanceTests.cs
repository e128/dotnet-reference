using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Checks each hand-written framework stub in <see cref="TestStubs" /> against the real
///     reference assembly. An analyzer matches a type by metadata name, so a stub with the wrong
///     namespace, kind, modifier, or member signature passes its own test while the rule never fires
///     in a real consumer. A stub type in a System or Microsoft namespace must exist in one of the
///     real reference sets below, with the same kind and modifiers. Every member it declares must
///     have a real counterpart with the same static flag, parameter shapes, and type.
/// </summary>
public sealed partial class StubConformanceTests
{
    private static readonly ImmutableArray<ReferenceAssemblies> RealSurfaces =
    [
        TestReferences.Net100WithAspNetCore,
        TestReferences.Net100WithEfCore,
        TestReferences.Net100WithDependencyInjectionAndHosting,
        TestReferences.Net100WithJwt,
        ReferenceAssemblies.Net.Net100.AddPackages([new PackageIdentity("System.Numerics.Tensors", "8.0.0")]),
    ];

    private static readonly SymbolDisplayFormat ShapeFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters);

    [GeneratedRegex(@"\b\w+\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Word { get; }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SharedStubs_MatchTheRealReferenceAssemblies()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var real = new List<Compilation>(RealSurfaces.Length);
        foreach (var surface in RealSurfaces)
        {
            real.Add(await RealCompilationAsync(surface, cancellationToken));
        }

        var baseReferences = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);

        var checkedTypes = 0;
        var mismatches = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (name, source) in SharedStubSources())
        {
            var stub = CSharpCompilation.Create(
                "Stub_" + name,
                [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), cancellationToken: cancellationToken)],
                baseReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

            checkedTypes += CompareStub(stub, real, mismatches);
        }

        Assert.InRange(checkedTypes, 41, int.MaxValue);
        var unexpected = mismatches.Except(KnownDrift.Keys, StringComparer.Ordinal).ToArray();
        var fixedDrift = KnownDrift.Keys.Except(mismatches, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        Assert.True(
            unexpected is [] && fixedDrift is [],
            "Stub drift:" + Environment.NewLine + string.Join(Environment.NewLine, unexpected)
            + Environment.NewLine + "Known drift entries that no longer match, delete them:" + Environment.NewLine
            + string.Join(Environment.NewLine, fixedDrift));
    }

    private const string DriftProbe = """
                                      namespace System.Text.Json
                                      {
                                          public sealed class JsonSerializerOptions
                                          {
                                              public bool WriteIndented { get; set; }
                                          }

                                          public static class JsonSerializer
                                          {
                                              public static string Serialize<TValue>(TValue value, JsonSerializerOptions options = null) => string.Empty;
                                          }
                                      }
                                      """;

    [Fact]
    [Trait("Category", "CI")]
    public async Task DriftProbe_MatchesTheRealSurface()
    {
        Assert.Empty(await ProbeDriftAsync(DriftProbe));
    }

    [Theory]
    [InlineData("public bool WriteIndented", "public int WriteIndented", "System.Text.Json.JsonSerializerOptions: member ")]
    [InlineData("TValue value, JsonSerializerOptions options", "TValue value, int options", "System.Text.Json.JsonSerializer: member ")]
    [InlineData("public sealed class JsonSerializerOptions", "public class JsonSerializerOptions", "System.Text.Json.JsonSerializerOptions: sealed False, real True")]
    [InlineData("namespace System.Text.Json", "namespace System.Text.Jsn", "System.Text.Jsn.JsonSerializerOptions: no real type")]
    [Trait("Category", "CI")]
    public async Task ChangedStubSignature_IsReportedAsDrift(string original, string drifted, string expected)
    {
        var mismatches = await ProbeDriftAsync(DriftProbe.Replace(original, drifted, StringComparison.Ordinal));
        Assert.Contains(mismatches, mismatch => mismatch.StartsWith(expected, StringComparison.Ordinal));
    }

    private static async Task<SortedSet<string>> ProbeDriftAsync(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        List<Compilation> real = [await RealCompilationAsync(ReferenceAssemblies.Net.Net100, cancellationToken)];
        var stub = CSharpCompilation.Create(
            "DriftProbe",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), cancellationToken: cancellationToken)],
            await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var mismatches = new SortedSet<string>(StringComparer.Ordinal);
        Assert.Equal(2, CompareStub(stub, real, mismatches));
        return mismatches;
    }

    private static int CompareStub(Compilation stub, List<Compilation> real, SortedSet<string> mismatches)
    {
        var count = 0;
        foreach (var type in FrameworkTypes(stub.Assembly.GlobalNamespace))
        {
            count++;
            Compare(type, FindReal(type, real), mismatches);
        }

        return count;
    }

    private static async Task<Compilation> RealCompilationAsync(ReferenceAssemblies surface, CancellationToken cancellationToken)
    {
        var references = await surface.ResolveAsync(LanguageNames.CSharp, cancellationToken);
        return CSharpCompilation.Create("Real", [], references);
    }

    private static IEnumerable<(string Name, string Source)> SharedStubSources()
    {
        return typeof(TestStubs)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(static field => field is { IsLiteral: true } && field.FieldType == typeof(string))
            .Select(static field => (field.Name, field.GetRawConstantValue() as string ?? string.Empty))
            .Where(static stub => stub.Item2.Contains("namespace ", StringComparison.Ordinal));
    }

    private static IEnumerable<INamedTypeSymbol> FrameworkTypes(INamespaceSymbol root)
    {
        var pending = new Stack<INamespaceOrTypeSymbol>(root.GetNamespaceMembers()
            .Where(static ns => string.Equals(ns.Name, "System", StringComparison.Ordinal) || string.Equals(ns.Name, "Microsoft", StringComparison.Ordinal)));
        while (pending.TryPop(out var container))
        {
            if (container is INamedTypeSymbol type)
            {
                yield return type;
            }

            PushAll(pending, container.GetMembers().OfType<INamespaceOrTypeSymbol>());
        }
    }

    private static void PushAll(Stack<INamespaceOrTypeSymbol> pending, IEnumerable<INamespaceOrTypeSymbol> members)
    {
        foreach (var member in members)
        {
            pending.Push(member);
        }
    }

    private static INamedTypeSymbol? FindReal(INamedTypeSymbol stub, List<Compilation> real)
    {
        var chain = new Stack<INamedTypeSymbol>();
        for (var current = stub; current is not null; current = current.ContainingType)
        {
            chain.Push(current);
        }

        var outermost = chain.Pop();
        var metadataName = outermost.ContainingNamespace.ToDisplayString() + "." + outermost.MetadataName;
        var found = real
            .Select(compilation => compilation.GetTypeByMetadataName(metadataName))
            .FirstOrDefault(static type => type is not null);

        while (found is not null && chain.TryPop(out var nested))
        {
            found = found.GetTypeMembers(nested.Name, nested.Arity).FirstOrDefault();
        }

        return found;
    }

    private static void Compare(INamedTypeSymbol stub, INamedTypeSymbol? real, SortedSet<string> mismatches)
    {
        var name = stub.ToDisplayString();
        if (real is null)
        {
            _ = mismatches.Add(name + ": no real type");
            return;
        }

        if (stub.TypeKind != real.TypeKind)
        {
            _ = mismatches.Add(name + ": kind " + stub.TypeKind + ", real " + real.TypeKind);
            return;
        }

        if (stub.IsStatic != real.IsStatic)
        {
            _ = mismatches.Add(name + ": static " + stub.IsStatic + ", real " + real.IsStatic);
        }
        else if (stub.TypeKind is TypeKind.Class && !stub.IsStatic)
        {
            if (stub.IsAbstract != real.IsAbstract)
            {
                _ = mismatches.Add(name + ": abstract " + stub.IsAbstract + ", real " + real.IsAbstract);
            }

            if (stub.IsSealed != real.IsSealed)
            {
                _ = mismatches.Add(name + ": sealed " + stub.IsSealed + ", real " + real.IsSealed);
            }
        }

        foreach (var member in stub.GetMembers().Where(DeclaredMember))
        {
            if (!HasCounterpart(member, real))
            {
                _ = mismatches.Add(name + ": member " + member.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + " has no real counterpart");
            }
        }
    }

    private static bool DeclaredMember(ISymbol member)
    {
        return !member.IsImplicitlyDeclared && member switch
        {
            INamedTypeSymbol => false,
            IMethodSymbol method => method.ExplicitInterfaceImplementations.IsEmpty
                && method.MethodKind is MethodKind.Ordinary or MethodKind.Constructor or MethodKind.UserDefinedOperator or MethodKind.Conversion,
            IPropertySymbol property => property.ExplicitInterfaceImplementations.IsEmpty,
            _ => true,
        };
    }

    private static bool HasCounterpart(ISymbol stub, INamedTypeSymbol real)
    {
        return RealMembers(real, stub.Name).Any(candidate => Matches(stub, candidate));
    }

    private static IEnumerable<ISymbol> RealMembers(INamedTypeSymbol real, string name)
    {
        return BaseTypes(real).Concat(real.AllInterfaces).SelectMany(type => type.GetMembers(name));
    }

    private static IEnumerable<INamedTypeSymbol> BaseTypes(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static bool Matches(ISymbol stub, ISymbol real)
    {
        if (stub.IsStatic != real.IsStatic)
        {
            return false;
        }

        return (stub, real) switch
        {
            (IMethodSymbol stubMethod, IMethodSymbol realMethod) => MethodMatches(stubMethod, realMethod),
            (IPropertySymbol stubProperty, IPropertySymbol realProperty) => PropertyMatches(stubProperty, realProperty),
            (IFieldSymbol stubField, IFieldSymbol realField) => SameShape(stubField.Type, stubField, realField.Type, realField),
            (IEventSymbol, IEventSymbol) => true,
            _ => false,
        };
    }

    private static bool MethodMatches(IMethodSymbol stub, IMethodSymbol real)
    {
        return stub.Arity == real.Arity
            && stub.IsExtensionMethod == real.IsExtensionMethod
            && ParametersMatch(stub, stub.Parameters, real, real.Parameters)
            && (stub.MethodKind is MethodKind.Constructor || SameShape(stub.ReturnType, stub, real.ReturnType, real));
    }

    private static bool PropertyMatches(IPropertySymbol stub, IPropertySymbol real)
    {
        return SameShape(stub.Type, stub, real.Type, real)
            && ParametersMatch(stub, stub.Parameters, real, real.Parameters)
            && (stub.GetMethod is null || real.GetMethod is not null)
            && (stub.SetMethod is null || real.SetMethod is not null);
    }

    private static bool ParametersMatch(
        ISymbol stubOwner,
        ImmutableArray<IParameterSymbol> stub,
        ISymbol realOwner,
        ImmutableArray<IParameterSymbol> real)
    {
        return stub.Length == real.Length
            && stub.Zip(real).All(pair => pair.First.RefKind == pair.Second.RefKind
                && SameShape(pair.First.Type, stubOwner, pair.Second.Type, realOwner));
    }

    private static bool SameShape(ITypeSymbol stubType, ISymbol stubOwner, ITypeSymbol realType, ISymbol realOwner)
    {
        return string.Equals(Shape(stubType, stubOwner), Shape(realType, realOwner), StringComparison.Ordinal);
    }

    /// <summary>
    ///     A type shape that ignores namespaces and nullable annotations, and names each type parameter
    ///     by its position. A stub compiles alone, so a type from another stub resolves to an error type
    ///     that keeps only its name.
    /// </summary>
    private static string Shape(ITypeSymbol type, ISymbol owner)
    {
        var positions = new Dictionary<string, string>(StringComparer.Ordinal);
        if (owner is IMethodSymbol method)
        {
            foreach (var parameter in method.TypeParameters)
            {
                positions[parameter.Name] = "!!" + parameter.Ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        foreach (var parameter in owner.ContainingType?.TypeParameters ?? [])
        {
            _ = positions.TryAdd(parameter.Name, "!" + parameter.Ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return Word.Replace(
            type.ToDisplayString(ShapeFormat),
            match => positions.TryGetValue(match.Value, out var position) ? position : match.Value);
    }
}
