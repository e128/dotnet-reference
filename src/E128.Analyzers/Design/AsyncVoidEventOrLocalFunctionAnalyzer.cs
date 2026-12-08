using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     Reports the async void shapes that E128007 does not inspect: methods whose signature is an event
///     handler (two parameters, the second derived from <c lang="csharp">System.EventArgs</c>) and local functions.
///     Every other async void method stays with E128007, so one declaration never carries both diagnostics.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidEventOrLocalFunctionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128309";

    private const string EventHandlerKind = "Event handler method";

    private const string LocalFunctionKind = "Local function";

    private const string EventHandlerAdvice =
        "Handle errors from the asynchronous work explicitly";

    private const string LocalFunctionAdvice = "Return Task and await the call";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid async void event handlers and local functions",
        "{0} '{1}' is async void. {2}.",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "An async void event handler or local function gives the caller no Task to observe, so an exception"
        + " escapes to the synchronization context and can crash the process. E128007 reports the other"
        + " async void methods.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeLocalFunction, SyntaxKind.LocalFunctionStatement);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var method = (MethodDeclarationSyntax)context.Node;

        if (!IsAsyncVoid(method.Modifiers, method.ReturnType))
        {
            return;
        }

        if (!AsyncVoidAnalyzer.IsEventHandlerSignature(method, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                method.Identifier.GetLocation(),
                EventHandlerKind,
                method.Identifier.ValueText,
                EventHandlerAdvice));
    }

    private static void AnalyzeLocalFunction(SyntaxNodeAnalysisContext context)
    {
        var function = (LocalFunctionStatementSyntax)context.Node;

        if (!IsAsyncVoid(function.Modifiers, function.ReturnType))
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                function.Identifier.GetLocation(),
                LocalFunctionKind,
                function.Identifier.ValueText,
                LocalFunctionAdvice));
    }

    private static bool IsAsyncVoid(SyntaxTokenList modifiers, TypeSyntax returnType)
    {
        return modifiers.Any(SyntaxKind.AsyncKeyword)
               && returnType is PredefinedTypeSyntax predefined
               && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword);
    }
}
