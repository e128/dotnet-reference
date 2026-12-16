using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Security;

internal sealed class SecurityCryptoFacts
{
    private static readonly ImmutableHashSet<string> CryptographyAssemblies = Names(
        "mscorlib",
        "netstandard",
        "System.Core",
        "System.Private.CoreLib",
        "System.Security.Cryptography",
        "System.Security.Cryptography.Algorithms",
        "System.Security.Cryptography.Primitives",
        "System.Security.Cryptography.Csp",
        "System.Security.Cryptography.Cng",
        "System.Security.Cryptography.OpenSsl",
        "System.Security.Cryptography.Encoding");

    private static readonly ImmutableHashSet<string> AuthenticatedCipherAssemblies =
        CryptographyAssemblies.Add("Microsoft.Bcl.Cryptography");

    private static readonly ImmutableHashSet<string> EncodingAssemblies = Names(
        "mscorlib",
        "netstandard",
        "System.Runtime",
        "System.Private.CoreLib",
        "System.Text.Encoding",
        "System.Text.Encoding.Extensions");

    private static readonly ImmutableHashSet<string> MemoryAssemblies = Names(
        "System.Memory",
        "System.Private.CoreLib",
        "netstandard",
        "System.Runtime");

    private static readonly ImmutableHashSet<string> InBoxPostQuantumAssemblies = Names("System.Security.Cryptography");

    private static readonly ImmutableHashSet<string> RsaAssemblies = Names(
        "System.Security.Cryptography",
        "System.Security.Cryptography.Algorithms",
        "mscorlib",
        "netstandard");

    private readonly IAssemblySymbol _compilationAssembly;
    private readonly ImmutableArray<INamedTypeSymbol> _encoding;
    private readonly ImmutableArray<INamedTypeSymbol> _rfc2898DeriveBytes;
    private readonly ImmutableArray<INamedTypeSymbol> _aesGcm;
    private readonly ImmutableArray<INamedTypeSymbol> _aesCcm;
    private readonly ImmutableArray<INamedTypeSymbol> _chaCha20Poly1305;
    private readonly ImmutableArray<INamedTypeSymbol> _span;
    private readonly ImmutableArray<INamedTypeSymbol> _readOnlySpan;
    private readonly ImmutableArray<INamedTypeSymbol> _memory;
    private readonly ImmutableArray<INamedTypeSymbol> _readOnlyMemory;
    private readonly ImmutableArray<INamedTypeSymbol> _memoryExtensions;
    private readonly ImmutableArray<INamedTypeSymbol> _rsa;

    private SecurityCryptoFacts(Compilation compilation)
    {
        _compilationAssembly = compilation.Assembly;
        _encoding = Resolve(compilation, "System.Text.Encoding", EncodingAssemblies);
        _rfc2898DeriveBytes = Resolve(compilation, "System.Security.Cryptography.Rfc2898DeriveBytes", CryptographyAssemblies);
        _aesGcm = Resolve(compilation, "System.Security.Cryptography.AesGcm", AuthenticatedCipherAssemblies);
        _aesCcm = Resolve(compilation, "System.Security.Cryptography.AesCcm", AuthenticatedCipherAssemblies);
        _chaCha20Poly1305 = Resolve(compilation, "System.Security.Cryptography.ChaCha20Poly1305", AuthenticatedCipherAssemblies);
        _span = Resolve(compilation, "System.Span`1", MemoryAssemblies);
        _readOnlySpan = Resolve(compilation, "System.ReadOnlySpan`1", MemoryAssemblies);
        _memory = Resolve(compilation, "System.Memory`1", MemoryAssemblies);
        _readOnlyMemory = Resolve(compilation, "System.ReadOnlyMemory`1", MemoryAssemblies);
        _memoryExtensions = Resolve(compilation, "System.MemoryExtensions", MemoryAssemblies);
        _rsa = Resolve(compilation, "System.Security.Cryptography.RSA", RsaAssemblies);
        HasInBoxMLKemFactory = HasGenerateKeyFactory(
            Resolve(compilation, "System.Security.Cryptography.MLKem", InBoxPostQuantumAssemblies));
        HasInBoxMLDsaFactory = HasGenerateKeyFactory(
            Resolve(compilation, "System.Security.Cryptography.MLDsa", InBoxPostQuantumAssemblies));
    }

    internal bool HasInBoxMLKemFactory { get; }

    internal bool HasInBoxMLDsaFactory { get; }

    internal static SecurityCryptoFacts Create(Compilation compilation)
    {
        return new SecurityCryptoFacts(compilation);
    }

    internal bool DerivesFromRsa(ITypeSymbol? type)
    {
        return TypeHierarchy.DerivesFromAny(type, _rsa);
    }

    internal bool IsFrameworkCryptography(ITypeSymbol? type)
    {
        return IsFrameworkDeclared(type, CryptographyAssemblies);
    }

    internal bool IsFrameworkEncodingReceiver(ITypeSymbol? type)
    {
        return IsFrameworkDeclared(type, EncodingAssemblies);
    }

    internal bool IsTextEncodingGetBytes(IMethodSymbol method)
    {
        if (method is not
            {
                Name: "GetBytes",
                IsStatic: false,
                ReturnType: IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Byte },
            }
            || !IsFrameworkDeclared(method.ContainingType, EncodingAssemblies))
        {
            return false;
        }

        return TypeHierarchy.DerivesFromAny(method.ContainingType, _encoding);
    }

    internal bool IsAuthenticatedCipher(ITypeSymbol? type)
    {
        return TypeHierarchy.Contains(_aesGcm, type)
            || TypeHierarchy.Contains(_aesCcm, type)
            || TypeHierarchy.Contains(_chaCha20Poly1305, type);
    }

    internal bool IsRfc2898DeriveBytes(ITypeSymbol? type)
    {
        return TypeHierarchy.Contains(_rfc2898DeriveBytes, type);
    }

    internal bool IsMemoryExtensions(ITypeSymbol? type)
    {
        return TypeHierarchy.Contains(_memoryExtensions, type);
    }

    internal bool IsSpan(ITypeSymbol? type)
    {
        return type is not null
            && (TypeHierarchy.Contains(_span, type.OriginalDefinition)
                || TypeHierarchy.Contains(_readOnlySpan, type.OriginalDefinition));
    }

    internal bool IsMemory(ITypeSymbol? type)
    {
        return type is not null
            && (TypeHierarchy.Contains(_memory, type.OriginalDefinition)
                || TypeHierarchy.Contains(_readOnlyMemory, type.OriginalDefinition));
    }

    private bool IsFrameworkDeclared(ITypeSymbol? type, ImmutableHashSet<string> assemblyNames)
    {
        return type is { ContainingAssembly: { } assembly }
            && !SymbolEqualityComparer.Default.Equals(assembly, _compilationAssembly)
            && FrameworkAssemblyIdentity.IsFrameworkAssembly(assembly)
            && assemblyNames.Contains(assembly.Identity.Name);
    }

    private static bool HasGenerateKeyFactory(ImmutableArray<INamedTypeSymbol> candidates)
    {
        foreach (var type in candidates)
        {
            foreach (var member in type.GetMembers("GenerateKey"))
            {
                if (member is IMethodSymbol { IsStatic: true, DeclaredAccessibility: Accessibility.Public } factory
                    && SymbolEqualityComparer.Default.Equals(factory.ReturnType, type))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static ImmutableArray<INamedTypeSymbol> Resolve(
        Compilation compilation,
        string metadataName,
        ImmutableHashSet<string> assemblyNames)
    {
        var candidates = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var type in compilation.GetTypesByMetadataName(metadataName))
        {
            if (!SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly)
                && FrameworkAssemblyIdentity.IsFrameworkAssembly(type.ContainingAssembly)
                && assemblyNames.Contains(type.ContainingAssembly.Identity.Name))
            {
                candidates.Add(type);
            }
        }

        return candidates.ToImmutable();
    }

    private static ImmutableHashSet<string> Names(params string[] values)
    {
        return ImmutableHashSet.Create(StringComparer.Ordinal, values);
    }
}
