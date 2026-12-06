using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Threading;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Security;

/// <summary>
///     E128256: A logger call passes a local filesystem path. A log entry outlives the
///     request and reaches every reader of the log store, so the path leaks the local
///     directory layout. Log the file name or an identifier instead.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LogPathLeakAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128256";

    internal const string FullNamePropertyName = "FullName";

    internal const string NamePropertyName = "Name";

    internal const string FixablePropertyName = "Fixable";

    private const string LoggerExtensionsMetadataName = "Microsoft.Extensions.Logging.LoggerExtensions";

    private const string LoggerMetadataName = "Microsoft.Extensions.Logging.ILogger";

    private const string LoggerMessageAttributeName = "Microsoft.Extensions.Logging.LoggerMessageAttribute";

    private const string FileSystemInfoMetadataName = "System.IO.FileSystemInfo";

    private const string PathMetadataName = "System.IO.Path";

    private const string GetFullPathName = "GetFullPath";

    private static readonly string[] SanitizingPathMethods =
    [
        "GetFileName",
        "GetFileNameWithoutExtension",
        "GetRelativePath",
        "GetExtension",
    ];

    private static readonly ImmutableDictionary<string, string?> FixableProperties =
        ImmutableDictionary<string, string?>.Empty.Add(FixablePropertyName, "true");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid logging a local filesystem path",
        "Logger call passes '{0}', a local filesystem path: log the file name or an identifier instead",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A log entry outlives the request and reaches every reader of the log store. A full path leaks the local directory layout. Log the file name or an identifier instead.");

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
            if (XunitTestHelper.IsTestCompilation(start.Compilation, start.CancellationToken))
            {
                return;
            }

            var loggerExtensions = start.Compilation.GetTypeByMetadataName(LoggerExtensionsMetadataName);
            var logger = start.Compilation.GetTypeByMetadataName(LoggerMetadataName);

            if (loggerExtensions is null && logger is null)
            {
                return;
            }

            var fileSystemInfo = start.Compilation.GetTypeByMetadataName(FileSystemInfoMetadataName);
            var path = start.Compilation.GetTypeByMetadataName(PathMetadataName);
            var loggerMessageAttribute = start.Compilation.GetTypeByMetadataName(LoggerMessageAttributeName);

            var scan = new PathScan(fileSystemInfo, path);

            start.RegisterSyntaxNodeAction(
                node => Analyze(node, loggerExtensions, logger, loggerMessageAttribute, scan),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? loggerExtensions,
        INamedTypeSymbol? logger,
        INamedTypeSymbol? loggerMessageAttribute,
        PathScan scan)
    {
        if (context.Node is not InvocationExpressionSyntax syntax
            || context.SemanticModel.GetSymbolInfo(syntax, context.CancellationToken).Symbol is not IMethodSymbol method
            || !IsLoggerCall(method, loggerExtensions, logger, loggerMessageAttribute))
        {
            return;
        }

        ScanLeaks(context, syntax, scan, staged: false);
        ScanStagedLocals(context, syntax, scan);
    }

    private static void ScanLeaks(
        SyntaxNodeAnalysisContext context,
        SyntaxNode scanRoot,
        PathScan scan,
        bool staged)
    {
        foreach (var node in scanRoot.DescendantNodesAndSelf())
        {
            if (IsInsideNameOf(node) || IsInsideSanitizer(node, scanRoot, context, scan.Path))
            {
                continue;
            }

            if (FindLeak(node, scanRoot, staged, context, scan) is { } leak)
            {
                Report(context, leak.Node, scan, staged, leak.Fixable);
            }
        }
    }

    private static (SyntaxNode Node, bool Fixable)? FindLeak(
        SyntaxNode node,
        SyntaxNode scanRoot,
        bool staged,
        SyntaxNodeAnalysisContext context,
        PathScan scan)
    {
        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;

        if (node is MemberAccessExpressionSyntax access
            && IsFullPathProperty(access, model, scan.FileSystemInfo, cancellationToken))
        {
            return (access, IsDirect(access, scanRoot));
        }

        if (node is InvocationExpressionSyntax invocation
            && (IsGetFullPath(invocation, model, scan.Path, cancellationToken)
                || IsFileSystemInfoToString(invocation, model, scan.FileSystemInfo, cancellationToken)))
        {
            return (invocation, false);
        }

        return PassedFileSystemInfo(node, scanRoot, staged, context, scan.FileSystemInfo) is { } passed
            ? (passed, false)
            : null;
    }

    private static void Report(
        SyntaxNodeAnalysisContext context,
        SyntaxNode node,
        PathScan scan,
        bool staged,
        bool fixable)
    {
        if (staged && !scan.Reported.TryAdd((node.SyntaxTree, node.Span), 0))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            node.GetLocation(),
            fixable && !staged ? FixableProperties : null,
            node.ToString()));
    }

    private static ExpressionSyntax? PassedFileSystemInfo(
        SyntaxNode node,
        SyntaxNode scanRoot,
        bool staged,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? fileSystemInfo)
    {
        var expression = node switch
        {
            ArgumentSyntax argument when !staged && ReferenceEquals(argument.Parent?.Parent, scanRoot) => argument.Expression,
            InterpolationSyntax interpolation when IsDirect(interpolation, scanRoot) => interpolation.Expression,
            _ => null,
        };

        return expression is not null
               && fileSystemInfo is not null
               && TypeSymbols.DerivesFrom(
                   context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type,
                   fileSystemInfo)
            ? expression
            : null;
    }

    private static bool IsDirect(SyntaxNode node, SyntaxNode scanRoot)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ReferenceEquals(ancestor, scanRoot))
            {
                return true;
            }

            if (ancestor is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsInsideSanitizer(
        SyntaxNode node,
        SyntaxNode scanRoot,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? path)
    {
        if (path is null)
        {
            return false;
        }

        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is InvocationExpressionSyntax invocation
                && context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method
                && SymbolEqualityComparer.Default.Equals(method.ContainingType, path)
                && Array.IndexOf(SanitizingPathMethods, method.Name) >= 0)
            {
                return true;
            }

            if (ReferenceEquals(ancestor, scanRoot))
            {
                break;
            }
        }

        return false;
    }

    private static VariableDeclaratorSyntax? FindDeclarator(
        ILocalSymbol local,
        SyntaxNode syntax,
        CancellationToken cancellationToken)
    {
        foreach (var reference in local.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax candidate
                && ReferenceEquals(candidate.SyntaxTree, syntax.SyntaxTree))
            {
                return candidate;
            }
        }

        return null;
    }

    private static void ScanStagedLocals(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax syntax,
        PathScan scan)
    {
        foreach (var argument in syntax.ArgumentList.Arguments)
        {
            if (ExpressionUnwrapper.Parentheses(argument.Expression) is not IdentifierNameSyntax identifier
                || context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol is not ILocalSymbol local)
            {
                continue;
            }

            var declarator = FindDeclarator(local, syntax, context.CancellationToken);

            if (declarator?.Initializer?.Value is { } initializer
                && !syntax.Span.Contains(initializer.Span))
            {
                ScanLeaks(context, initializer, scan, staged: true);
            }
        }
    }

    private static bool IsInsideNameOf(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is InvocationExpressionSyntax invocation
                && invocation.Expression is IdentifierNameSyntax identifier
                && string.Equals(identifier.Identifier.ValueText, "nameof", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsLoggerCall(
        IMethodSymbol method,
        INamedTypeSymbol? loggerExtensions,
        INamedTypeSymbol? logger,
        INamedTypeSymbol? loggerMessageAttribute)
    {
        if (HasLoggerMessageAttribute(method, loggerMessageAttribute))
        {
            return true;
        }

        var containingType = method.ContainingType;

        return (loggerExtensions is not null
                && SymbolEqualityComparer.Default.Equals(containingType, loggerExtensions))
               || (logger is not null
                   && SymbolEqualityComparer.Default.Equals(containingType, logger));
    }

    private static bool HasLoggerMessageAttribute(
        IMethodSymbol method,
        INamedTypeSymbol? loggerMessageAttribute)
    {
        if (loggerMessageAttribute is null)
        {
            return false;
        }

        return HasAttribute(method, loggerMessageAttribute)
               || (method.PartialDefinitionPart is { } definition
                   && HasAttribute(definition, loggerMessageAttribute))
               || (method.PartialImplementationPart is { } implementation
                   && HasAttribute(implementation, loggerMessageAttribute));
    }

    private static bool HasAttribute(IMethodSymbol method, INamedTypeSymbol attributeType)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class PathScan(INamedTypeSymbol? fileSystemInfo, INamedTypeSymbol? path)
    {
        internal INamedTypeSymbol? FileSystemInfo { get; } = fileSystemInfo;

        internal INamedTypeSymbol? Path { get; } = path;

        internal ConcurrentDictionary<(SyntaxTree Tree, TextSpan Span), byte> Reported { get; } = new();
    }

    private static bool IsFileSystemInfoToString(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol? fileSystemInfo,
        CancellationToken cancellationToken)
    {
        return invocation.ArgumentList.Arguments.Count is 0
               && invocation.Expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "ToString", StringComparison.Ordinal)
               && fileSystemInfo is not null
               && TypeSymbols.DerivesFrom(
                   model.GetTypeInfo(access.Expression, cancellationToken).Type,
                   fileSystemInfo);
    }

    private static bool IsFullPathProperty(
        MemberAccessExpressionSyntax access,
        SemanticModel model,
        INamedTypeSymbol? fileSystemInfo,
        CancellationToken cancellationToken)
    {
        return string.Equals(access.Name.Identifier.ValueText, FullNamePropertyName, StringComparison.Ordinal)
               && model.GetSymbolInfo(access, cancellationToken).Symbol is IPropertySymbol property
               && fileSystemInfo is not null
               && TypeSymbols.DerivesFrom(property.ContainingType, fileSystemInfo);
    }

    private static bool IsGetFullPath(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        INamedTypeSymbol? path,
        CancellationToken cancellationToken)
    {
        return model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, GetFullPathName, StringComparison.Ordinal)
               && path is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, path);
    }
}
