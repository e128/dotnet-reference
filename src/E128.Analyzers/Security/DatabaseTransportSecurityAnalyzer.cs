using System;
using System.Collections.Immutable;
using System.Data.Common;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128347: Reports a constant database driver setting that drops TLS or skips server
///     certificate validation. Covers SqlClient <c lang="csharp">TrustServerCertificate</c> and
///     <c lang="csharp">Encrypt</c>, Npgsql <c lang="csharp">SslMode</c>, and constant connection
///     strings passed to those drivers.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DatabaseTransportSecurityAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128347";

    private const string TrustEffect =
        "accepts any server certificate, so an attacker on the network can impersonate the database server";

    private const string PlaintextEffect =
        "lets the connection run without TLS, so an attacker on the network can read or change the database traffic";

    private static readonly string[] SqlBuilderTypes =
    [
        "Microsoft.Data.SqlClient.SqlConnectionStringBuilder",
        "System.Data.SqlClient.SqlConnectionStringBuilder"
    ];

    private static readonly string[] SqlConnectionTypes =
    [
        "Microsoft.Data.SqlClient.SqlConnection",
        "System.Data.SqlClient.SqlConnection"
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Database connection without enforced TLS",
        "'{0}' {1}",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A database connection that skips TLS or certificate validation exposes its traffic and " +
        "lets an attacker impersonate the server.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static startContext =>
        {
            if (!SyntaxTokenScan.ContainsAny(
                    startContext.Compilation,
                    [
                        "ConnectionString",
                        "TrustServerCertificate",
                        "Encrypt",
                        "SslMode",
                        "SqlConnection",
                        "SqlConnectionStringBuilder",
                        "NpgsqlConnectionStringBuilder",
                    ],
                    startContext.CancellationToken))
            {
                return;
            }

            var sqlBuilders = ResolveAll(startContext.Compilation, SqlBuilderTypes);
            var sqlConnections = ResolveAll(startContext.Compilation, SqlConnectionTypes);
            var npgsqlBuilder = startContext.Compilation.GetTypeByMetadataName("Npgsql.NpgsqlConnectionStringBuilder");
            var encryptOption = startContext.Compilation.GetTypeByMetadataName(
                "Microsoft.Data.SqlClient.SqlConnectionEncryptOption");

            if (sqlBuilders.IsEmpty && npgsqlBuilder is null)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeAssignment(nodeContext, sqlBuilders, npgsqlBuilder, encryptOption),
                SyntaxKind.SimpleAssignmentExpression);
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeCreation(nodeContext, sqlBuilders, sqlConnections),
                SyntaxKind.ObjectCreationExpression);
        });
    }

    private static void AnalyzeAssignment(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> sqlBuilders,
        INamedTypeSymbol? npgsqlBuilder,
        INamedTypeSymbol? encryptOption)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;

        if (assignment.Left is not MemberAccessExpressionSyntax access
            || context.SemanticModel.GetSymbolInfo(access, context.CancellationToken).Symbol
                is not IPropertySymbol property)
        {
            return;
        }

        var receiverType = context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type;

        if (string.Equals(property.Name, "ConnectionString", StringComparison.Ordinal)
            && (Contains(sqlBuilders, receiverType) || SymbolEqualityComparer.Default.Equals(receiverType, npgsqlBuilder)))
        {
            ReportConnectionString(context, assignment.Right);
            return;
        }

        if (Contains(sqlBuilders, receiverType))
        {
            AnalyzeSqlBuilderAssignment(context, assignment, property, sqlBuilders, encryptOption);
            return;
        }

        if (!SymbolEqualityComparer.Default.Equals(receiverType, npgsqlBuilder)
            || !string.Equals(property.Name, "SslMode", StringComparison.Ordinal))
        {
            return;
        }

        AnalyzeNpgsqlAssignment(context, assignment);
    }

    private static void AnalyzeSqlBuilderAssignment(
        SyntaxNodeAnalysisContext context,
        AssignmentExpressionSyntax assignment,
        IPropertySymbol property,
        ImmutableArray<INamedTypeSymbol> sqlBuilders,
        INamedTypeSymbol? encryptOption)
    {
        if (string.Equals(property.Name, "TrustServerCertificate", StringComparison.Ordinal)
            && IsTrue(assignment.Right, context)
            && !HasStrictEncrypt(assignment, sqlBuilders, encryptOption, context))
        {
            Report(context, assignment, "TrustServerCertificate = true", TrustEffect);
            return;
        }

        if (!string.Equals(property.Name, "Encrypt", StringComparison.Ordinal)
            || IsWeakEncrypt(assignment.Right, encryptOption, context) is not { } setting)
        {
            return;
        }

        Report(context, assignment, "Encrypt = " + setting, PlaintextEffect);
    }

    private static void AnalyzeNpgsqlAssignment(
        SyntaxNodeAnalysisContext context,
        AssignmentExpressionSyntax assignment)
    {
        if (WeakSslMode(assignment.Right, context) is not { } mode)
        {
            return;
        }

        Report(
            context,
            assignment,
            "SslMode = " + mode,
            string.Equals(mode, "Npgsql.SslMode.Require", StringComparison.Ordinal) ? TrustEffect : PlaintextEffect);
    }

    private static void AnalyzeCreation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> sqlBuilders,
        ImmutableArray<INamedTypeSymbol> sqlConnections)
    {
        var creation = (ObjectCreationExpressionSyntax)context.Node;

        if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is not { } created
            || !(Contains(sqlBuilders, created) || Contains(sqlConnections, created))
            || creation.ArgumentList is null
            || context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol
                is not IMethodSymbol method)
        {
            return;
        }

        for (var i = 0; i < creation.ArgumentList.Arguments.Count && i < method.Parameters.Length; i++)
        {
            if (string.Equals(method.Parameters[i].Name, "connectionString", StringComparison.Ordinal))
            {
                ReportConnectionString(context, creation.ArgumentList.Arguments[i].Expression);
            }
        }
    }

    private static void ReportConnectionString(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
    {
        if (context.SemanticModel.GetConstantValue(expression, context.CancellationToken) is not
            { HasValue: true, Value: string text }
            || Parse(text) is not { } settings)
        {
            return;
        }

        var encrypt = Value(settings, "encrypt") ?? Value(settings, "use encryption for data");
        var trust = Value(settings, "trustservercertificate") ?? Value(settings, "trust server certificate");

        ReportPlaintextEncrypt(context, expression, encrypt);
        ReportTrustedCertificate(context, expression, encrypt, trust);
    }

    private static void ReportPlaintextEncrypt(
        SyntaxNodeAnalysisContext context,
        ExpressionSyntax expression,
        string? encrypt)
    {
        if (encrypt is null || !IsAny(encrypt, "false", "no", "optional"))
        {
            return;
        }

        Report(context, expression, "Encrypt=" + encrypt, PlaintextEffect);
    }

    private static void ReportTrustedCertificate(
        SyntaxNodeAnalysisContext context,
        ExpressionSyntax expression,
        string? encrypt,
        string? trust)
    {
        if (trust is null || !IsAny(trust, "true", "yes") || IsStrictEncrypt(encrypt))
        {
            return;
        }

        Report(context, expression, "TrustServerCertificate=" + trust, TrustEffect);
    }

    private static bool IsStrictEncrypt(string? encrypt)
    {
        return encrypt is not null && IsAny(encrypt, "strict");
    }

    private static bool HasStrictEncrypt(
        AssignmentExpressionSyntax assignment,
        ImmutableArray<INamedTypeSymbol> sqlBuilders,
        INamedTypeSymbol? encryptOption,
        SyntaxNodeAnalysisContext context)
    {
        var scope = assignment.FirstAncestorOrSelf<SyntaxNode>(static node =>
            node is InitializerExpressionSyntax or BlockSyntax or ObjectCreationExpressionSyntax);

        if (scope is null)
        {
            return false;
        }

        foreach (var candidate in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (candidate.Left is MemberAccessExpressionSyntax access
                && string.Equals(access.Name.Identifier.ValueText, "Encrypt", StringComparison.Ordinal)
                && Contains(sqlBuilders, context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type)
                && IsStrict(candidate.Right, encryptOption, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsStrict(
        ExpressionSyntax expression,
        INamedTypeSymbol? encryptOption,
        SyntaxNodeAnalysisContext context)
    {
        return expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "Strict", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   context.SemanticModel.GetSymbolInfo(access.Expression, context.CancellationToken).Symbol,
                   encryptOption);
    }

    private static string? IsWeakEncrypt(
        ExpressionSyntax expression,
        INamedTypeSymbol? encryptOption,
        SyntaxNodeAnalysisContext context)
    {
        if (IsFalse(expression, context))
        {
            return "false";
        }

        return expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, "Optional", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   context.SemanticModel.GetSymbolInfo(access.Expression, context.CancellationToken).Symbol,
                   encryptOption)
            ? "SqlConnectionEncryptOption.Optional"
            : null;
    }

    private static string? WeakSslMode(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol;
        if (symbol is not IFieldSymbol { ContainingType: { TypeKind: TypeKind.Enum } type } field
            || !string.Equals(type.ToDisplayString(), "Npgsql.SslMode", StringComparison.Ordinal))
        {
            return null;
        }

        return string.Equals(field.Name, "Disable", StringComparison.Ordinal)
               || string.Equals(field.Name, "Allow", StringComparison.Ordinal)
               || string.Equals(field.Name, "Prefer", StringComparison.Ordinal)
               || string.Equals(field.Name, "Require", StringComparison.Ordinal)
            ? "Npgsql.SslMode." + field.Name
            : null;
    }

    private static bool IsTrue(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetConstantValue(expression, context.CancellationToken)
            is { HasValue: true, Value: true };
    }

    private static bool IsFalse(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetConstantValue(expression, context.CancellationToken)
            is { HasValue: true, Value: false };
    }

    private static DbConnectionStringBuilder? Parse(string text)
    {
        try
        {
            return new DbConnectionStringBuilder { ConnectionString = text };
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string? Value(DbConnectionStringBuilder settings, string key)
    {
        return settings.TryGetValue(key, out var value) && value is string text ? text.Trim() : null;
    }

    private static bool IsAny(string value, params string[] options)
    {
        return Array.Exists(options, option => string.Equals(option, value, StringComparison.OrdinalIgnoreCase));
    }

    private static ImmutableArray<INamedTypeSymbol> ResolveAll(Compilation compilation, string[] names)
    {
        var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var name in names)
        {
            if (compilation.GetTypeByMetadataName(name) is { } type)
            {
                builder.Add(type);
            }
        }

        return builder.ToImmutable();
    }

    private static bool Contains(ImmutableArray<INamedTypeSymbol> types, ITypeSymbol? type)
    {
        foreach (var candidate in types)
        {
            if (SymbolEqualityComparer.Default.Equals(candidate, type))
            {
                return true;
            }
        }

        return false;
    }

    private static void Report(
        SyntaxNodeAnalysisContext context,
        SyntaxNode node,
        string setting,
        string effect)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation(), setting, effect));
    }
}
