using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

internal static class CacheFileAtomicWriteText
{
    internal static string BuildWriteArguments(InvocationExpressionSyntax invocation, string tempName)
    {
        var arguments = new StringBuilder();
        _ = arguments.Append(tempName).Append(".FullName");
        for (var index = 1; index < invocation.ArgumentList.Arguments.Count; index++)
        {
            _ = arguments.Append(", ").Append(invocation.ArgumentList.Arguments[index].ToString());
        }

        return arguments.ToString();
    }

    internal static string BuildBlock(string pathText, string tempName, string writeStatement)
    {
        var builder = new StringBuilder();
        _ = builder.AppendLine("{");
        AppendTempDeclaration(builder, "    ", pathText, tempName);
        _ = builder.AppendLine("    try");
        _ = builder.AppendLine("    {");
        _ = builder.Append("        ").AppendLine(writeStatement);
        AppendMoveAndCleanup(builder, pathText, tempName, "        ");
        return builder.ToString();
    }

    internal static string BuildCreateBlock(
        string pathText,
        string tempName,
        string usingPrefix,
        string declarationText,
        IEnumerable<string> innerStatements)
    {
        var builder = new StringBuilder();
        _ = builder.AppendLine("{");
        AppendTempDeclaration(builder, "    ", pathText, tempName);
        _ = builder.AppendLine("    try");
        _ = builder.AppendLine("    {");
        _ = builder.Append("        ").Append(usingPrefix).Append(" (").Append(declarationText).AppendLine(")");
        _ = builder.AppendLine("        {");
        AppendInnerStatements(builder, innerStatements);
        _ = builder.AppendLine("        }");
        _ = builder.AppendLine();
        AppendMoveAndCleanup(builder, pathText, tempName, "        ");
        return builder.ToString();
    }

    internal static StatementSyntax ParseBlock(
        string text,
        StatementSyntax leadingSource,
        StatementSyntax trailingSource)
    {
        return SyntaxFactory
            .ParseStatement(text)
            .WithLeadingTrivia(leadingSource.GetLeadingTrivia())
            .WithTrailingTrivia(trailingSource.GetTrailingTrivia())
            .WithAdditionalAnnotations(Formatter.Annotation);
    }

    private static void AppendTempDeclaration(
        StringBuilder builder,
        string indent,
        string pathText,
        string tempName)
    {
        _ = builder.Append(indent)
            .Append("var ")
            .Append(tempName)
            .Append(" = new FileInfo($\"{")
            .Append(pathText)
            .AppendLine("}.{Path.GetRandomFileName()}.tmp\");");
    }

    private static void AppendInnerStatements(
        StringBuilder builder,
        IEnumerable<string> innerStatements)
    {
        foreach (var statement in innerStatements)
        {
            foreach (var line in statement.Split('\n'))
            {
                var trimmed = line.TrimEnd('\r').Trim();
                if (trimmed.Length is 0)
                {
                    continue;
                }

                _ = builder.Append("            ").AppendLine(trimmed);
            }
        }
    }

    private static void AppendMoveAndCleanup(
        StringBuilder builder,
        string pathText,
        string tempName,
        string indent)
    {
        _ = builder.Append(indent)
            .Append("File.Move(")
            .Append(tempName)
            .Append(".FullName, ")
            .Append(pathText)
            .AppendLine(", overwrite: true);");
        _ = builder.AppendLine("    }");
        _ = builder.AppendLine("    finally");
        _ = builder.AppendLine("    {");
        _ = builder.AppendLine("        try");
        _ = builder.AppendLine("        {");
        _ = builder.Append("            File.Delete(").Append(tempName).AppendLine(".FullName);");
        _ = builder.AppendLine("        }");
        _ = builder.AppendLine("        catch (IOException)");
        _ = builder.AppendLine("        {");
        _ = builder.AppendLine("        }");
        _ = builder.AppendLine("    }");
        _ = builder.Append('}');
    }
}
