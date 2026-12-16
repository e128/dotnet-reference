using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class RemoteQueryInterpolationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128382";

    private const string RequestUri = "requestUri";

    private const string RefitNamespace = "Refit";

    private const int MaxHoleTextLength = 40;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Remote query string built by interpolation",
        "'{0}' receives a query that interpolates the unescaped value '{1}'; escape the value for the query and the URL, or use a structured query builder",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A value interpolated into a query string can add or change query parameters. Escape the value for the query " +
        "and the URL, or use a structured query builder.");

    private static readonly ImmutableHashSet<string> RefitMethodAttributes = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetAttribute",
        "PostAttribute",
        "PutAttribute",
        "DeleteAttribute",
        "PatchAttribute",
        "HeadAttribute",
        "OptionsAttribute");

    private static readonly ImmutableHashSet<string> EscapeWords = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "Escape",
        "Escaped",
        "Encode",
        "Encoded",
        "Quote",
        "Quoted",
        "Sanitize",
        "Sanitized");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext =>
        {
            var assembly = compilationContext.Compilation.Assembly;
            compilationContext.RegisterOperationAction(context => AnalyzeInvocation(context, assembly), OperationKind.Invocation);
            compilationContext.RegisterOperationAction(context => AnalyzeCreation(context, assembly), OperationKind.ObjectCreation);
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, IAssemblySymbol assembly)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        var definition = method.ReducedFrom ?? method;

        if (IsHttpClientMember(definition, assembly))
        {
            foreach (var argument in invocation.Arguments)
            {
                if (string.Equals(argument.Parameter?.Name, RequestUri, StringComparison.Ordinal))
                {
                    CheckUrl(context, argument, "HttpClient." + method.Name, assembly);
                }
            }

            return;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter is { } parameter
                && IsRefitQueryParameter(method.OriginalDefinition, parameter.OriginalDefinition.Name)
                && FindUnescapedHole(argument.Value, requireQueryMarker: false, assembly) is { } hole)
            {
                Report(context, argument, method.ContainingType.Name + "." + method.Name, hole);
            }
        }
    }

    private static void AnalyzeCreation(OperationAnalysisContext context, IAssemblySymbol assembly)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Constructor?.ContainingType is not { } type || !IsFrameworkType(type, "System.Net.Http", "HttpRequestMessage", assembly))
        {
            return;
        }

        foreach (var argument in creation.Arguments)
        {
            if (string.Equals(argument.Parameter?.Name, RequestUri, StringComparison.Ordinal))
            {
                CheckUrl(context, argument, "HttpRequestMessage", assembly);
            }
        }
    }

    private static void CheckUrl(OperationAnalysisContext context, IArgumentOperation argument, string sink, IAssemblySymbol assembly)
    {
        if (FindUnescapedHole(argument.Value, requireQueryMarker: true, assembly) is not { } hole)
        {
            return;
        }

        Report(context, argument, sink, hole);
    }

    private static void Report(OperationAnalysisContext context, IArgumentOperation argument, string sink, IOperation hole)
    {
        var text = hole.Syntax.ToString().Trim();
        if (text.Length > MaxHoleTextLength)
        {
            text = text.Substring(0, MaxHoleTextLength) + "...";
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, argument.Value.Syntax.GetLocation(), sink, text));
    }

    private static bool IsHttpClientMember(IMethodSymbol definition, IAssemblySymbol assembly)
    {
        return IsFrameworkType(definition.ContainingType, "System.Net.Http", "HttpClient", assembly)
            || (definition.IsExtensionMethod
                && !SymbolEqualityComparer.Default.Equals(definition.ContainingAssembly, assembly)
                && FrameworkAssemblyIdentity.IsFrameworkAssembly(definition.ContainingAssembly)
                && !definition.Parameters.IsEmpty
                && IsFrameworkType(definition.Parameters[0].Type, "System.Net.Http", "HttpClient", assembly));
    }

    private static bool IsFrameworkType(ITypeSymbol? type, string namespaceName, string name, IAssemblySymbol assembly)
    {
        return type is { ContainingAssembly: { } typeAssembly, ContainingNamespace: { } containing }
            && string.Equals(type.Name, name, StringComparison.Ordinal)
            && Namespaces.Equals(containing, namespaceName)
            && !SymbolEqualityComparer.Default.Equals(typeAssembly, assembly)
            && FrameworkAssemblyIdentity.IsFrameworkAssembly(typeAssembly);
    }

    private static bool IsRefitQueryParameter(IMethodSymbol method, string parameterName)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (attribute.AttributeClass is not { ContainingNamespace: { } containing } attributeClass
                || !Namespaces.Equals(containing, RefitNamespace)
                || !RefitMethodAttributes.Contains(attributeClass.Name)
                || attribute.ConstructorArguments.Length is 0
                || attribute.ConstructorArguments[0].Value is not string path)
            {
                continue;
            }

            var query = path.IndexOf('?');
            if (query >= 0
                && (path.IndexOf("{" + parameterName + "}", query, StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf("{**" + parameterName + "}", query, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
        }

        return false;
    }
}
