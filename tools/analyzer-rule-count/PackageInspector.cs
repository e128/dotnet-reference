using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Buffers;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Tools;

internal sealed class PackageInspector
{
    private const string AnalyzerFolder = "analyzers";
    private const string FlatContainerRoot = "https://api.nuget.org/v3-flatcontainer";
    private const long MaxPackageDownload = 64L * 1024 * 1024;

    private const int BandMultiplier = 100;

    private static readonly SearchValues<char> PathSeparators = SearchValues.Create("/\\");

    private static readonly SocketsHttpHandler Handler = new()
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    };

    private static readonly HttpClient Client = new(Handler);

    private readonly string _root;
    private readonly SeverityPolicy _policy;

    internal PackageInspector(string root, SeverityPolicy policy)
    {
        _root = root;
        _policy = policy;
    }

    internal async Task<PackageRuleCount?> InspectAsync(PackagePin pin, CancellationToken cancellationToken)
    {
        var files = await AnalyzerFilesAsync(pin, cancellationToken).ConfigureAwait(false);
        if (files.Count is 0)
        {
            return null;
        }

        var label = $"{pin.Id} {pin.Version}";
        var descriptors = new Dictionary<string, DescriptorInfo>(StringComparer.OrdinalIgnoreCase);
        var assemblies = LoadAssemblies(files, label);
        foreach (var assembly in CollectionsMarshal.AsSpan(assemblies))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Merge(descriptors, ReadAssemblyDescriptors(assembly, label));
        }

        return Count(pin.Id, pin.Version, descriptors);
    }

    internal PackageRuleCount InspectLocal(string packageId, string version, string assemblyPath)
    {
        var label = $"{packageId} {version}";
        var descriptors = new Dictionary<string, DescriptorInfo>(StringComparer.OrdinalIgnoreCase);
        var assembly = Load(assemblyPath, label);
        Merge(descriptors, ReadAssemblyDescriptors(assembly, label));
        return Count(packageId, version, descriptors);
    }

    private async Task<List<string>> AnalyzerFilesAsync(
        PackagePin pin,
        CancellationToken cancellationToken)
    {
        var cached = Path.Combine(HomeDirectory(), ".nuget", "packages", pin.Id.ToLowerInvariant(), pin.Version);
        if (Directory.Exists(Path.Combine(cached, AnalyzerFolder)))
        {
            return SelectAnalyzerFiles(cached);
        }

        var scratch = Path.Combine(
            _root, ".opencode", "tmp", "analyzer-rule-count", pin.Id.ToLowerInvariant(), pin.Version);
        if (!Directory.Exists(scratch))
        {
            await DownloadAsync(pin, scratch, cancellationToken).ConfigureAwait(false);
        }

        return SelectAnalyzerFiles(scratch);
    }

    private static string DownloadFailure(PackagePin pin, HttpResponseMessage response, long? length)
    {
        var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
        var lengthText = length?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
        return $"Package download failed for {pin.Id} {pin.Version}: status {status}, content length {lengthText}.";
    }

    private static bool IsAnalyzerEntry(ZipArchiveEntry entry)
    {
        return entry.FullName.StartsWith($"{AnalyzerFolder}/", StringComparison.Ordinal)
               && entry.FullName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
               && !entry.FullName.Contains("/vb/", StringComparison.Ordinal)
               && !entry.FullName.Contains("..", StringComparison.Ordinal);
    }

    private static async Task DownloadAsync(PackagePin pin, string scratch, CancellationToken cancellationToken)
    {
        var lower = pin.Id.ToLowerInvariant();
        var url = new Uri($"{FlatContainerRoot}/{lower}/{pin.Version}/{lower}.{pin.Version}.nupkg");
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        var length = response.Content.Headers.ContentLength;
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(DownloadFailure(pin, response, length));
        }

        if (length > MaxPackageDownload)
        {
            throw new InvalidOperationException(DownloadFailure(pin, response, length));
        }

        var bytes = await BoundedHttpContentReader.ReadAsync(response.Content, MaxPackageDownload, cancellationToken).ConfigureAwait(false);

        Directory.CreateDirectory(scratch);
        var nupkg = Path.Combine(scratch, "package.nupkg");
        await File.WriteAllBytesAsync(nupkg, bytes, cancellationToken).ConfigureAwait(false);

        await using var payload = new MemoryStream(bytes);
        await using var archive = new ZipArchive(payload, ZipArchiveMode.Read, leaveOpen: true);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsAnalyzerEntry(entry))
            {
                continue;
            }

            var destination = Path.GetFullPath(
                Path.Combine(scratch, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            var contained = Path.GetFullPath(scratch) + Path.DirectorySeparatorChar;
            if (!destination.StartsWith(contained, StringComparison.Ordinal))
            {
                continue;
            }

            var directory = Path.GetDirectoryName(destination);
            if (directory is not null)
            {
                Directory.CreateDirectory(directory);
            }

            await using var input = await entry.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
            await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
        }
    }

    private static List<string> SelectAnalyzerFiles(string packageDirectory)
    {
        var analyzerDirectory = Path.Combine(packageDirectory, AnalyzerFolder);
        if (!Directory.Exists(analyzerDirectory))
        {
            return [];
        }

        return
        [
            .. Directory.EnumerateFiles(analyzerDirectory, "*.dll", SearchOption.AllDirectories)
                .Where(IsCandidateFile)
                .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                .Select(static group => group.OrderByDescending(BandScore).ThenBy(static file => file.Length).First()),
        ];
    }

    private static bool IsCandidateFile(string file)
    {
        return !file.Contains(".resources.dll", StringComparison.OrdinalIgnoreCase)
               && !file.Contains("/vb/", StringComparison.Ordinal)
               && !Path.GetFileName(file).Contains("Fixes.dll", StringComparison.OrdinalIgnoreCase)
               && !Path.GetFileName(file).Contains("CodeFixes.dll", StringComparison.OrdinalIgnoreCase);
    }

    private static List<Assembly> LoadAssemblies(IEnumerable<string> files, string label)
    {
        var loaded = new List<Assembly>();
        foreach (var file in files)
        {
            loaded.Add(Load(file, label));
        }

        return loaded;
    }

    private static Assembly Load(string file, string label)
    {
        try
        {
            return AssemblyLoadContext.Default.LoadFromAssemblyPath(file);
        }
        catch (Exception exception) when (exception is BadImageFormatException
                                              or FileLoadException
                                              or FileNotFoundException)
        {
            throw new InvalidOperationException(
                $"Cannot load analyzer assembly '{Path.GetFileName(file)}' from {label}: {exception.Message}",
                exception);
        }
    }

    internal static IReadOnlyList<DescriptorInfo> Descriptors(string assemblyPath)
    {
        var label = Path.GetFileName(assemblyPath);
        var assembly = Load(assemblyPath, label);
        return ReadAssemblyDescriptors(assembly, label);
    }

    private static List<DescriptorInfo> ReadAssemblyDescriptors(Assembly assembly, string label)
    {
        var types = Types(assembly, label);
        var descriptors = new List<DescriptorInfo>(types.Length);
        foreach (var type in types)
        {
            var analyzer = TryCreateAnalyzer(type, label);
            if (analyzer is null)
            {
                continue;
            }

            descriptors.AddRange(ReadAnalyzerDescriptors(analyzer, label));
        }

        return descriptors;
    }

    private static Type[] Types(Assembly assembly, string label)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            var loaded = exception.Types.OfType<Type>().ToArray();
            if (Array.Exists(loaded, static type => typeof(DiagnosticAnalyzer).IsAssignableFrom(type)))
            {
                return loaded;
            }

            var messages = string.Join(
                "; ",
                exception.LoaderExceptions
                    .OfType<Exception>()
                    .Select(static item => item.Message)
                    .Distinct(StringComparer.Ordinal));
            throw new InvalidOperationException(
                $"Cannot load types from {label}: {messages}",
                exception);
        }
    }

    private static DiagnosticAnalyzer? TryCreateAnalyzer(Type type, string label)
    {
        if (!typeof(DiagnosticAnalyzer).IsAssignableFrom(type)
            || type.IsAbstract
            || type.ContainsGenericParameters)
        {
            return null;
        }

        try
        {
            return (DiagnosticAnalyzer?)Activator.CreateInstance(type, nonPublic: true);
        }
        catch (MissingMethodException)
        {
            return null;
        }
        catch (TargetInvocationException exception)
        {
            throw new InvalidOperationException(
                $"Cannot create analyzer {type.FullName} from {label}: {exception.InnerException?.Message ?? exception.Message}",
                exception);
        }
        catch (Exception exception) when (exception is MemberAccessException or TypeLoadException)
        {
            throw new InvalidOperationException(
                $"Cannot create analyzer {type.FullName} from {label}: {exception.Message}",
                exception);
        }
    }

    private static IEnumerable<DescriptorInfo> ReadAnalyzerDescriptors(DiagnosticAnalyzer analyzer, string label)
    {
        ImmutableArray<DiagnosticDescriptor> supported;
        try
        {
            supported = analyzer.SupportedDiagnostics;
        }
        catch (TargetInvocationException exception)
        {
            throw new InvalidOperationException(
                $"Analyzer {analyzer.GetType().FullName} from {label} failed to read SupportedDiagnostics: {exception.InnerException?.Message ?? exception.Message}",
                exception);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException(
                $"Analyzer {analyzer.GetType().FullName} from {label} failed to read SupportedDiagnostics: {exception.Message}",
                exception);
        }

        return RuleDescriptors(supported);
    }

    private static IEnumerable<DescriptorInfo> RuleDescriptors(ImmutableArray<DiagnosticDescriptor> supported)
    {
        foreach (var descriptor in supported)
        {
            if (descriptor.Id is not { Length: > 0 } id || !IsRuleId(id))
            {
                continue;
            }

            yield return new DescriptorInfo(
                id,
                descriptor.IsEnabledByDefault,
                descriptor.Category ?? string.Empty,
                SeverityName(descriptor.DefaultSeverity));
        }
    }

    private static void Merge(
        Dictionary<string, DescriptorInfo> target,
        IEnumerable<DescriptorInfo> descriptors)
    {
        foreach (var descriptor in descriptors)
        {
            if (target.TryGetValue(descriptor.Id, out var existing))
            {
                target[descriptor.Id] = existing with
                {
                    Enabled = existing.Enabled || descriptor.Enabled,
                    Category = existing.Category.Length > 0 ? existing.Category : descriptor.Category,
                    DefaultSeverity = existing.DefaultSeverity.Length > 0
                        ? existing.DefaultSeverity
                        : descriptor.DefaultSeverity,
                };
                continue;
            }

            target[descriptor.Id] = descriptor;
        }
    }

    private PackageRuleCount Count(
        string packageId,
        string version,
        Dictionary<string, DescriptorInfo> descriptors)
    {
        var atError = 0;
        var defaultOnAtError = 0;
        var promoted = 0;
        var belowRules = new List<string>(descriptors.Count);

        foreach (var (ruleId, descriptor) in descriptors)
        {
            var severity = _policy.Resolve(
                ruleId, descriptor.Category, descriptor.Enabled, descriptor.DefaultSeverity);
            if (!_policy.IsError(severity))
            {
                belowRules.Add($"{ruleId}={severity}");
                continue;
            }

            atError++;
            if (descriptor.Enabled)
            {
                defaultOnAtError++;
            }
            else
            {
                promoted++;
            }
        }

        belowRules.Sort(StringComparer.Ordinal);
        return new PackageRuleCount(
            packageId,
            version,
            descriptors.Count,
            atError,
            defaultOnAtError,
            promoted,
            belowRules.Count,
            belowRules);
    }

    private static bool IsRuleId(string id)
    {
        var index = 0;
        while (index < id.Length && char.IsAsciiLetter(id[index]))
        {
            index++;
        }

        if (index is 0 || index == id.Length)
        {
            return false;
        }

        var digits = index;
        while (index < id.Length && char.IsAsciiDigit(id[index]))
        {
            index++;
        }

        return index == id.Length && index > digits;
    }

    private static int BandScore(string path)
    {
        var index = path.LastIndexOf("roslyn", StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return 0;
        }

        var rest = path[(index + "roslyn".Length)..];
        var dot = rest.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0)
        {
            return 0;
        }

        var tail = rest.AsSpan(dot + 1);
        var separator = tail.IndexOfAny(PathSeparators);
        var minorEnd = separator < 0 ? rest.Length : dot + 1 + separator;

        if (!int.TryParse(rest[..dot], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || !int.TryParse(rest[(dot + 1)..minorEnd], NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
        {
            return 0;
        }

        return (major * BandMultiplier) + minor;
    }

    private static string SeverityName(DiagnosticSeverity severity)
    {
        return severity switch
        {
            DiagnosticSeverity.Error => "error",
            DiagnosticSeverity.Warning => "warning",
            DiagnosticSeverity.Info => "info",
            DiagnosticSeverity.Hidden => "hidden",
            _ => "hidden",
        };
    }

    private static string HomeDirectory()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }
}
