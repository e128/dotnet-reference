using System;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

/// <summary>
///     E128146: Reports TLS configuration that allows protocols below 1.2: the SSL and TLS 1.0 and 1.1 members
///     of <c lang="csharp">SslProtocols</c> and <c lang="csharp">SecurityProtocolType</c>, and the
///     <c lang="csharp">DontEnableSchUseStrongCrypto</c> and <c lang="csharp">DontEnableSystemDefaultTlsVersions</c>
///     AppContext switches.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FipsTlsVersionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128146";

    private const string StrongCryptoSwitch = "Switch.System.Net.DontEnableSchUseStrongCrypto";

    private const string SystemDefaultSwitch = "Switch.System.Net.DontEnableSystemDefaultTlsVersions";

    private const int WeakProtocolBits = 12 | 48 | 192 | 768;

    private static readonly ImmutableHashSet<string> ForbiddenMembers = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Ssl2",
        "Ssl3",
        "Tls",
        "Tls11",
        "Default");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use TLS 1.2 or later",
        "{0}",
        "E128-Security",
        DiagnosticSeverity.Error,
        true,
        "SSL 2.0, SSL 3.0, TLS 1.0 and TLS 1.1 are not permitted. Use TLS 1.2 or 1.3, or SslProtocols.None " +
        "to defer to the operating system configuration. The rule skips comparisons and mask removal.");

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

        context.RegisterOperationAction(AnalyzeFieldReference, OperationKind.FieldReference);
        context.RegisterOperationAction(AnalyzeNumericCast, OperationKind.Conversion);
        context.RegisterOperationAction(AnalyzeNegation, OperationKind.Unary);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeFieldReference(OperationAnalysisContext context)
    {
        var fieldReference = (IFieldReferenceOperation)context.Operation;
        var field = fieldReference.Field;

        if (!ForbiddenMembers.Contains(field.Name))
        {
            return;
        }

        if (!IsProtocolType(field.ContainingType) || IsRead(fieldReference))
        {
            return;
        }

        Report(
            context,
            fieldReference,
            $"'{field.Name}' enables a TLS/SSL protocol below 1.2, which is not permitted; use Tls12 or Tls13");
    }

    /// <summary>
    ///     Returns true when the protocol value is read, not selected: a comparison, a bit test, or a mask that
    ///     removes the protocol.
    /// </summary>
    private static bool IsRead(IOperation operand)
    {
        return FipsSymbolHelpers.IsComparison(operand) || IsMaskTest(operand) || IsMaskRemoval(operand);
    }

    /// <summary>
    ///     Returns true for <c lang="csharp">x &amp; SslProtocols.Tls11</c> when the result feeds a comparison, an
    ///     <c lang="csharp">is</c> pattern or <c lang="csharp">HasFlag</c>, such as
    ///     <c lang="csharp">(x &amp; SslProtocols.Tls11) != 0</c>. The mask reads a bit and enables nothing.
    /// </summary>
    private static bool IsMaskTest(IOperation operand)
    {
        var parent = operand.Parent;
        while (parent is IConversionOperation or IBinaryOperation { OperatorKind: BinaryOperatorKind.Or })
        {
            parent = parent.Parent;
        }

        if (parent is not IBinaryOperation { OperatorKind: BinaryOperatorKind.And } mask)
        {
            return false;
        }

        var outer = mask.Parent;
        while (outer is IConversionOperation)
        {
            outer = outer.Parent;
        }

        return outer is IIsPatternOperation || FipsSymbolHelpers.IsComparison(mask);
    }

    /// <summary>
    ///     Returns true for <c lang="csharp">~SslProtocols.Tls11</c> or <c lang="csharp">~(SslProtocols.Tls | SslProtocols.Tls11)</c> used as an
    ///     <c lang="csharp">&amp;</c> or <c lang="csharp">&amp;=</c> operand, which removes the protocols from a mask instead of enabling them.
    ///     An <c lang="csharp">&amp;</c> of two complements produces a protocol value, not a removal.
    /// </summary>
    private static bool IsMaskRemoval(IOperation operand)
    {
        var parent = operand.Parent;
        while (parent is IConversionOperation or IBinaryOperation { OperatorKind: BinaryOperatorKind.Or })
        {
            parent = parent.Parent;
        }

        if (parent is not IUnaryOperation { OperatorKind: UnaryOperatorKind.BitwiseNegation } negation)
        {
            return false;
        }

        var outer = negation.Parent;
        while (outer is IConversionOperation)
        {
            outer = outer.Parent;
        }

        return outer is ICompoundAssignmentOperation { OperatorKind: BinaryOperatorKind.And } ||
            (outer is IBinaryOperation { OperatorKind: BinaryOperatorKind.And } mask && !CombinesComplements(mask));
    }

    /// <summary>
    ///     Returns true when both operands of an <c lang="csharp">&amp;</c> are complements, such as
    ///     <c lang="csharp">~SslProtocols.Tls11 &amp; ~SslProtocols.Tls</c>. The result enables every protocol that neither
    ///     complement removes, so it is a value and not a mask removal.
    /// </summary>
    private static bool CombinesComplements(IBinaryOperation mask)
    {
        return IsComplement(mask.LeftOperand) && IsComplement(mask.RightOperand);
    }

    private static bool IsComplement(IOperation operation)
    {
        return FipsSymbolHelpers.UnwrapConversion(operation) is IUnaryOperation { OperatorKind: UnaryOperatorKind.BitwiseNegation };
    }

    private static bool IsProtocolType(ITypeSymbol? type)
    {
        return FipsSymbolHelpers.IsType(type, "SslProtocols", "System.Security.Authentication") ||
        FipsSymbolHelpers.IsType(type, "SecurityProtocolType", "System.Net");
    }

    /// <summary>
    ///     Returns true when <paramref name="operation" /> is a protocol member that is not forbidden, or an
    ///     <c lang="csharp">|</c> tree of such members. A forbidden member is reported at that member, so its
    ///     complement is not reported again.
    /// </summary>
    private static bool IsAllowedProtocolValue(IOperation operation)
    {
        switch (FipsSymbolHelpers.UnwrapConversion(operation))
        {
            case IFieldReferenceOperation field:
                return IsProtocolType(field.Field.ContainingType) && !ForbiddenMembers.Contains(field.Field.Name);
            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Or } binary:
                return IsAllowedProtocolValue(binary.LeftOperand) && IsAllowedProtocolValue(binary.RightOperand);
            default:
                return false;
        }
    }

    private static bool HasWeakBits(IOperation operation)
    {
        return operation.ConstantValue is { HasValue: true, Value: { } value } &&
        Convert.ToInt64(value, CultureInfo.InvariantCulture) is var bits &&
        (bits & WeakProtocolBits) != 0;
    }

    /// <summary>
    ///     Reports a numeric cast such as <c lang="csharp">(SslProtocols)192</c> that includes a weak protocol bit.
    /// </summary>
    private static void AnalyzeNumericCast(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (conversion.IsImplicit ||
            !IsProtocolType(conversion.Type) ||
            IsProtocolType(conversion.Operand.Type) ||
            !HasWeakBits(conversion) ||
            IsRead(conversion))
        {
            return;
        }

        Report(
            context,
            conversion,
            "A numeric value enables a TLS/SSL protocol below 1.2, which is not permitted; use Tls12 or Tls13");
    }

    /// <summary>
    ///     Reports <c lang="csharp">~SslProtocols.None</c> and similar complements of allowed members, which set every weak
    ///     protocol bit. A complement of a weak member is reported at that member, and a complement used as an
    ///     <c lang="csharp">&amp;</c> mask is not reported.
    /// </summary>
    private static void AnalyzeNegation(OperationAnalysisContext context)
    {
        var negation = (IUnaryOperation)context.Operation;
        if (negation.OperatorKind is not UnaryOperatorKind.BitwiseNegation ||
            !IsProtocolType(negation.Type) ||
            !IsAllowedProtocolValue(negation.Operand) ||
            !HasWeakBits(negation) ||
            IsMaskRemoval(negation.Operand))
        {
            return;
        }

        Report(
            context,
            negation,
            "The complement of a protocol enables every protocol below 1.2, which is not permitted; use Tls12 or Tls13");
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!string.Equals(method.Name, "SetSwitch", StringComparison.Ordinal) ||
            !FipsSymbolHelpers.IsType(method.ContainingType, "AppContext", "System"))
        {
            return;
        }

        var switchName = FipsSymbolHelpers.ArgumentAt(invocation.Arguments, 0);
        var isEnabled = FipsSymbolHelpers.ArgumentAt(invocation.Arguments, 1);
        if (switchName is null || isEnabled is null)
        {
            return;
        }

        if (!FipsSymbolHelpers.TryGetResolvedConstant<string>(switchName.Value, out var name) ||
            !FipsSymbolHelpers.TryGetResolvedConstant<bool>(isEnabled.Value, out var enabled) ||
            !enabled)
        {
            return;
        }

        var message = MessageForSwitch(name);
        if (message is null)
        {
            return;
        }

        Report(context, invocation, message);
    }

    private static string? MessageForSwitch(string? name)
    {
        if (string.Equals(name, StrongCryptoSwitch, StringComparison.Ordinal))
        {
            return "Setting 'DontEnableSchUseStrongCrypto' to true disables strong crypto and re-enables weak TLS; remove this switch";
        }

        return string.Equals(name, SystemDefaultSwitch, StringComparison.Ordinal)
            ? "Setting 'DontEnableSystemDefaultTlsVersions' to true stops the operating system from choosing the protocol and re-enables TLS 1.0 and 1.1; remove this switch"
            : null;
    }

    private static void Report(OperationAnalysisContext context, IOperation operation, string message)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, operation.Syntax.GetLocation(), message));
    }
}
