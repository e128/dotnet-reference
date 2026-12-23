using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Corpus;

internal static class PrecisionFixtures
{
    private enum Mode
    {
        None,
        Fast,
    }

    internal static bool GuardedTryParse(string text, Mode current)
    {
        return Enum.TryParse<Mode>(text, out var target)
               && Enum.IsDefined(target)
               && current == target;
    }

    internal static string ReadHref(AngleSharp.Dom.IElement document)
    {
        var link = document.QuerySelector("article a");
        return link?.GetAttribute("href") ?? string.Empty;
    }

    internal static string ReadElementAttribute(AngleSharp.Dom.IElement document)
    {
        var item = document.QuerySelector("div .link");
        return item?.GetAttribute("href") ?? string.Empty;
    }

    internal static bool HasSkippedMatch(List<List<int>> groups, int threshold)
    {
        return groups.Any(group => group.Skip(threshold - 1).Any());
    }

    internal static string Tail(string text, string marker)
    {
        var index = text.IndexOf(marker);
        if (index is -1)
        {
            return text;
        }

        return text[index..];
    }

    internal static void Consume(byte[] content)
    {
        _ = content.Length;
    }

    internal static void KeepEscape()
    {
        byte[] buffer = new byte[28];
        Consume(buffer);
    }

    private static async Task RunWithTrailingStatementAsync()
    {
        await Task.Delay(1).ConfigureAwait(false);
        Consume([]);
    }

    private static async Task CountAsync(params int[] values)
    {
        await Task.Yield();
        _ = values.Length;
    }

    internal static Task RunAsync()
    {
        return RunWithTrailingStatementAsync();
    }

    internal static Task CountCallerAsync()
    {
        return CountAsync(1, 2);
    }

    internal static void RemoveDuplicates(string[] items)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (!seen.Add(item))
            {
                continue;
            }
        }
    }
}

internal sealed class ChunkOptions
{
    public int MaxChunkSize { get; set; }
}

internal sealed record TrackedFile(string Title, long? FileSize = null);

internal sealed class StaleCacheException : Exception
{
    public StaleCacheException(string message)
        : base(message)
    {
    }
}

internal static class ExceptionMessagePrecision
{
    internal static bool IsTimeout(StaleCacheException exception)
    {
        if (exception.Message.Contains("timeout"))
        {
            return true;
        }

        return false;
    }
}

internal sealed class Owner(Resource resource) : IDisposable
{
    public void Dispose()
    {
        resource.Dispose();
    }
}

internal sealed class Resource : IDisposable
{
    public void Dispose()
    {
    }
}

internal interface IStartupConfig
{
    void PostConfigure(string name);
}

internal sealed class StartupConfig : IStartupConfig
{
    public void PostConfigure(string name)
    {
        _ = name;
        var task = Task.FromResult(42);
        _ = task.Result;
    }
}

internal static class ConfigurationPrecision
{
    internal static Microsoft.Extensions.Configuration.IServiceCollection AddService(
        this Microsoft.Extensions.Configuration.IServiceCollection services,
        Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        _ = configuration.GetSection("Service");
        return services;
    }
}

namespace Microsoft.Extensions.Configuration
{
    internal interface IConfiguration
    {
        IConfiguration GetSection(string key);
    }

    internal interface IServiceCollection
    {
    }
}

namespace Consumer.App.Terminal
{
    internal interface ITerminalPrompt
    {
    }
}

namespace Corpus
{
    internal sealed class TerminalPrompt : Consumer.App.Terminal.ITerminalPrompt
    {
        internal string Read()
        {
            return Console.ReadLine() ?? "none";
        }
    }
}

namespace AngleSharp.Dom
{
    internal interface IElement
    {
        string GetAttribute(string name);

        IElement QuerySelector(string selector);
    }
}
