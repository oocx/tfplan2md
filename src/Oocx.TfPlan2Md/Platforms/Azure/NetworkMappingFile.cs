using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Reads the names of networks and addresses that <c>--network-mapping</c> gives.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§1, §8).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads and checks one file; most of the coupling is System.Text.Json and the kinds of file errors.")]
internal static class NetworkMappingFile
{
    private const int NamedProblems = 10;

    /// <summary>
    /// Reads the file. A problem never stops the report.
    /// </summary>
    /// <param name="path">The path of the file, or <c>null</c>.</param>
    /// <param name="entities">The names of the subscriptions, or <c>null</c>.</param>
    /// <param name="warnings">Gets the warnings.</param>
    /// <returns>The entries that can be used.</returns>
    internal static IReadOnlyList<NetworkMappingEntry> Load(string? path, AzureEntityMapper? entities, TextWriter warnings)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return [];
        }

        if (!File.Exists(path))
        {
            Warn("File not found");
            return [];
        }

        try
        {
            var problems = new List<string>();
            var entries = Parse(File.ReadAllText(path), entities, problems);
            if (entries is null)
            {
                Warn("The file has no list \"networks\"");
                return [];
            }

            foreach (var problem in problems.Take(NamedProblems))
            {
                warnings.WriteLine($"Warning: Network mapping file '{path}': {problem}");
            }

            if (problems.Count > NamedProblems)
            {
                warnings.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Warning: Network mapping file '{path}': {problems.Count - NamedProblems} more entries are ignored."));
            }

            return entries;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            Warn(exception.Message);
            return [];
        }

        void Warn(string problem) => warnings.WriteLine($"Warning: Could not read network mapping file '{path}': {problem}");
    }

    /// <summary>
    /// Reads the content of the file.
    /// </summary>
    /// <param name="json">The content.</param>
    /// <param name="entities">The names of the subscriptions, or <c>null</c>.</param>
    /// <param name="problems">Gets a text for each entry that cannot be used.</param>
    /// <returns>The entries, or <c>null</c> if the file has no list of them.</returns>
    /// <exception cref="JsonException">The content is not JSON.</exception>
    internal static IReadOnlyList<NetworkMappingEntry>? Parse(string json, AzureEntityMapper? entities, List<string> problems)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("networks", out var networks) || networks.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var entries = new List<NetworkMappingEntry>();
        var position = 0;
        foreach (var network in networks.EnumerateArray())
        {
            position++;
            if (Read(network, entities, out var problem) is { } entry)
            {
                entries.Add(entry);
            }
            else
            {
                problems.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Entry {position} is ignored: {problem}"));
            }
        }

        return entries;
    }

    private static NetworkMappingEntry? Read(JsonElement network, AzureEntityMapper? entities, out string problem)
    {
        problem = "it is not an object.";
        if (network.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var text = Text(network, "range");
        if (text is null || AddressRange.TryParseAny(text) is not { } range)
        {
            problem = text is null ? "it has no \"range\"." : $"\"{text}\" is not an address or a range.";
            return null;
        }

        if (range.Length == 0)
        {
            problem = $"\"{text}\" contains all addresses.";
            return null;
        }

        var id = Text(network, "resourceId");
        var resource = id is null ? null : NetworkResourceIds.Read(id, entities);
        if ((Text(network, "name") ?? resource?.Path[^1] ?? id) is not { } name)
        {
            problem = "it has neither \"name\" nor \"resourceId\".";
            return null;
        }

        return new NetworkMappingEntry(range, name, Text(network, "description"), id, resource)
        {
            IsNetwork = resource?.Kind is NetworkResourceIds.VirtualNetwork or NetworkResourceIds.Subnet,
        };
    }

    private static string? Text(JsonElement network, string name)
        => network.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? NetworkText.OneLine(value.GetString()) : null;
}
