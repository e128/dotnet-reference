using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128326: Reports a <c lang="xml">PackageVersion</c> in <c lang="xml">Directory.Packages.props</c>
///     that sits below the highest patch version of the same .NET major line in the file.
/// </summary>
/// <remarks>
///     The rule reads the props file as an additional file. Packages that ship from one
///     servicing build publish every patch version together, so a lower pin mixes assemblies
///     that were not built against each other. A group is the pins that share a major version
///     and the same chain of <c lang="xml">Condition</c> attributes. A prerelease, a ranged or
///     floating version, a property reference, and a line before .NET 5 stay out.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CorePackageVersionAlignmentAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128326";

    internal const string TargetVersionKey = "TargetVersion";

    private const string FileName = "Directory.Packages.props";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Align core package versions",
        "'{0}' is pinned at {1} while other .NET packages in this file reach {2}. Align it to {2}.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "The .NET packages that ship from one servicing build publish every patch version together. "
        + "A Directory.Packages.props that pins one of them below the highest patch of the same major line "
        + "mixes assemblies that were not built against each other. The rule reads the file as an "
        + "additional file and compares pins that share a major version and the same Condition. "
        + "Independently versioned packages, a prerelease, a ranged or floating version, and a property "
        + "reference stay out.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterAdditionalFileAction(Analyze);
    }

    private static void Analyze(AdditionalFileAnalysisContext context)
    {
        var file = context.AdditionalFile;
        if (!string.Equals(Path.GetFileName(file.Path), FileName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var text = file.GetText(context.CancellationToken);
        if (text is null)
        {
            return;
        }

        var raw = text.ToString();
        if (!TryParse(raw, out var document))
        {
            return;
        }

        var groups = new Dictionary<string, List<Pin>>(StringComparer.Ordinal);
        foreach (var element in document.Descendants().Where(IsPackageVersion))
        {
            var pin = ReadPin(element, file.Path, text, raw);
            if (pin is null)
            {
                continue;
            }

            if (!groups.TryGetValue(pin.Group, out var members))
            {
                members = [];
                groups.Add(pin.Group, members);
            }

            members.Add(pin);
        }

        foreach (var members in groups.Values)
        {
            ReportGroup(in context, members);
        }
    }

    private static void ReportGroup(in AdditionalFileAnalysisContext context, List<Pin> members)
    {
        var target = members.Max(static pin => pin.Version);
        var targetText = target.ToString();

        foreach (var pin in members.Where(pin => pin.Version < target))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                pin.Location,
                ImmutableDictionary<string, string?>.Empty.Add(TargetVersionKey, targetText),
                pin.PackageId,
                pin.Version.ToString(),
                targetText));
        }
    }

    private static bool TryParse(string raw, out XDocument document)
    {
        try
        {
            document = XDocument.Parse(raw, LoadOptions.SetLineInfo);
            return true;
        }
        catch (XmlException)
        {
            document = new XDocument();
            return false;
        }
    }

    private static bool IsPackageVersion(XElement element)
    {
        return string.Equals(element.Name.LocalName, "PackageVersion", StringComparison.Ordinal);
    }

    private static Pin? ReadPin(XElement element, string path, SourceText text, string raw)
    {
        var packageId = (element.Attribute("Include") ?? element.Attribute("Update"))?.Value;
        var versionAttribute = element.Attribute("Version");
        if (packageId is null || versionAttribute is null)
        {
            return null;
        }

        if (!CorePackageTrain.Contains(packageId)
            || !CorePackageTrain.TryParseVersion(versionAttribute.Value, out var version)
            || !TryFindValueSpan(versionAttribute, text, raw, out var span))
        {
            return null;
        }

        var conditions = string.Join(
            "|",
            element.AncestorsAndSelf()
                .Select(static ancestor => ancestor.Attribute("Condition")?.Value.Trim())
                .Where(static condition => !string.IsNullOrEmpty(condition)));
        var group = version.Major.ToString(CultureInfo.InvariantCulture)
            + "."
            + version.Minor.ToString(CultureInfo.InvariantCulture)
            + "|"
            + conditions;
        var location = Location.Create(path, span, text.Lines.GetLinePositionSpan(span));
        return new Pin(packageId, version, group, location);
    }

    private static bool TryFindValueSpan(XAttribute attribute, SourceText text, string raw, out TextSpan span)
    {
        span = default;
        if (!TryFindValueStart(attribute, text, raw, out var start))
        {
            return false;
        }

        var quote = raw[start - 1];
        var end = raw.IndexOf(quote, start);
        if (end < 0)
        {
            return false;
        }

        span = TextSpan.FromBounds(start, end);
        return true;
    }

    private static bool TryFindValueStart(XAttribute attribute, SourceText text, string raw, out int start)
    {
        start = 0;
        if (!TryGetValueAttributeIndex(attribute, text, out var index)
            || !TryAdvanceTo(raw, ref index, '='))
        {
            return false;
        }

        index++;
        SkipWhitespace(raw, ref index);
        if (index >= raw.Length || raw[index] is not ('"' or '\''))
        {
            return false;
        }

        start = index + 1;
        return true;
    }

    private static bool TryGetValueAttributeIndex(XAttribute attribute, SourceText text, out int index)
    {
        index = 0;
        if (attribute is not IXmlLineInfo info || !info.HasLineInfo() || info.LineNumber > text.Lines.Count)
        {
            return false;
        }

        index = text.Lines[info.LineNumber - 1].Start + info.LinePosition - 1 + attribute.Name.LocalName.Length;
        return true;
    }

    private static bool TryAdvanceTo(string raw, ref int index, char value)
    {
        SkipWhitespace(raw, ref index);
        return index < raw.Length && raw[index] == value;
    }

    private static void SkipWhitespace(string raw, ref int index)
    {
        while (index < raw.Length && char.IsWhiteSpace(raw[index]))
        {
            index++;
        }
    }

    private sealed class Pin(string packageId, Version version, string group, Location location)
    {
        internal string PackageId { get; } = packageId;

        internal Version Version { get; } = version;

        internal string Group { get; } = group;

        internal Location Location { get; } = location;
    }
}
