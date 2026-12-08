using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128301: Flags a call to a legacy thread-switching API: <c lang="csharp">ThreadHelper</c>
///     <c lang="csharp">Invoke</c>, <c lang="csharp">BeginInvoke</c> and <c lang="csharp">InvokeAsync</c>, <c lang="csharp">Dispatcher</c>
///     <c lang="csharp">Invoke</c>, <c lang="csharp">BeginInvoke</c> and <c lang="csharp">InvokeAsync</c>, and
///     <c lang="csharp">SynchronizationContext</c> <c lang="csharp">Send</c> and <c lang="csharp">Post</c>. E128 equivalent of
///     Microsoft.VisualStudio.Threading.Analyzers VSTHRD001. The member list is fixed. The rule reads
///     no <c lang="csharp">vs-threading.LegacyThreadSwitchingMembers.txt</c> file. A call through a derived type
///     or an override of a listed member also reports.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LegacyThreadSwitchingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128301";

    private const string FactoryMetadataName = "Microsoft.VisualStudio.Threading.JoinableTaskFactory";

    private static readonly ImmutableArray<LegacySwitchType> LegacyTypes =
    [
        new("Microsoft.VisualStudio.Shell", "ThreadHelper", ["Invoke", "BeginInvoke", "InvokeAsync"]),
        new("System.Windows.Threading", "Dispatcher", ["Invoke", "BeginInvoke", "InvokeAsync"]),
        new("System.Threading", "SynchronizationContext", ["Send", "Post"]),
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid legacy thread switching methods",
        "'{0}.{1}' is a legacy way to switch threads. Use JoinableTaskFactory.SwitchToMainThreadAsync instead.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Dispatcher.Invoke, ThreadHelper.Invoke, and SynchronizationContext.Post can deadlock and can " +
        "starve the thread pool. Await JoinableTaskFactory.SwitchToMainThreadAsync inside a " +
        "JoinableTaskFactory.Run or RunAsync delegate.");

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
            if (MetadataTypes.Find(start.Compilation, FactoryMetadataName).IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(Analyze, SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (ThreadingInvocationSyntax.GetNameNode(invocation) is not { } nameNode
            || !IsListedMethodName(nameNode.Identifier.ValueText))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return;
        }

        for (var current = method.OriginalDefinition; current is not null; current = current.OverriddenMethod)
        {
            foreach (var legacyType in LegacyTypes)
            {
                if (!legacyType.Owns(current))
                {
                    continue;
                }

                context.ReportDiagnostic(
                    Diagnostic.Create(Rule, nameNode.GetLocation(), legacyType.Name, current.Name));
                return;
            }
        }
    }

    private static bool IsListedMethodName(string name)
    {
        foreach (var legacyType in LegacyTypes)
        {
            if (legacyType.HasMethod(name))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class LegacySwitchType
    {
        private readonly string _namespaceName;
        private readonly ImmutableArray<string> _methods;

        internal LegacySwitchType(string namespaceName, string name, ImmutableArray<string> methods)
        {
            _namespaceName = namespaceName;
            Name = name;
            _methods = methods;
        }

        internal string Name { get; }

        internal bool HasMethod(string methodName)
        {
            foreach (var method in _methods)
            {
                if (string.Equals(method, methodName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool Owns(IMethodSymbol method)
        {
            return TypeSymbols.IsNamed(method.ContainingType, Name, _namespaceName) && HasMethod(method.Name);
        }
    }
}
