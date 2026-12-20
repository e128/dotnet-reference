#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ../shared/BoundedHttpContentReader.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Xml.Linq;
using System.Threading;
using System.Threading.Tasks;
using E128.Tools;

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

        if (Array.IndexOf(args, "--local") >= 0)
        {
            if (args.Length is not 1)
            {
                await Console.Error.WriteLineAsync("dogfood-analyzers: --local takes no other argument", CancellationToken.None);
                return 1;
            }

            return await StageLocalAsync(root);
        }

        return await StagePublishedAsync(root, args);
    }

    private static async Task<int> StagePublishedAsync(string root, string[] args)
    {
        try
        {
            var version = args.Length is 2 && string.Equals(args[0], "--version", StringComparison.Ordinal) ? args[1] : null;
            version ??= await LatestVersionAsync(Client);
            if (version is null)
            {
                await Console.Error.WriteLineAsync("dogfood-analyzers: no published version found", CancellationToken.None);
                return 1;
            }

            var stage = ResetStage(root);
            var package = await DownloadAsync(Client, version);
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
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException)
        {
            await Console.Error.WriteLineAsync($"dogfood-analyzers: {exception.Message}".AsMemory(), CancellationToken.None);
            return 1;
        }
    }

    /// <summary>
    ///     Stages the current Release build instead of a published package. CI gates
    ///     the code in the branch, because a branch can drift past the last release.
    /// </summary>
    private static async Task<int> StageLocalAsync(string root)
    {
        string[] projects = ["E128.Analyzers", "E128.Analyzers.CodeFixers", "E128.Analyzers.Union"];
        var sources = projects
            .Select(project => Path.Combine(root, "artifacts", "bin", project, "release", project + ".dll"))
            .ToArray();
        for (var index = 0; index < sources.Length; index++)
        {
            if (!File.Exists(sources[index]))
            {
                await Console.Error.WriteLineAsync(
                    $"dogfood-analyzers: {sources[index]} is missing. Run a Release build first.".AsMemory(),
                    CancellationToken.None);
                return 1;
            }
        }

        var stage = ResetStage(root);
        for (var index = 0; index < sources.Length; index++)
        {
            File.Copy(sources[index], Path.Combine(stage, Path.GetFileName(sources[index])), overwrite: true);
        }

        var version = LocalVersion(root);
        await File.WriteAllTextAsync(Path.Combine(stage, "version.txt"), version, CancellationToken.None);
        await Console.Out.WriteLineAsync(
            $"dogfood-analyzers: staged {sources.Length} assemblies from the local Release build ({version})".AsMemory(),
            CancellationToken.None);
        return 0;
    }

    private static string ResetStage(string root)
    {
        var stage = Path.Combine(root, StageRelativePath);
        if (Directory.Exists(stage))
        {
            // A reparse point is a link to another location. Deleting through it
            // would remove files outside the stage.
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };
            foreach (var file in Directory.GetFiles(stage, "*", options))
            {
                File.Delete(file);
            }

            var directories = Directory.GetDirectories(stage, "*", options);
            Array.Sort(directories, static (left, right) => right.Length.CompareTo(left.Length));
            foreach (var directory in directories)
            {
                Directory.Delete(directory);
            }

            Directory.Delete(stage);
        }

        Directory.CreateDirectory(stage);
        return stage;
    }

    private static string LocalVersion(string root)
    {
        var path = Path.Combine(root, "src", "E128.Analyzers", "E128.Analyzers.csproj");
        var document = XDocument.Load(path);
        var version = document.Descendants("Version").FirstOrDefault()?.Value;
        return string.IsNullOrWhiteSpace(version) ? "local" : version + "-local";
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
        using var response = await client.GetAsync(
            VersionIndex,
            HttpCompletionOption.ResponseHeadersRead,
            CancellationToken.None);
        if (!response.IsSuccessStatusCode)
        {
            throw RequestFailure("version index", response);
        }

        var json = await BoundedHttpContentReader.ReadAsync(
            response.Content,
            MaxPackageDownload,
            CancellationToken.None);
        using var document = JsonDocument.Parse(json.AsMemory());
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
        if (response.StatusCode is HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw RequestFailure("package download", response);
        }

        return await BoundedHttpContentReader.ReadAsync(
            response.Content,
            MaxPackageDownload,
            CancellationToken.None);
    }

    private static InvalidOperationException RequestFailure(string operation, HttpResponseMessage response)
    {
        var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
        return new InvalidOperationException($"{operation} failed with status {status}");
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
