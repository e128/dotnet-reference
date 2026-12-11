#:property PublishAot=false

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DogfoodAnalyzers;

internal static class Program
{
    private const string FlatContainerRoot = "https://api.nuget.org/v3-flatcontainer";

    private const string StageRelativePath = "artifacts/dogfood/analyzers";

    private const long MaxPackageDownload = 64L * 1024 * 1024;

    private static readonly SocketsHttpHandler Handler = new()
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    };

    private static readonly HttpClient Client = new(Handler);

    private static readonly Uri VersionIndex =
        new(FlatContainerRoot + "/e128.analyzers/index.json");

    private static async Task<int> Main(string[] args)
    {
        var root = FindRoot();
        if (root is null)
        {
            await Console.Error.WriteLineAsync("dogfood-analyzers: repository root not found", CancellationToken.None);
            return 1;
        }

        var version = args.Length is 2 && string.Equals(args[0], "--version", StringComparison.Ordinal) ? args[1] : null;
        var client = Client;
        version ??= await LatestVersionAsync(client);
        if (version is null)
        {
            await Console.Error.WriteLineAsync("dogfood-analyzers: no published version found", CancellationToken.None);
            return 1;
        }

        var stage = Path.Combine(root, StageRelativePath);
        if (Directory.Exists(stage))
        {
            Directory.Delete(stage, recursive: true);
        }

        Directory.CreateDirectory(stage);
        var package = await DownloadAsync(client, version);
        if (package is null)
        {
            await Console.Error.WriteLineAsync($"dogfood-analyzers: package {version} not found", CancellationToken.None);
            return 1;
        }

        var copied = Extract(package, stage);
        if (copied is 0)
        {
            await Console.Error.WriteLineAsync($"dogfood-analyzers: no analyzer assemblies in {version}", CancellationToken.None);
            return 1;
        }

        await File.WriteAllTextAsync(Path.Combine(stage, "version.txt"), version, CancellationToken.None);
        await Console.Out.WriteLineAsync($"dogfood-analyzers: staged {copied.ToString(CultureInfo.InvariantCulture)} assemblies from {version}", CancellationToken.None);
        return 0;
    }

    private static string? FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.targets")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static async Task<string?> LatestVersionAsync(HttpClient client)
    {
        var json = await client.GetStringAsync(VersionIndex, CancellationToken.None);
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("versions", out var versions))
        {
            return null;
        }

        string? latest = null;
        foreach (var element in versions.EnumerateArray())
        {
            var candidate = element.GetString();
            if (candidate is not null && !candidate.Contains('-', StringComparison.Ordinal))
            {
                latest = candidate;
            }
        }

        return latest;
    }

    private static async Task<byte[]?> DownloadAsync(HttpClient client, string version)
    {
        using var response = await client.GetAsync(
            new Uri($"{FlatContainerRoot}/e128.analyzers/{version}/e128.analyzers.{version}.nupkg"),
            HttpCompletionOption.ResponseHeadersRead,
            CancellationToken.None);
        var length = response.Content.Headers.ContentLength;
        if (!response.IsSuccessStatusCode || length is null or > MaxPackageDownload)
        {
            return null;
        }

        return await response.Content.ReadAsByteArrayAsync(CancellationToken.None);
    }

    private static int Extract(byte[] package, string stage)
    {
        using var archive = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        var analyzerPrefix = SelectAnalyzerFolder(archive);
        if (analyzerPrefix is null)
        {
            return 0;
        }

        var copied = 0;
        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.StartsWith(analyzerPrefix, StringComparison.Ordinal)
                || !entry.FullName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var name = Path.GetFileName(entry.FullName);
            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            using var source = entry.Open();
            using var target = File.Create(Path.Combine(stage, name));
            source.CopyTo(target);
            copied++;
        }

        return copied;
    }

    private static string? SelectAnalyzerFolder(ZipArchive archive)
    {
        var folders = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName;
            if (!name.StartsWith("analyzers/", StringComparison.Ordinal)
                || !name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var lastSeparator = name.LastIndexOf('/', StringComparison.Ordinal);
            if (lastSeparator > 0)
            {
                _ = folders.Add(name[..(lastSeparator + 1)]);
            }
        }

        string? best = null;
        foreach (var folder in folders)
        {
            if (folder.Contains("roslyn5.12", StringComparison.Ordinal))
            {
                return folder;
            }

            best ??= folder;
        }

        return best;
    }
}
