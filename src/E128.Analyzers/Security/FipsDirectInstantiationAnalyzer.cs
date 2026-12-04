using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

/// <summary>
///     E128142: Do not instantiate a Managed or CNG cryptography type directly. Call the abstract factory so
///     the platform selects its implementation. Rijndael is reported because AES does not allow its block sizes.
///     A constructor that takes a key size or a curve reports the factory overload that keeps the argument.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FipsDirectInstantiationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128142";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Do not instantiate a Managed or CNG cryptography type",
        "Do not instantiate '{0}' directly; call the factory '{1}' so the platform selects the implementation",
        "E128-Security",
        DiagnosticSeverity.Error,
        true,
        "A concrete Managed or Cng type fixes one implementation. The abstract factory lets the platform " +
        "choose its cryptographic module. A Cng constructor that takes a CngKey or a CngProvider " +
        "is not reported, because the abstract factory cannot open a persisted key.");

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

        context.RegisterOperationAction(AnalyzeObjectCreation, OperationKind.ObjectCreation);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    /// <summary>
    ///     Reports the static <c lang="csharp">Rijndael.Create()</c> factory, which returns the same non-AES type.
    /// </summary>
    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!method.IsStatic ||
            !string.Equals(method.Name, "Create", StringComparison.Ordinal) ||
            !FipsSymbolHelpers.IsCryptographyType(method.ContainingType, "Rijndael"))
        {
            return;
        }

        Report(context, invocation, "Rijndael", "Aes.Create()");
    }

    private static void AnalyzeObjectCreation(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        var type = creation.Type;
        if (type is null)
        {
            return;
        }

        if (FipsSymbolHelpers.IsCryptographyType(type, FipsForbiddenTypes.All) ||
            FipsTypeClassifier.GetVerdict(context.Compilation, type) is not TypeVerdict.Allowed)
        {
            return;
        }

        var name = type.Name;
        if (!FipsSymbolHelpers.IsInCryptographyNamespace(type))
        {
            ReportRijndaelOutsideCryptographyNamespace(context, creation, type);
            return;
        }

        if (CryptoFactorySuggestion.ForCreation(name, creation) is not { } rewrite)
        {
            return;
        }

        Report(context, creation, name, CryptoFactorySuggestion.Display(rewrite, creation));
    }

    private static void ReportRijndaelOutsideCryptographyNamespace(
        OperationAnalysisContext context,
        IObjectCreationOperation creation,
        ITypeSymbol type)
    {
        if (!CryptoFactorySuggestion.IsRijndaelName(type.Name) ||
            !FipsSymbolHelpers.DerivesFromCryptographyType(type, "SymmetricAlgorithm") ||
            CryptoFactorySuggestion.ForCreation(type.Name, creation) is not { } rewrite)
        {
            return;
        }

        Report(context, creation, type.Name, CryptoFactorySuggestion.Display(rewrite, creation));
    }

    private static void Report(OperationAnalysisContext context, IOperation operation, string typeName, string suggestion)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            operation.Syntax.GetLocation(),
            typeName,
            suggestion));
    }

}
