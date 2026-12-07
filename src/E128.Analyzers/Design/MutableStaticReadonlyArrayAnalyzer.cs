using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128061: Flags <c lang="csharp">private static readonly T[]</c> and <c lang="csharp">internal static readonly T[]</c> fields
///     where <c lang="csharp">ImmutableArray&lt;T&gt;</c> should be used instead. Arrays are reference types — the
///     <see langword="readonly" /> modifier prevents reassigning the field but callers can still mutate content
///     via the indexer.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MutableStaticReadonlyArrayAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128061";
    internal const string ElementTypeKey = "ElementType";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use an immutable type for static readonly arrays",
        "Static readonly array '{0}' is mutable through its indexer",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "A 'static readonly T[]' field is not truly immutable. The readonly modifier prevents " +
        "reassignment, but callers can mutate the array through the indexer. Use " +
        "ImmutableArray<T> for true immutability. Use a ReadOnlySpan<byte> property for a " +
        "constant byte sequence, so the compiler stores the bytes as read-only data.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterSyntaxNodeAction(AnalyzeFieldDeclaration, SyntaxKind.FieldDeclaration);
    }

    private static void AnalyzeFieldDeclaration(SyntaxNodeAnalysisContext context)
    {
        var fieldDeclaration = (FieldDeclarationSyntax)context.Node;

        if (!IsStaticReadonly(fieldDeclaration.Modifiers))
        {
            return;
        }

        if (!IsPrivateOrInternal(fieldDeclaration.Modifiers))
        {
            return;
        }

        foreach (var variable in fieldDeclaration.Declaration.Variables)
        {
            if (variable.Initializer is null)
            {
                continue;
            }

            if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not IFieldSymbol fieldSymbol)
            {
                continue;
            }

            if (fieldSymbol.Type is not IArrayTypeSymbol arrayType)
            {
                continue;
            }

            var elementType = arrayType.ElementType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                fieldDeclaration.Declaration.GetLocation(),
                ImmutableDictionary.CreateRange(
                    [
                        new KeyValuePair<string, string?>(ElementTypeKey, elementType)
                    ]),
                variable.Identifier.Text,
                elementType));
        }
    }

    private static bool IsStaticReadonly(SyntaxTokenList modifiers)
    {
        var hasStatic = false;
        var hasReadonly = false;

        foreach (var modifier in modifiers)
        {
            if (modifier.IsKind(SyntaxKind.StaticKeyword))
            {
                hasStatic = true;
            }
            else if (modifier.IsKind(SyntaxKind.ReadOnlyKeyword))
            {
                hasReadonly = true;
            }
        }

        return hasStatic && hasReadonly;
    }

    private static bool IsPrivateOrInternal(SyntaxTokenList modifiers)
    {
        const int privateMask = 1;
        const int internalMask = 2;
        const int publicMask = 4;
        const int protectedMask = 8;

        var access = 0;

        foreach (var modifier in modifiers)
        {
            if (modifier.IsKind(SyntaxKind.PrivateKeyword))
            {
                access |= privateMask;
            }
            else if (modifier.IsKind(SyntaxKind.InternalKeyword))
            {
                access |= internalMask;
            }
            else if (modifier.IsKind(SyntaxKind.PublicKeyword))
            {
                access |= publicMask;
            }
            else if (modifier.IsKind(SyntaxKind.ProtectedKeyword))
            {
                access |= protectedMask;
            }
        }

        return access is 0 || (access & (privateMask | internalMask)) is not 0;
    }
}
