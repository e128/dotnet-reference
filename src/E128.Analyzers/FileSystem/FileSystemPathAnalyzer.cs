using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.FileSystem;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FileSystemPathAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128001";

    internal const string SuggestedTypeKey = "SuggestedType";
    internal const string SuggestedFileInfo = "FileInfo";
    internal const string SuggestedDirectoryInfo = "DirectoryInfo";
    internal const string SuggestedAmbiguous = "Ambiguous";

    private static readonly ImmutableDictionary<string, string?> FileInfoProperties =
        ImmutableDictionary<string, string?>.Empty.Add(SuggestedTypeKey, SuggestedFileInfo);

    private static readonly ImmutableDictionary<string, string?> DirectoryInfoProperties =
        ImmutableDictionary<string, string?>.Empty.Add(SuggestedTypeKey, SuggestedDirectoryInfo);

    private static readonly ImmutableDictionary<string, string?> AmbiguousProperties =
        ImmutableDictionary<string, string?>.Empty.Add(SuggestedTypeKey, SuggestedAmbiguous);

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use FileInfo or DirectoryInfo instead of string for file system paths",
        "Parameter '{0}' appears to represent a {1}. Consider using '{2}' instead of 'string'.",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true);

    private static readonly DiagnosticDescriptor OptionRule = new(
        DiagnosticId,
        "Use Option<FileInfo> or Option<DirectoryInfo> instead of Option<string> for file system path options",
        "Option '{0}' appears to represent a {1}. Consider using {2} instead of 'Option<string>'.",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true);

    private static readonly DiagnosticDescriptor ArgumentRule = new(
        DiagnosticId,
        "Use Argument<FileInfo> or Argument<DirectoryInfo> instead of Argument<string> for file system path arguments",
        "Argument '{0}' appears to represent a {1}. Consider using {2} instead of 'Argument<string>'.",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, OptionRule, ArgumentRule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeNode, SyntaxKind.MethodDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeNode, SyntaxKind.ConstructorDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeNode, SyntaxKind.RecordDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeOptionCreation, SyntaxKind.ObjectCreationExpression);
    }

    private static void AnalyzeNode(SyntaxNodeAnalysisContext context)
    {
        var paramList = FileSystemPathHelpers.GetParameterList(context.Node, out var body);
        if (paramList is null)
        {
            return;
        }

        var stringParameters = new List<ParameterSyntax>();
        foreach (var param in paramList.Parameters)
        {
            if (param.Type is PredefinedTypeSyntax predefined
                && string.Equals(predefined.Keyword.ValueText, "string", StringComparison.Ordinal))
            {
                stringParameters.Add(param);
            }
        }

        if (stringParameters.Count is 0 || HasFixedSignature(context))
        {
            return;
        }

        if (body is null)
        {
            ReportForBodyless(context, stringParameters);
            return;
        }

        if (body is BlockSyntax { Statements.Count: 0 })
        {
            ReportNamePatternMatches(context, stringParameters);
            return;
        }

        ReportUseSiteMatches(context, body, stringParameters);
    }

    private static void ReportUseSiteMatches(
        SyntaxNodeAnalysisContext context,
        SyntaxNode body,
        List<ParameterSyntax> stringParameters)
    {
        var localRoots = CollectLocalRoots(body);
        var sites = CollectIoSites(context, body);

        foreach (var param in stringParameters)
        {
            var name = param.Identifier.ValueText;
            if (FindSiteForParameter(name, localRoots, sites) is not { } useSite)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule,
                param.Identifier.GetLocation(),
                PropertiesForSuggestedType(useSite.Suggestion),
                name,
                Describe(useSite.Suggestion),
                TypeName(useSite.Suggestion)));
        }
    }

    private static bool HasFixedSignature(SyntaxNodeAnalysisContext context)
    {
        return context.Node is MethodDeclarationSyntax method
               && context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken) is { } symbol
               && (symbol.IsOverride || InterfaceMembers.Implements(symbol));
    }

    private static void ReportForBodyless(
        SyntaxNodeAnalysisContext context,
        List<ParameterSyntax> stringParameters)
    {
        if (context.Node is not RecordDeclarationSyntax)
        {
            return;
        }

        ReportNamePatternMatches(context, stringParameters);
    }

    private static void ReportNamePatternMatches(
        SyntaxNodeAnalysisContext context,
        List<ParameterSyntax> stringParameters)
    {
        foreach (var param in stringParameters)
        {
            var name = param.Identifier.ValueText;
            if (PathNamePatterns.IsPathName(name))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule,
                    param.Identifier.GetLocation(),
                    AmbiguousProperties,
                    name, "file system path", "FileInfo' or 'DirectoryInfo"));
            }
        }
    }

    private static Dictionary<string, HashSet<string>> CollectLocalRoots(SyntaxNode body)
    {
        var roots = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var pathCalls = new List<(string Local, string Source)>();
        var writtenNames = FileSystemPathHelpers.CollectWrittenNames(body);

        foreach (var node in body.DescendantNodes())
        {
            if (node is not LocalDeclarationStatementSyntax statement)
            {
                continue;
            }

            foreach (var variable in statement.Declaration.Variables)
            {
                CollectVariableRoots(variable, writtenNames, roots, pathCalls);
            }
        }

        bool changed;
        do
        {
            changed = false;
            foreach (var (local, source) in pathCalls)
            {
                if (!roots.TryGetValue(source, out var sourceRoots))
                {
                    continue;
                }

                foreach (var root in sourceRoots)
                {
                    if (AddRoot(roots, local, root))
                    {
                        changed = true;
                    }
                }
            }
        }
        while (changed);

        return roots;
    }

    private static void CollectVariableRoots(
        VariableDeclaratorSyntax variable,
        ImmutableHashSet<string> writtenNames,
        Dictionary<string, HashSet<string>> roots,
        List<(string Local, string Source)> pathCalls)
    {
        var localName = variable.Identifier.ValueText;
        if (writtenNames.Contains(localName))
        {
            return;
        }

        var rhs = variable.Initializer?.Value;

        if (rhs is IdentifierNameSyntax id)
        {
            _ = AddRoot(roots, localName, id.Identifier.ValueText);
        }
        else if (rhs is InvocationExpressionSyntax init
                 && FileSystemPathHelpers.IsPathMethodCall(init)
                 && init.ArgumentList.Arguments.Count > 0
                 && init.ArgumentList.Arguments[0].Expression is IdentifierNameSyntax source)
        {
            _ = AddRoot(roots, localName, source.Identifier.ValueText);
            pathCalls.Add((localName, source.Identifier.ValueText));
        }
    }

    private static bool AddRoot(Dictionary<string, HashSet<string>> roots, string local, string root)
    {
        if (!roots.TryGetValue(local, out var set))
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            roots[local] = set;
        }

        return set.Add(root);
    }

    private static List<(string ArgName, SuggestedType Suggestion, bool IsConstructor)> CollectIoSites(
        SyntaxNodeAnalysisContext context,
        SyntaxNode body)
    {
        var sites = new List<(string ArgName, SuggestedType Suggestion, bool IsConstructor)>();

        foreach (var node in body.DescendantNodes())
        {
            var site = node switch
            {
                InvocationExpressionSyntax invocation => GetInvocationSite(context, invocation),
                ObjectCreationExpressionSyntax creation => GetCreationSite(context, creation),
                _ => null
            };

            if (site is { } found)
            {
                sites.Add(found);
            }
        }

        return sites;
    }

    private static (string ArgName, SuggestedType Suggestion, bool IsConstructor)? FindSiteForParameter(
        string paramName,
        Dictionary<string, HashSet<string>> localRoots,
        List<(string ArgName, SuggestedType Suggestion, bool IsConstructor)> sites)
    {
        foreach (var site in sites)
        {
            if (site.IsConstructor
                && (string.Equals(site.ArgName, paramName, StringComparison.Ordinal)
                    || (localRoots.TryGetValue(site.ArgName, out var roots) && roots.Contains(paramName))))
            {
                return site;
            }
        }

        return null;
    }

    private static (string ArgName, SuggestedType Suggestion, bool IsConstructor)? GetInvocationSite(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess
            || memberAccess.Expression is not IdentifierNameSyntax classId
            || !IoMethodCatalog.TryGetMethodInfo(
                classId.Identifier.ValueText,
                memberAccess.Name.Identifier.ValueText,
                out var info))
        {
            return null;
        }

        var args = invocation.ArgumentList.Arguments;
        if (info.ArgIndex >= args.Count || args[info.ArgIndex].Expression is not IdentifierNameSyntax argId)
        {
            return null;
        }

        var symbolInfo = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken);
        var isSystemIo = symbolInfo.Symbol is IMethodSymbol methodSymbol
                         && Namespaces.Equals(methodSymbol.ContainingType?.ContainingNamespace, "System.IO");

        return isSystemIo ? ToSite(argId.Identifier.ValueText, info.Suggestion, isConstructor: false) : null;
    }

    private static (string ArgName, SuggestedType Suggestion, bool IsConstructor) ToSite(
        string argName,
        SuggestedType suggestion,
        bool isConstructor)
    {
        return (argName, suggestion, isConstructor);
    }

    private static (string ArgName, SuggestedType Suggestion, bool IsConstructor)? GetCreationSite(
        SyntaxNodeAnalysisContext context,
        ObjectCreationExpressionSyntax creation)
    {
        if (creation.Type is not IdentifierNameSyntax typeId)
        {
            return null;
        }

        if (!IoMethodCatalog.TryGetConstructorInfo(typeId.Identifier.ValueText, out var suggestion))
        {
            return null;
        }

        var argList = creation.ArgumentList;
        if (argList is null || argList.Arguments.Count is 0)
        {
            return null;
        }

        if (argList.Arguments[0].Expression is not IdentifierNameSyntax argId)
        {
            return null;
        }

        var symbolInfo = context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken);
        var isSystemIo = symbolInfo.Symbol is IMethodSymbol ctorSymbol
                         && Namespaces.Equals(ctorSymbol.ContainingType?.ContainingNamespace, "System.IO");

        return isSystemIo ? ToSite(argId.Identifier.ValueText, suggestion, isConstructor: true) : null;
    }

    private static void AnalyzeOptionCreation(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not ObjectCreationExpressionSyntax creation)
        {
            return;
        }

        var genericType = FileSystemPathHelpers.ExtractGenericCliType(creation.Type);
        if (genericType is null)
        {
            return;
        }

        var typeName = genericType.Identifier.ValueText;

        var stringTypeArg = FileSystemPathHelpers.GetCliStringTypeArg(genericType);
        if (stringTypeArg is null)
        {
            return;
        }

        if (!FileSystemPathHelpers.TryGetPathCliName(creation.ArgumentList, out var rawName, out var strippedName))
        {
            return;
        }

        var rule = string.Equals(typeName, "Argument", StringComparison.Ordinal) ? ArgumentRule : OptionRule;
        var (description, suggestion) = FileSystemPathHelpers.GetCliSuggestion(strippedName, typeName);
        var properties = string.Equals(description, "file path", StringComparison.Ordinal)
            ? FileInfoProperties
            : DirectoryInfoProperties;
        context.ReportDiagnostic(Diagnostic.Create(rule,
            stringTypeArg.GetLocation(),
            properties,
            rawName, description, suggestion));
    }

    private static ImmutableDictionary<string, string?> PropertiesForSuggestedType(SuggestedType suggestion)
    {
        return suggestion is SuggestedType.FileInfo ? FileInfoProperties : DirectoryInfoProperties;
    }

    private static string Describe(SuggestedType suggestion)
    {
        return suggestion is SuggestedType.FileInfo ? "file path" : "directory path";
    }

    private static string TypeName(SuggestedType suggestion)
    {
        return suggestion is SuggestedType.FileInfo ? SuggestedFileInfo : SuggestedDirectoryInfo;
    }
}
