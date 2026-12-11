using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GetAttributeElementTypeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128078";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "GetAttribute(\"href\") on element that does not carry href",
        "'{0}' elements do not carry 'href' — only <a>, <link>, <area>, and <base> do",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Calling .GetAttribute(\"href\") on a non-anchor/link element silently returns null. " +
        "Only <a>, <link>, <area>, and <base> HTML elements carry the href attribute.");

    private static readonly HashSet<string> HrefElements =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "a",
            "link",
            "area",
            "base"
        };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (!IsGetAttributeHref(invocation))
        {
            return;
        }

        var receiverSelector = FindQuerySelectorLiteral(invocation, context.SemanticModel, context.CancellationToken);
        if (receiverSelector is null)
        {
            return;
        }

        var elementType = ExtractElementType(receiverSelector);
        if (elementType is null)
        {
            return;
        }

        if (HrefElements.Contains(elementType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            elementType));
    }

    private static bool IsGetAttributeHref(InvocationExpressionSyntax invocation)
    {
        var methodName = invocation.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.Text,
            MemberBindingExpressionSyntax memberBinding => memberBinding.Name.Identifier.Text,
            _ => null
        };

        if (!string.Equals(methodName, "GetAttribute", StringComparison.Ordinal))
        {
            return false;
        }

        if (invocation.ArgumentList.Arguments.Count is not 1)
        {
            return false;
        }

        var arg = invocation.ArgumentList.Arguments[0].Expression;
        return arg is LiteralExpressionSyntax literal
               && string.Equals(literal.Token.ValueText, "href", StringComparison.Ordinal);
    }

    private static string? FindQuerySelectorLiteral(
        InvocationExpressionSyntax getAttributeCall,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (GetReceiver(getAttributeCall) is not IdentifierNameSyntax identifier)
        {
            return null;
        }

        var symbol = model.GetSymbolInfo(identifier, cancellationToken).Symbol;
        if (symbol is not ILocalSymbol local)
        {
            return null;
        }

        foreach (var syntaxRef in local.DeclaringSyntaxReferences)
        {
            var initInvocation = GetInitializerInvocation(syntaxRef.GetSyntax(cancellationToken));
            if (initInvocation is not null)
            {
                return ExtractSelectorFromInvocation(initInvocation);
            }
        }

        return null;
    }

    private static ExpressionSyntax? GetReceiver(InvocationExpressionSyntax getAttributeCall)
    {
        return getAttributeCall.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Expression,
            MemberBindingExpressionSyntax => (getAttributeCall.Parent as ConditionalAccessExpressionSyntax)?.Expression,
            _ => null
        };
    }

    private static InvocationExpressionSyntax? GetInitializerInvocation(SyntaxNode declNode)
    {
        if (declNode is not VariableDeclaratorSyntax declarator)
        {
            return null;
        }

        return declarator.Initializer?.Value switch
        {
            InvocationExpressionSyntax initInvocation => initInvocation,
            ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax condInvocation } => condInvocation,
            _ => null
        };
    }

    private static string? ExtractSelectorFromInvocation(InvocationExpressionSyntax invocation)
    {
        var methodName = invocation.Expression switch
        {
            MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
            MemberBindingExpressionSyntax mb => mb.Name.Identifier.Text,
            _ => null
        };

        if (methodName is null
            || (!string.Equals(methodName, "QuerySelector", StringComparison.Ordinal)
                && !string.Equals(methodName, "QuerySelectorAll", StringComparison.Ordinal)))
        {
            return null;
        }

        if (invocation.ArgumentList.Arguments.Count is not 1)
        {
            return null;
        }

        var arg = invocation.ArgumentList.Arguments[0].Expression;
        return arg is LiteralExpressionSyntax literal ? literal.Token.ValueText : null;
    }

    private static string? ExtractElementType(string selector)
    {
        if (string.IsNullOrEmpty(selector))
        {
            return null;
        }

        var subject = SelectorSubject(selector);
        var end = 0;
        while (end < subject.Length && IsElementNameChar(subject[end]))
        {
            end++;
        }

        return end > 0 ? subject.Substring(0, end) : null;
    }

    /// <summary>
    ///     Returns the rightmost compound selector, because that compound is the subject a
    ///     QuerySelector matches. Combinators outside brackets and quotes split the chain.
    /// </summary>
    private static string SelectorSubject(string selector)
    {
        var split = -1;
        var depth = 0;
        var quote = '\0';

        for (var i = 0; i < selector.Length; i++)
        {
            var c = selector[i];

            if (quote is not '\0')
            {
                quote = c == quote ? '\0' : quote;
            }
            else if (IsQuoteOpen(c))
            {
                quote = c;
            }
            else if (IsGroupOpen(c))
            {
                depth++;
            }
            else if (IsGroupClose(c))
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (depth is 0 && IsCombinator(c))
            {
                split = i;
            }
        }

        return split < 0 ? selector : selector.Substring(split + 1).TrimStart();
    }

    private static bool IsQuoteOpen(char c)
    {
        return c is '"' or '\'';
    }

    private static bool IsGroupOpen(char c)
    {
        return c is '(' or '[';
    }

    private static bool IsGroupClose(char c)
    {
        return c is ')' or ']';
    }

    private static bool IsCombinator(char c)
    {
        return c is ' ' or '>' or '+' or '~';
    }

    private static bool IsElementNameChar(char c)
    {
        return c is >= 'a' and <= 'z'
            or >= 'A' and <= 'Z'
            or >= '0' and <= '9'
            or '-';
    }
}
