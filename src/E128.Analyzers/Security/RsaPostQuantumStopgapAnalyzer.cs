using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RsaPostQuantumStopgapAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128379";

    private const string EncryptionJob = "encryption or key exchange";

    private const string SigningJob = "signing";

    private static readonly ImmutableHashSet<string> EncryptionMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "Encrypt", "TryEncrypt", "EncryptValue");

    private static readonly ImmutableHashSet<string> SigningMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "SignData", "TrySignData", "SignHash", "TrySignHash");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "RSA use where a post-quantum algorithm is available",
        "'{0}' uses RSA for {1} although System.Security.Cryptography.{2} is available; move to {2}, and keep RSA at 3072 or 4096 bits only as a stopgap where no post-quantum option exists for the protocol",
        "E128-Security",
        DiagnosticSeverity.Error,
        true,
        "RSA at 3072 or 4096 bits is a stopgap where no post-quantum algorithm exists for the job. When the compilation " +
        "offers in-box MLKem or MLDsa, move key establishment to MLKem and signing to MLDsa. Neither is a drop-in " +
        "replacement. Where a protocol or peer has no post-quantum option yet, keep RSA at 3072 or 4096 bits. " +
        "The Microsoft.Bcl.Cryptography package does not open the rule.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (!SyntaxTokenScan.ContainsAny(
                    start.Compilation,
                    ["Encrypt", "TryEncrypt", "EncryptValue", "SignData", "TrySignData", "SignHash", "TrySignHash"],
                    start.CancellationToken))
            {
                return;
            }

            var facts = SecurityCryptoFacts.Create(start.Compilation);
            if (!facts.HasInBoxMLKemFactory && !facts.HasInBoxMLDsaFactory)
            {
                return;
            }

            start.RegisterOperationAction(operationContext => Analyze(operationContext, facts), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, SecurityCryptoFacts facts)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        string job;
        string replacement;
        if (EncryptionMethods.Contains(method.Name))
        {
            if (!facts.HasInBoxMLKemFactory)
            {
                return;
            }

            (job, replacement) = (EncryptionJob, "MLKem");
        }
        else if (SigningMethods.Contains(method.Name))
        {
            if (!facts.HasInBoxMLDsaFactory)
            {
                return;
            }

            (job, replacement) = (SigningJob, "MLDsa");
        }
        else
        {
            return;
        }

        var root = RootDeclaration(method);
        if (!facts.IsFrameworkCryptography(root.ContainingType) || !facts.DerivesFromRsa(root.ContainingType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.Syntax.GetLocation(),
            root.ContainingType.Name + "." + root.Name,
            job,
            replacement));
    }

    private static IMethodSymbol RootDeclaration(IMethodSymbol method)
    {
        var current = method;
        while (current.OverriddenMethod is { } overridden)
        {
            current = overridden;
        }

        return current;
    }
}
