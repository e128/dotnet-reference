using System;
using System.Collections.Immutable;
using System.Globalization;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Decides which central package versions belong to the .NET release train. Those
///     packages ship from one servicing build, so every patch version exists for every
///     member. A file that pins two patch levels of one major line mixes assemblies that
///     the same build produced to work together.
/// </summary>
/// <remarks>
///     The catalog is explicit. Packages under the same prefixes can version on their own
///     cadence, and a rule that grouped them would demand versions that do not exist.
/// </remarks>
internal static class CorePackageTrain
{
    private const int FirstLockstepMajor = 9;

    private const int VersionPartCount = 3;

    private const int MajorIndex = 0;

    private const int MinorIndex = 1;

    private const int PatchIndex = 2;

    private static readonly ImmutableArray<string> Families =
    [
        "Microsoft.Extensions",
        "Microsoft.AspNetCore",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.Data.Sqlite",
        "Microsoft.Bcl",
        "System.Composition",
        "System.ComponentModel.Composition",
        "System.DirectoryServices",
        "System.Security.Cryptography.Pkcs",
        "System.Security.Cryptography.ProtectedData",
        "System.Security.Cryptography.Xml",
        "System.Collections.Immutable",
        "System.Configuration.ConfigurationManager",
        "System.Data.Odbc",
        "System.Data.OleDb",
        "System.Diagnostics.DiagnosticSource",
        "System.Diagnostics.EventLog",
        "System.Diagnostics.PerformanceCounter",
        "System.Drawing.Common",
        "System.Formats.Asn1",
        "System.Formats.Cbor",
        "System.IO.Hashing",
        "System.IO.Packaging",
        "System.IO.Pipelines",
        "System.IO.Ports",
        "System.Linq.AsyncEnumerable",
        "System.Management",
        "System.Memory.Data",
        "System.Net.Http.Json",
        "System.Net.ServerSentEvents",
        "System.Numerics.Tensors",
        "System.Reflection.Context",
        "System.Reflection.Metadata",
        "System.Reflection.MetadataLoadContext",
        "System.Resources.Extensions",
        "System.Runtime.Caching",
        "System.Runtime.Serialization.Formatters",
        "System.Security.Permissions",
        "System.ServiceModel.Syndication",
        "System.ServiceProcess.ServiceController",
        "System.CodeDom",
        "System.Text.Encoding.CodePages",
        "System.Text.Encodings.Web",
        "System.Text.Json",
        "System.Threading.AccessControl",
        "System.Threading.Channels",
        "System.Threading.Tasks.Dataflow",
        "System.Windows.Extensions"
    ];

    private static readonly ImmutableArray<string> Independent =
    [
        "Microsoft.Extensions.AI",
        "Microsoft.Extensions.Azure",
        "Microsoft.Extensions.Caching.Hybrid",
        "Microsoft.Extensions.Compliance",
        "Microsoft.Extensions.Configuration.AzureAppConfiguration",
        "Microsoft.Extensions.DataIngestion",
        "Microsoft.Extensions.DependencyInjection.AutoActivation",
        "Microsoft.Extensions.Diagnostics.ResourceMonitoring",
        "Microsoft.Extensions.Diagnostics.Testing",
        "Microsoft.Extensions.Hosting.Testing",
        "Microsoft.Extensions.Http.Diagnostics",
        "Microsoft.Extensions.Http.Resilience",
        "Microsoft.Extensions.Logging.Log4Net",
        "Microsoft.Extensions.Options.Contextual",
        "Microsoft.Extensions.Resilience",
        "Microsoft.Extensions.ServiceDiscovery",
        "Microsoft.Extensions.Telemetry",
        "Microsoft.Extensions.TimeProvider.Testing",
        "Microsoft.Extensions.VectorData",
        "Microsoft.AspNetCore.Authentication.AzureAD.UI",
        "Microsoft.AspNetCore.Authentication.AzureADB2C.UI",
        "Microsoft.AspNetCore.Mvc.Versioning",
        "Microsoft.AspNetCore.OData",
        "Microsoft.AspNetCore.Razor.Language",
        "Microsoft.AspNetCore.SystemWebAdapters",
        "Microsoft.Extensions.AmbientMetadata.Application",
        "Microsoft.Extensions.AsyncState",
        "Microsoft.Extensions.AuditReports",
        "Microsoft.Extensions.Diagnostics.ExceptionSummarization",
        "Microsoft.Extensions.Diagnostics.HealthChecks.Common",
        "Microsoft.Extensions.Diagnostics.HealthChecks.ResourceUtilization",
        "Microsoft.Extensions.ObjectPool.DependencyInjection",
        "Microsoft.Extensions.StaticAnalysis"
    ];

    internal static bool Contains(string packageId)
    {
        return Matches(Families, packageId) && !Matches(Independent, packageId);
    }

    internal static bool TryParseVersion(string text, out Version version)
    {
        version = new Version();
        var parts = text.Split('.');
        if (parts.Length is not VersionPartCount
            || !int.TryParse(parts[MajorIndex], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || !int.TryParse(parts[MinorIndex], NumberStyles.None, CultureInfo.InvariantCulture, out var minor)
            || !int.TryParse(parts[PatchIndex], NumberStyles.None, CultureInfo.InvariantCulture, out var patch)
            || major < FirstLockstepMajor)
        {
            return false;
        }

        version = new Version(major, minor, patch);
        return true;
    }

    private static bool Matches(ImmutableArray<string> prefixes, string packageId)
    {
        foreach (var prefix in prefixes)
        {
            if (packageId.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                || (packageId.Length > prefix.Length
                    && packageId[prefix.Length] == '.'
                    && packageId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }
}
