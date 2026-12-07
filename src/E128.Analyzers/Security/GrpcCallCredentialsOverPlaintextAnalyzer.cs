using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128295: Flags a gRPC channel that sends call credentials over a plaintext address.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GrpcCallCredentialsOverPlaintextAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128295";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "gRPC call credentials are sent over a plaintext channel",
        "The channel address uses http, so call credentials travel in plaintext",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "A plaintext gRPC channel sends call credentials without transport protection. " +
        "E128146 covers the TLS version, not a credential on an http address.");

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
            var channel = start.Compilation.GetTypeByMetadataName("Grpc.Net.Client.GrpcChannel");
            var channelOptions = start.Compilation.GetTypeByMetadataName(
                "Grpc.Net.Client.GrpcChannelOptions");

            if (channel is null || channelOptions is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeForAddress(nodeContext, channel, channelOptions),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeForAddress(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol channel,
        INamedTypeSymbol channelOptions)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !TypeSymbols.Matches(method.ContainingType, channel)
            || !string.Equals(method.Name, "ForAddress", StringComparison.Ordinal)
            || ResolveAddress(invocation, context.SemanticModel, context.CancellationToken) is not { } address
            || !string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
            || address.IsLoopback
            || !HasChannelCredentials(invocation, context.SemanticModel, channelOptions, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static Uri? ResolveAddress(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count is 0)
        {
            return null;
        }

        var argument = invocation.ArgumentList.Arguments[0].Expression;
        if (argument is ObjectCreationExpressionSyntax creation)
        {
            argument = FirstCreationArgument(creation);
        }

        if (argument is null)
        {
            return null;
        }

        var text = ConstantStringValue.TryResolve(
            argument,
            semanticModel,
            new HashSet<ISymbol>(SymbolEqualityComparer.Default),
            cancellationToken);

        return text is not null && Uri.TryCreate(text, UriKind.Absolute, out var uri) ? uri : null;
    }

    private static ExpressionSyntax? FirstCreationArgument(ObjectCreationExpressionSyntax creation)
    {
        return creation.ArgumentList is { Arguments.Count: > 0 } arguments
            ? arguments.Arguments[0].Expression
            : null;
    }

    private static bool HasChannelCredentials(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        INamedTypeSymbol channelOptions,
        CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count < 2)
        {
            return false;
        }

        return invocation.ArgumentList.Arguments[1].Expression is BaseObjectCreationExpressionSyntax creation
               && TypeSymbols.Matches(
                   semanticModel.GetTypeInfo(creation, cancellationToken).Type,
                   channelOptions)
               && InitializerAssignments.Assigns(creation, "Credentials");
    }
}
