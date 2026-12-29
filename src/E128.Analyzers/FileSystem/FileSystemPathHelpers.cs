using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.FileSystem;

internal static class FileSystemPathHelpers
{
    internal static ParameterListSyntax? GetParameterList(SyntaxNode node, out SyntaxNode? body)
    {
        switch (node)
        {
            case MethodDeclarationSyntax method:
                body = method.Body ?? (SyntaxNode?)method.ExpressionBody?.Expression;
                return method.ParameterList;

            case ConstructorDeclarationSyntax ctor:
                body = ctor.Body ?? (SyntaxNode?)ctor.ExpressionBody?.Expression;
                return ctor.ParameterList;

            case RecordDeclarationSyntax { ParameterList: { } recordParams }:
                body = null;
                return recordParams;

            default:
                body = null;
                return null;
        }
    }

    internal static ImmutableHashSet<string> CollectWrittenNames(SyntaxNode body)
    {
        var names = ImmutableHashSet.CreateBuilder(StringComparer.Ordinal);
        foreach (var node in body.DescendantNodes())
        {
            if (node is IdentifierNameSyntax identifier && SyntaxWriteChecks.IsWriteTarget(identifier))
            {
                _ = names.Add(identifier.Identifier.ValueText);
            }
        }

        return names.ToImmutable();
    }

    internal static bool IsPathMethodCall(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression is MemberAccessExpressionSyntax
        {
            Expression: IdentifierNameSyntax pathType,
            Name: SimpleNameSyntax methodName
        }
               && string.Equals(pathType.Identifier.ValueText, "Path", StringComparison.Ordinal)
               && IoMethodCatalog.IsPathMethod(methodName.Identifier.ValueText);
    }

    internal static GenericNameSyntax? ExtractGenericCliType(TypeSyntax type)
    {
        if (type is GenericNameSyntax direct && IsCliTypeName(direct.Identifier.ValueText))
        {
            return direct;
        }

        return type is QualifiedNameSyntax { Right: GenericNameSyntax nested }
            && IsCliTypeName(nested.Identifier.ValueText)
            ? nested
            : null;
    }

    private static bool IsCliTypeName(string name)
    {
        return string.Equals(name, "Option", StringComparison.Ordinal)
               || string.Equals(name, "Argument", StringComparison.Ordinal);
    }

    internal static PredefinedTypeSyntax? GetCliStringTypeArg(GenericNameSyntax genericType)
    {
        var typeArgs = genericType.TypeArgumentList.Arguments;
        if (typeArgs.Count is not 1)
        {
            return null;
        }

        return typeArgs[0] is PredefinedTypeSyntax arg
            && string.Equals(arg.Keyword.ValueText, "string", StringComparison.Ordinal)
            ? arg
            : null;
    }

    internal static bool TryGetPathCliName(
        ArgumentListSyntax? argList,
        out string rawName,
        out string strippedName)
    {
        rawName = string.Empty;
        strippedName = string.Empty;

        if (argList is null || argList.Arguments.Count is 0)
        {
            return false;
        }

        if (argList.Arguments[0].Expression is not LiteralExpressionSyntax literal
            || !literal.Token.IsKind(SyntaxKind.StringLiteralToken))
        {
            return false;
        }

        rawName = literal.Token.ValueText;
        strippedName = rawName.TrimStart('-');
        return !string.IsNullOrEmpty(strippedName) && IsPathCliName(strippedName);
    }

    internal static bool IsPathCliName(string name)
    {
        return PathNamePatterns.IsPathCliName(name);
    }

    internal static (string Description, string Suggestion) GetCliSuggestion(string strippedName, string typeName)
    {
        return PathNamePatterns.Classify(strippedName) switch
        {
            PathNameKind.Directory => ("directory path", $"'{typeName}<DirectoryInfo>'"),
            PathNameKind.File => ("file path", $"'{typeName}<FileInfo>'"),
            PathNameKind.Ambiguous => ("file system path", $"'{typeName}<FileInfo>' or '{typeName}<DirectoryInfo>'"),
            _ => ("file system path", $"'{typeName}<FileInfo>' or '{typeName}<DirectoryInfo>'")
        };
    }
}
