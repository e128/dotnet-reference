using System;
using System.Collections.Generic;

namespace Corpus;

internal static class Loops
{
    internal static string Join(List<string> items)
    {
        var text = string.Empty;
        foreach (var item in items)
        {
            text += item;
        }

        return text;
    }

    internal static int CountMatches(List<int> values, int target)
    {
        var count = 0;
        foreach (var value in values)
        {
            if (values.Contains(target))
            {
                count += value;
            }
        }

        return count;
    }

    internal static DateTime Now()
    {
        return DateTime.Now;
    }
}
