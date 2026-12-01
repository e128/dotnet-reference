using System;
using System.Collections.Generic;
using System.Globalization;
using static E128.Analyzers.Reliability.GeneratedRegexHelpers;

namespace E128.Analyzers.Reliability;

internal static class GeneratedRegexBacktrackingHelpers
{
    private const int ThreeWildcards = 3;
    private const int MaxLeadingAtoms = 3;
    private const int ZeroWidthEscapeLength = 2;
    private const string PatternMetaCharacters = "\\.[](){}*+?|^$ #\t\r\n";
    private const string ZeroWidthEscapes = "bBAzZG";

    internal static bool HasThreeUnboundedDots(string pattern)
    {
        var inClass = BuildCharacterClassMask(pattern);
        var scanner = new DotScanner();

        for (var i = 0; i < pattern.Length; i++)
        {
            if (!inClass[i] && !IsEscaped(pattern, i) && scanner.Visit(pattern, i))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class DotScanner
    {
        private static readonly string[] LookaroundPrefixes = ["(?=", "(?!", "(?<=", "(?<!"];

        private readonly Stack<DotScope> _parents = new();
        private DotScope _current = new(0, false);

        internal bool Visit(string pattern, int index)
        {
            switch (pattern[index])
            {
                case '(':
                    _parents.Push(_current);
                    _current = _current.Open(IsLookaroundGroup(pattern, index) || IsAtomicGroup(pattern, index));
                    return false;
                case ')':
                    _current = _parents.Count > 0 ? _current.Close(_parents.Pop()) : _current;
                    return false;
                case '|':
                    _current.Alternate();
                    return false;
                case '.':
                    return UnboundedQuantifierLength(pattern, index + 1) is not 0 && _current.AddDot() >= ThreeWildcards;
                default:
                    return false;
            }
        }

        private static bool IsLookaroundGroup(string pattern, int openIndex)
        {
            return Array.Exists(LookaroundPrefixes, prefix => string.CompareOrdinal(pattern, openIndex, prefix, 0, prefix.Length) is 0);
        }
    }

    private sealed class DotScope
    {
        private readonly int _baseCount;
        private readonly bool _isolated;
        private int _count;
        private int _max;

        internal DotScope(int baseCount, bool isolated)
        {
            _baseCount = baseCount;
            _isolated = isolated;
            _count = baseCount;
            _max = baseCount;
        }

        internal DotScope Open(bool isolated)
        {
            return new DotScope(isolated ? 0 : _count, isolated);
        }

        internal DotScope Close(DotScope parent)
        {
            parent.Merge(_isolated ? parent._count : _max);
            return parent;
        }

        internal void Alternate()
        {
            _count = _baseCount;
        }

        internal int AddDot()
        {
            _count++;
            _max = Math.Max(_max, _count);
            return _count;
        }

        private void Merge(int count)
        {
            _count = Math.Max(_count, count);
            _max = Math.Max(_max, _count);
        }
    }

    internal static bool HasOptionalLastAtomInRepeatedGroup(string pattern)
    {
        var inClass = BuildCharacterClassMask(pattern);

        for (var i = 0; i < pattern.Length; i++)
        {
            if (inClass[i] || pattern[i] is not '(' || IsEscaped(pattern, i) || IsAtomicGroup(pattern, i))
            {
                continue;
            }

            var closeIndex = FindMatchingCloseParenForward(pattern, i, inClass);
            if (closeIndex < 0
                || UnboundedQuantifierLength(pattern, closeIndex + 1) is 0
                || !GroupContainsInnerQuantifier(pattern, i, closeIndex, inClass))
            {
                continue;
            }

            if (LastAtomIsOptional(pattern, i, closeIndex))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasOverlappingAlternation(string pattern)
    {
        var inClass = BuildCharacterClassMask(pattern);

        for (var i = 0; i < pattern.Length; i++)
        {
            if (inClass[i] || pattern[i] is not '(' || IsEscaped(pattern, i) || IsAtomicGroup(pattern, i))
            {
                continue;
            }

            var closeIndex = FindMatchingCloseParenForward(pattern, i, inClass);
            if (closeIndex < 0 || UnboundedQuantifierLength(pattern, closeIndex + 1) is 0)
            {
                continue;
            }

            if (BranchesOverlap(pattern, i, closeIndex, inClass))
            {
                return true;
            }
        }

        return false;
    }

    private static bool BranchesOverlap(
        string pattern,
        int openIndex,
        int closeIndex,
        bool[] inClass)
    {
        var branches = ReadBranches(pattern, openIndex, closeIndex, inClass);

        return branches.Count > 1 && AnyPairOverlaps(pattern, branches);
    }

    private static bool LastAtomIsOptional(string pattern, int openIndex, int closeIndex)
    {
        var index = closeIndex - 1;
        if (index <= openIndex)
        {
            return false;
        }

        if (IsEscaped(pattern, index))
        {
            return false;
        }

        if (pattern[index] is '?')
        {
            var before = index - 1;
            return before > openIndex && pattern[before] is not ('+' or '*' or '}' or ')');
        }

        return pattern[index] is '*'
               || (pattern[index] is '}' && IsZeroLowerBoundBrace(pattern, openIndex, index));
    }

    private static bool IsZeroLowerBoundBrace(string pattern, int openIndex, int closeBrace)
    {
        var index = closeBrace - 1;
        while (index > openIndex && pattern[index] is not '{')
        {
            index--;
        }

        if (pattern[index] is not '{')
        {
            return false;
        }

        var start = index + 1;
        var digits = 0;
        while (start + digits < closeBrace && IsAsciiDigit(pattern[start + digits]))
        {
            digits++;
        }

        return digits > 0
               && int.TryParse(pattern.Substring(start, digits), NumberStyles.None, CultureInfo.InvariantCulture, out var lower)
               && lower is 0;
    }

    private static List<(int Start, int End)> ReadBranches(
        string pattern,
        int openIndex,
        int closeIndex,
        bool[] inClass)
    {
        var branches = new List<(int Start, int End)>();
        var bodyStart = GroupBodyStart(pattern, openIndex);

        if (bodyStart < 0)
        {
            return branches;
        }

        var depth = 0;
        var skipNext = false;
        var branchStart = bodyStart;

        for (var j = bodyStart; j <= closeIndex; j++)
        {
            if (!IsSeparatorAt(pattern, j, closeIndex, inClass, ref depth, ref skipNext))
            {
                continue;
            }

            branches.Add((branchStart, j));
            branchStart = j + 1;
        }

        branches.Add((branchStart, closeIndex));
        return branches;
    }

    private static bool IsSeparatorAt(
        string pattern,
        int index,
        int closeIndex,
        bool[] inClass,
        ref int depth,
        ref bool skipNext)
    {
        if (skipNext)
        {
            skipNext = false;
            return false;
        }

        if (inClass[index])
        {
            return false;
        }

        var ch = pattern[index];
        if (ch is '\\')
        {
            skipNext = true;
            return false;
        }

        if (ch is '(')
        {
            depth++;
            return false;
        }

        if (ch is ')' && index < closeIndex)
        {
            depth--;
            return false;
        }

        return ch is '|' && depth is 0;
    }

    private static bool AnyPairOverlaps(string pattern, List<(int Start, int End)> branches)
    {
        for (var first = 0; first < branches.Count; first++)
        {
            for (var second = first + 1; second < branches.Count; second++)
            {
                if (FirstAtomsOverlap(pattern, branches[first], branches[second]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool FirstAtomsOverlap(
        string pattern,
        (int Start, int End) first,
        (int Start, int End) second)
    {
        if (IsPlainLiteral(pattern, first) && IsPlainLiteral(pattern, second))
        {
            return IsLiteralPrefix(pattern, first, second);
        }

        var firstAtoms = ReadLeadingAtoms(pattern, first);
        var secondAtoms = ReadLeadingAtoms(pattern, second);

        foreach (var (firstStart, firstEnd) in firstAtoms)
        {
            foreach (var (secondStart, secondEnd) in secondAtoms)
            {
                if (AtomsCanMatchSameText(pattern, firstStart, firstEnd, secondStart, secondEnd))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsPlainLiteral(string pattern, (int Start, int End) branch)
    {
        if (branch.End <= branch.Start)
        {
            return false;
        }

        for (var i = branch.Start; i < branch.End; i++)
        {
            if (PatternMetaCharacters.IndexOf(pattern[i]) >= 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLiteralPrefix(string pattern, (int Start, int End) first, (int Start, int End) second)
    {
        var length = Math.Min(first.End - first.Start, second.End - second.Start);

        return string.CompareOrdinal(pattern, first.Start, pattern, second.Start, length) is 0;
    }

    private static List<(int Start, int End)> ReadLeadingAtoms(string pattern, (int Start, int End) branch)
    {
        var atoms = new List<(int Start, int End)>();
        var index = branch.Start;

        while (atoms.Count < MaxLeadingAtoms)
        {
            index = SkipZeroWidthTokens(pattern, index, branch.End);
            if (!TryReadFirstAtomSpan(pattern, index, branch.End, out var start, out var end))
            {
                break;
            }

            atoms.Add((start, end));
            if (end >= branch.End || pattern[end] is not ('?' or '*'))
            {
                break;
            }

            index = end + 1;
            index += index < branch.End && pattern[index] is '?' ? 1 : 0;
        }

        return atoms;
    }

    private static int SkipZeroWidthTokens(string pattern, int index, int limit)
    {
        while (index < limit)
        {
            if (pattern[index] is '^' or '$')
            {
                index++;
            }
            else if (pattern[index] is '\\' && index + 1 < limit && ZeroWidthEscapes.IndexOf(pattern[index + 1]) >= 0)
            {
                index += ZeroWidthEscapeLength;
            }
            else
            {
                break;
            }
        }

        return index;
    }
}
