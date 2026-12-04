using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

/// <summary>
///     Computes the abstract factory replacement for a direct creation of a Managed or CNG
///     cryptography type. A Rijndael name maps to <c lang="csharp">Aes</c>. A parameterless
///     creation and a creation whose single argument is an RSA or DSA key size or an ECCurve
///     curve are reported. Every other argument shape is declined, so the report and the fix
///     cover the same set.
/// </summary>
internal static class CryptoFactorySuggestion
{
    private const string FactoryMemberName = "Create";

    /// <summary>
    ///     Returns the structured rewrite for the creation, or null when the analyzer reports nothing.
    /// </summary>
    internal static CryptoFactoryRewrite? ForCreation(string typeName, IObjectCreationOperation creation)
    {
        var baseName = IsRijndaelName(typeName)
            ? "Aes"
            : IsFactoryReplaceable(typeName, creation.Constructor)
                ? StripFactorySuffix(typeName)
                : null;

        return baseName is null ? null : Build(baseName, creation);
    }

    /// <summary>
    ///     Builds the diagnostic message text for a reported rewrite. The text matches the
    ///     messages this rule shipped before the helper, so no report text changes.
    /// </summary>
    internal static string Display(CryptoFactoryRewrite rewrite, IObjectCreationOperation creation)
    {
        if (rewrite.BaseTypeName.Length is 0)
        {
            return "the abstract base factory's Create()";
        }

        return rewrite.IsParameterless
            ? rewrite.BaseTypeName + "." + rewrite.FactoryMember + "()"
            : rewrite.BaseTypeName + "." + rewrite.FactoryMember + "(" + creation.Arguments[0].Value.Syntax + ")";
    }

    /// <summary>
    ///     Returns true for a Rijndael type name, which the rule maps to the <c lang="csharp">Aes</c> factory.
    /// </summary>
    internal static bool IsRijndaelName(string name)
    {
        return string.Equals(name, "Rijndael", StringComparison.Ordinal) ||
               string.Equals(name, "RijndaelManaged", StringComparison.Ordinal);
    }

    private static CryptoFactoryRewrite? Build(string baseName, IObjectCreationOperation creation)
    {
        if (creation.Arguments.Length is 0)
        {
            return new CryptoFactoryRewrite(baseName, FactoryMemberName, []);
        }

        if (creation.Arguments.Length is not 1 || creation.Arguments[0].Parameter?.Type is not { } parameterType)
        {
            return null;
        }

        return KeepsFactoryArgument(baseName, parameterType)
            ? new CryptoFactoryRewrite(baseName, FactoryMemberName, [true])
            : null;
    }

    private static bool IsFactoryReplaceable(string typeName, IMethodSymbol? constructor)
    {
        return typeName.EndsWith("Managed", StringComparison.Ordinal) ||
               (typeName.EndsWith("Cng", StringComparison.Ordinal) && !UsesCngKeyStorage(constructor));
    }

    /// <summary>
    ///     Returns true for a Cng constructor that takes a <c lang="csharp">CngKey</c> or a <c lang="csharp">CngProvider</c>.
    ///     Those constructors open a persisted or hardware-backed key, which the abstract factory cannot do.
    /// </summary>
    private static bool UsesCngKeyStorage(IMethodSymbol? constructor)
    {
        if (constructor is null)
        {
            return false;
        }

        foreach (var parameter in constructor.Parameters)
        {
            if (FipsSymbolHelpers.IsCryptographyType(parameter.Type, "CngKey") ||
                FipsSymbolHelpers.IsCryptographyType(parameter.Type, "CngProvider"))
            {
                return true;
            }
        }

        return false;
    }

    private static string StripFactorySuffix(string typeName)
    {
        if (typeName.EndsWith("Managed", StringComparison.Ordinal))
        {
            return typeName.Substring(0, typeName.Length - "Managed".Length);
        }

        if (typeName.EndsWith("Cng", StringComparison.Ordinal))
        {
            return typeName.Substring(0, typeName.Length - "Cng".Length);
        }

        return typeName;
    }

    private static bool KeepsFactoryArgument(string baseName, ITypeSymbol parameterType)
    {
        var keepsKeySize =
            (string.Equals(baseName, "RSA", StringComparison.Ordinal) ||
             string.Equals(baseName, "DSA", StringComparison.Ordinal)) &&
            parameterType.SpecialType is SpecialType.System_Int32;
        var keepsCurve =
            (string.Equals(baseName, "ECDsa", StringComparison.Ordinal) ||
             string.Equals(baseName, "ECDiffieHellman", StringComparison.Ordinal)) &&
            FipsSymbolHelpers.IsCryptographyType(parameterType, "ECCurve");

        return keepsKeySize || keepsCurve;
    }
}
