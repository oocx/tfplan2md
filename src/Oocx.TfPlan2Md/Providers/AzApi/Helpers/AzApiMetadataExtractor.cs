using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzApi.Helpers.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzApi.Helpers;

/// <summary>
/// Extracts AzAPI resource metadata from Terraform before/after state payloads.
/// Related feature: docs/features/028-azapi-resource-template/specification.md.
/// </summary>
internal static class AzApiMetadataExtractor
{
    /// <summary>
    /// Extracts metadata for a resource change from the masked state, so sensitive metadata values (type, name,
    /// parent_id, location, tags, resource_id) show as <c>(sensitive)</c> in the metadata table and the type line
    /// (docs/issues/167-rendering-fixes/analysis.md, D5).
    /// </summary>
    /// <param name="change">Resource change model.</param>
    /// <returns>Extracted metadata.</returns>
    internal static AzApiMetadata Extract(ResourceChangeModel change)
    {
        var state = ResolveState(change);
        var dictionary = AzApiBodyFlattener.ToDictionary(state);

        var type = ReadString(dictionary, "type");
        var name = ReadString(dictionary, "name");
        var parentIdRaw = ReadString(dictionary, "parent_id");
        var location = ReadString(dictionary, "location");
        var resourceId = ReadString(dictionary, "resource_id");

        var parentId = string.IsNullOrWhiteSpace(parentIdRaw)
            ? null
            : AzureScopeParser.Parse(parentIdRaw).Summary;

        var tags = ExtractTags(dictionary);

        return new AzApiMetadata(type, name, parentId, location, tags, resourceId);
    }

    /// <summary>
    /// Gets the sensitivity structure of a top-level attribute. A whole-resource mark (<c>true</c>) applies to every
    /// attribute, so it is returned as is (docs/issues/167-rendering-fixes/analysis.md, D5).
    /// </summary>
    /// <param name="sensitive">The resource's <c>before_sensitive</c> or <c>after_sensitive</c> structure.</param>
    /// <param name="attribute">The top-level attribute name.</param>
    /// <returns>The attribute's sensitivity structure, or <c>null</c> when it has none.</returns>
    internal static object? AttributeSensitivity(object? sensitive, string attribute)
    {
        if (sensitive is JsonElement { ValueKind: JsonValueKind.True })
        {
            return sensitive;
        }

        TryGetProperty(sensitive, attribute, out var value);
        return value;
    }

    /// <summary>
    /// Tries reading a top-level property from a state object.
    /// </summary>
    /// <param name="state">State object.</param>
    /// <param name="propertyName">Property name.</param>
    /// <param name="value">Resolved value when present.</param>
    /// <returns><c>true</c> when a value is found.</returns>
    internal static bool TryGetProperty(object? state, string propertyName, out object? value)
    {
        var dictionary = AzApiBodyFlattener.ToDictionary(state);
        return dictionary.TryGetValue(propertyName, out value);
    }

    private static object? ResolveState(ResourceChangeModel change)
    {
        if (change.Action is TerraformActions.Delete or TerraformActions.Forget)
        {
            return change.MaskedBeforeJson;
        }

        return change.MaskedAfterJson ?? change.MaskedBeforeJson;
    }

    private static string? ReadString(IReadOnlyDictionary<string, object?> dictionary, string propertyName)
    {
        if (!dictionary.TryGetValue(propertyName, out var value) || value is null)
        {
            return null;
        }

        var text = value.ToString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static Dictionary<string, string>? ExtractTags(IReadOnlyDictionary<string, object?> dictionary)
    {
        if (!dictionary.TryGetValue("tags", out var tagsValue) || tagsValue is null)
        {
            return null;
        }

        var tagsMap = AzApiBodyFlattener.ToDictionary(tagsValue);
        if (tagsMap.Count == 0)
        {
            return null;
        }

        var normalized = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in tagsMap)
        {
            normalized[key] = value?.ToString() ?? string.Empty;
        }

        return normalized;
    }
}
