using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128033: Detects Options classes passed to <c lang="csharp">.Bind(config.GetSection(...))</c>
///     that have <c lang="csharp">init</c>-only property accessors instead of <c lang="csharp">set</c>.
///     The rule enforces a convention: options types bound from configuration keep mutable
///     <c lang="csharp">set</c> properties.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OptionsBindInitAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128033";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Options type bound from configuration has init-only property",
        "Property '{0}' on bind-target '{1}' uses 'init'. Options types bound from configuration use 'set' by convention.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Options classes bound via .Bind(config.GetSection(...)) use 'set' accessors by convention. " +
        "A mutable options type lets post-configure code, tests, and reload handlers assign properties " +
        "after construction. This rule reports the convention. It does not report a binder failure.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        var optionsBuilderType = context.Compilation.GetTypeByMetadataName(
            "Microsoft.Extensions.Options.OptionsBuilder`1");

        if (optionsBuilderType is null)
        {
            return;
        }

        var reported = new ConcurrentDictionary<ISymbol, bool>(SymbolEqualityComparer.Default);

        context.RegisterSyntaxNodeAction(
            ctx => AnalyzeInvocation(ctx, optionsBuilderType, reported),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol optionsBuilderType,
        ConcurrentDictionary<ISymbol, bool> reported)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (!IsBindCall(invocation) || ReceiverOf(invocation) is not { } receiver)
        {
            return;
        }

        if (context.SemanticModel.GetTypeInfo(receiver, context.CancellationToken).Type
            is not INamedTypeSymbol receiverType)
        {
            return;
        }

        if (!SymbolEqualityComparer.Default.Equals(receiverType.OriginalDefinition, optionsBuilderType)
            || !receiverType.IsGenericType
            || receiverType.TypeArguments.Length is not 1
            || receiverType.TypeArguments[0] is not INamedTypeSymbol targetType)
        {
            return;
        }

        if (!reported.TryAdd(targetType, true))
        {
            return;
        }

        ReportInitProperties(context, targetType);
    }

    private static bool IsBindCall(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => IsBindName(memberAccess.Name.Identifier.ValueText),
            MemberBindingExpressionSyntax binding => IsBindName(binding.Name.Identifier.ValueText),
            _ => false
        };
    }

    private static bool IsBindName(string name)
    {
        return string.Equals(name, "Bind", StringComparison.Ordinal)
               || string.Equals(name, "BindConfiguration", StringComparison.Ordinal);
    }

    private static ExpressionSyntax? ReceiverOf(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Expression,
            MemberBindingExpressionSyntax => ConditionalReceiver(invocation),
            _ => null
        };
    }

    private static ExpressionSyntax? ConditionalReceiver(InvocationExpressionSyntax invocation)
    {
        SyntaxNode current = invocation;

        while (current.Parent is MemberAccessExpressionSyntax member && ReferenceEquals(member.Expression, current)
               || current.Parent is InvocationExpressionSyntax call && ReferenceEquals(call.Expression, current))
        {
            current = current.Parent;
        }

        return current.Parent is ConditionalAccessExpressionSyntax conditional
               && ReferenceEquals(conditional.WhenNotNull, current)
            ? conditional.Expression
            : null;
    }

    private static void ReportInitProperties(SyntaxNodeAnalysisContext context, INamedTypeSymbol type)
    {
        var properties = type.GetMembers()
            .OfType<IPropertySymbol>()
            .Where(static p => p.SetMethod is { IsInitOnly: true });

        foreach (var prop in properties)
        {
            foreach (var syntaxRef in prop.SetMethod!.DeclaringSyntaxReferences)
            {
                if (syntaxRef.GetSyntax(context.CancellationToken) is not AccessorDeclarationSyntax accessor)
                {
                    continue;
                }

                var location = context.Compilation.ContainsSyntaxTree(accessor.SyntaxTree)
                    ? accessor.Keyword.GetLocation()
                    : context.Node.GetLocation();

                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    location,
                    prop.Name,
                    type.Name));
            }
        }
    }
}
