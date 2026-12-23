using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

public sealed partial class UnzeroedSecretBufferAnalyzer
{
    private sealed class Source(string text, bool isEncoding, string? secretName)
    {
        internal string Text { get; } = text;

        internal bool IsEncoding { get; } = isEncoding;

        internal string? SecretName { get; } = secretName;
    }

    private static Source? DescribeSource(IOperation value, SecurityCryptoFacts facts)
    {
        if (value is not IInvocationOperation invocation)
        {
            return null;
        }

        var method = invocation.TargetMethod;
        var type = method.ContainingType;
        if (method.ReturnType is not IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Byte } || type is null)
        {
            return null;
        }

        return facts.IsTextEncodingGetBytes(method)
            ? DescribeEncoding(invocation, facts)
            : DescribeKnownSource(method, type, facts);
    }

    private static Source? DescribeKnownSource(IMethodSymbol method, INamedTypeSymbol type, SecurityCryptoFacts facts)
    {
        if (IsRandomNumberBytes(method, type, facts))
        {
            return new Source("RandomNumberGenerator.GetBytes", false, null);
        }

        if (IsPbkdf2(method, type, facts))
        {
            return new Source("Rfc2898DeriveBytes.Pbkdf2", false, null);
        }

        return IsPrivateKeyExport(method, type, facts)
            ? new Source(type.Name + "." + method.Name, false, null)
            : null;
    }

    private static bool IsRandomNumberBytes(IMethodSymbol method, INamedTypeSymbol type, SecurityCryptoFacts facts)
    {
        return method.IsStatic
            && string.Equals(method.Name, "GetBytes", StringComparison.Ordinal)
            && string.Equals(type.Name, "RandomNumberGenerator", StringComparison.Ordinal)
            && facts.IsFrameworkCryptography(type);
    }

    private static bool IsPbkdf2(IMethodSymbol method, INamedTypeSymbol type, SecurityCryptoFacts facts)
    {
        return method.IsStatic
            && string.Equals(method.Name, "Pbkdf2", StringComparison.Ordinal)
            && facts.IsRfc2898DeriveBytes(type);
    }

    private static bool IsPrivateKeyExport(IMethodSymbol method, INamedTypeSymbol type, SecurityCryptoFacts facts)
    {
        return !method.IsStatic
            && method.Name.StartsWith("Export", StringComparison.Ordinal)
            && method.Name.EndsWith("PrivateKey", StringComparison.Ordinal)
            && facts.IsFrameworkCryptography(type);
    }

    private static Source? DescribeEncoding(IInvocationOperation invocation, SecurityCryptoFacts facts)
    {
        if (!facts.IsFrameworkEncodingReceiver(invocation.Instance?.Type)
            || invocation.Arguments.Length is not 1
            || invocation.Arguments[0].Value is not { Type.SpecialType: SpecialType.System_String, ConstantValue.HasValue: false } text
            || NameOf(OperationUnwrapper.NonUserDefinedConversions(text)) is not { } name
            || !SecretNameMatcher.IsSecretName(name))
        {
            return null;
        }

        return new Source("Encoding.GetBytes of '" + name + "'", true, name);
    }

    private static string? NameOf(IOperation operation)
    {
        return operation switch
        {
            ILocalReferenceOperation local => local.Local.Name,
            IParameterReferenceOperation parameter => parameter.Parameter.Name,
            IFieldReferenceOperation field => field.Field.Name,
            IPropertyReferenceOperation property => property.Property.Name,
            _ => null,
        };
    }
}
