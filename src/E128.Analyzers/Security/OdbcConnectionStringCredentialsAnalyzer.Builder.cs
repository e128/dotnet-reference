using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

public sealed partial class OdbcConnectionStringCredentialsAnalyzer
{
    private const int EscapePairLength = 2;

    private const int DecimalRadix = 10;

    private static void AppendOperands(IOperation operand, Builder builder)
    {
        var pending = new Stack<IOperation>();
        pending.Push(operand);
        while (pending.Count > 0)
        {
            var value = OperationUnwrapper.NonUserDefinedConversions(pending.Pop());
            if (value is IBinaryOperation { OperatorKind: BinaryOperatorKind.Add, Type.SpecialType: SpecialType.System_String } nested
                && !nested.ConstantValue.HasValue)
            {
                pending.Push(nested.RightOperand);
                pending.Push(nested.LeftOperand);
            }
            else if (value is IInterpolatedStringOperation interpolated && !interpolated.ConstantValue.HasValue)
            {
                AppendInterpolated(interpolated, builder);
            }
            else if (value is not null)
            {
                builder.AppendValue(value);
            }
        }
    }

    private static Builder? ParseTemplate(string template, List<IOperation> values)
    {
        var builder = new Builder();
        var text = new StringBuilder();
        var position = 0;

        while (position < template.Length)
        {
            var current = template[position];
            if ((current is '{' or '}') && position + 1 < template.Length && template[position + 1] == current)
            {
                text.Append(current);
                position += EscapePairLength;
            }
            else if (current is '{')
            {
                var end = template.IndexOf('}', position);
                var index = end < 0 ? -1 : PlaceholderIndex(template, position + 1, end);
                if (index < 0 || index >= values.Count)
                {
                    return null;
                }

                builder.AppendText(text.ToString());
                text.Clear();
                builder.AppendValue(values[index]);
                position = end + 1;
            }
            else
            {
                text.Append(current);
                position++;
            }
        }

        builder.AppendText(text.ToString());
        return builder;
    }

    private static int PlaceholderIndex(string template, int start, int end)
    {
        var index = 0;
        var digits = 0;
        for (var i = start; i < end && char.IsDigit(template[i]); i++)
        {
            index = (index * DecimalRadix) + (template[i] - '0');
            digits++;
        }

        return digits > 0 ? index : -1;
    }

    private static string? CredentialKeywordBefore(string prefix)
    {
        var end = prefix.Length;
        while (end > 0 && char.IsWhiteSpace(prefix[end - 1]))
        {
            end--;
        }

        if (end is 0 || prefix[end - 1] is not '=')
        {
            return null;
        }

        end--;
        if (end is 0)
        {
            return null;
        }

        var start = prefix.LastIndexOf(';', end - 1) + 1;
        if (end <= start)
        {
            return null;
        }

        var keyword = prefix.Substring(start, end - start).Trim();
        return CredentialKeywords.Contains(keyword) ? keyword : null;
    }

    private static bool IsEscaped(IOperation value)
    {
        return OperationUnwrapper.NonUserDefinedConversions(value) is IInvocationOperation invocation
            && WordSplitter.Split(invocation.TargetMethod.Name, NameSeparators).Any(EscapeWords.Contains);
    }

    private sealed class Hole
    {
        internal Hole(IOperation value, string prefix)
        {
            Value = value;
            Prefix = prefix;
        }

        internal IOperation Value { get; }

        internal string Prefix { get; }
    }

    private sealed class Builder
    {
        private readonly StringBuilder _text = new();

        internal List<Hole> Holes { get; } = [];

        internal bool NamesOdbc
        {
            get
            {
                var text = _text.ToString();
                return text.IndexOf("Driver=", StringComparison.OrdinalIgnoreCase) >= 0
                    || text.IndexOf("DSN=", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        internal void AppendText(IOperation text)
        {
            if (text.ConstantValue is not { HasValue: true, Value: string value })
            {
                return;
            }

            _text.Append(value);
        }

        internal void AppendText(string text)
        {
            _text.Append(text);
        }

        internal void AppendValue(IOperation boxed)
        {
            var operation = OperationUnwrapper.NonUserDefinedConversions(boxed);
            if (operation.ConstantValue is { HasValue: true } constant)
            {
                _text.Append(constant.Value as string ?? Convert.ToString(constant.Value, CultureInfo.InvariantCulture));
            }
            else
            {
                Holes.Add(new Hole(operation, _text.ToString()));
            }
        }
    }
}
