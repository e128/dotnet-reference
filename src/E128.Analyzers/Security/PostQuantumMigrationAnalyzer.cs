using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

/// <summary>
///     E128272: Suggests a post-quantum migration review for classical encryption, signing, and key agreement.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PostQuantumMigrationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128272";

    private static readonly ImmutableHashSet<string> EncryptionMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "Encrypt", "TryEncrypt");

    private static readonly ImmutableHashSet<string> SigningMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "SignData", "TrySignData", "SignHash", "TrySignHash");

    private static readonly ImmutableHashSet<string> AgreementMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "DeriveKeyMaterial",
        "DeriveKeyFromHash",
        "DeriveKeyFromHmac",
        "DeriveKeyTls",
        "DeriveRawSecretAgreement");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Review classical cryptography for post-quantum migration",
        "Review '{0}' for migration to System.Security.Cryptography.{1}; verify protocol, key format, and platform support",
        "E128-Security",
        DiagnosticSeverity.Info,
        false,
        "Classical public-key cryptography is vulnerable to quantum attacks. Review MLKem for key encapsulation " +
        "and MLDsa for signatures. These APIs are not drop-in replacements. Check API stability, runtime support, " +
        "interoperability, and security policy. Legacy verification and decryption are not reported.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var rsa = start.Compilation.GetTypeByMetadataName("System.Security.Cryptography.RSA");
            var ecdsa = start.Compilation.GetTypeByMetadataName("System.Security.Cryptography.ECDsa");
            var ecdh = start.Compilation.GetTypeByMetadataName("System.Security.Cryptography.ECDiffieHellman");
            var hasKem = HasPublicFactory(start.Compilation, "System.Security.Cryptography.MLKem");
            var hasDsa = HasPublicFactory(start.Compilation, "System.Security.Cryptography.MLDsa");

            if (!hasKem && !hasDsa)
            {
                return;
            }

            start.RegisterOperationAction(
                operation => AnalyzeInvocation(operation, rsa, ecdsa, ecdh, hasKem, hasDsa),
                OperationKind.Invocation);
        });
    }

    private static bool HasPublicFactory(Compilation compilation, string metadataName)
    {
        var type = compilation.GetTypeByMetadataName(metadataName);
        if (type is null)
        {
            return false;
        }

        foreach (var member in type.GetMembers("GenerateKey"))
        {
            if (member is IMethodSymbol { IsStatic: true, DeclaredAccessibility: Accessibility.Public } factory
                && SymbolEqualityComparer.Default.Equals(factory.ReturnType, type))
            {
                return true;
            }
        }

        return false;
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        INamedTypeSymbol? rsa,
        INamedTypeSymbol? ecdsa,
        INamedTypeSymbol? ecdh,
        bool hasKem,
        bool hasDsa)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        while (method.OverriddenMethod is { } overridden)
        {
            method = overridden;
        }

        var replacement = Replacement(method, rsa, ecdsa, ecdh, hasKem, hasDsa);
        if (replacement is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.Syntax.GetLocation(),
            method.ContainingType.Name,
            replacement));
    }

    private static string? Replacement(
        IMethodSymbol method,
        INamedTypeSymbol? rsa,
        INamedTypeSymbol? ecdsa,
        INamedTypeSymbol? ecdh,
        bool hasKem,
        bool hasDsa)
    {
        var type = method.ContainingType;
        if (IsFrameworkFamily(type, rsa))
        {
            return RsaReplacement(method.Name, hasKem, hasDsa);
        }

        if (IsFrameworkFamily(type, ecdsa))
        {
            return hasDsa && SigningMethods.Contains(method.Name) ? "MLDsa" : null;
        }

        return hasKem && IsFrameworkFamily(type, ecdh) && AgreementMethods.Contains(method.Name)
            ? "MLKem"
            : null;
    }

    private static bool IsFrameworkFamily(INamedTypeSymbol type, INamedTypeSymbol? family)
    {
        return TypeSymbols.Matches(type, family)
               || (TypeSymbols.DerivesFrom(type, family)
                   && SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, family?.ContainingAssembly));
    }

    private static string? RsaReplacement(string name, bool hasKem, bool hasDsa)
    {
        if (hasKem && EncryptionMethods.Contains(name))
        {
            return "MLKem";
        }

        return hasDsa && SigningMethods.Contains(name) ? "MLDsa" : null;
    }
}
