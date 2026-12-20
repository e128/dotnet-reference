using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class IndexOfAnyLoopRangeBoundTests
{
    private const string SourceRangeBoundsAreNotMovableChars =
        """
        class C
        {
            sealed class Bounds
            {
                public char Low => '0';
            }

            static char Next() => '0';

            int OutOfRangeIntConstant(string text)
            {
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] >= 0 && text[i] <= 70000)
                    {
                        return i;
                    }
                }

                return -1;
            }

            int IntLocal(string text)
            {
                int low = 0;
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] >= low && text[i] <= 9)
                    {
                        return i;
                    }
                }

                return -1;
            }

            int CallBound(string text)
            {
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] >= Next() && text[i] <= '9')
                    {
                        return i;
                    }
                }

                return -1;
            }

            int LoopBound(string text)
            {
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] >= (char)i && text[i] <= '9')
                    {
                        return i;
                    }
                }

                return -1;
            }

            int AssignedBound(string text)
            {
                char low = '0';
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] >= (low = 'a') && text[i] <= '9')
                    {
                        return i;
                    }
                }

                return -1;
            }

            int IndexedBound(string text)
            {
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] >= text[0] && text[i] <= '9')
                    {
                        return i;
                    }
                }

                return -1;
            }

            int PropertyBound(string text, Bounds bounds)
            {
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] >= bounds.Low && text[i] <= '9')
                    {
                        return i;
                    }
                }

                return -1;
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Analyzer_Silent_WhenRangeBoundsAreNotMovableChars()
    {
        return AnalyzerTestRunner.VerifyAsync<IndexOfAnyLoopAnalyzer>(
            "using System;\n\n" + SourceRangeBoundsAreNotMovableChars);
    }
}
