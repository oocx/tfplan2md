using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Providers.AzApi.Helpers;

/// <summary>
/// Expands payloads that the plan holds as JSON text (<c>body = jsonencode({ … })</c> and <c>output</c> of azapi 1.x) into
/// one attribute row per value, so they read like the object payloads of azapi 2.x. Before, such a payload was one row
/// with the whole JSON text.
/// </summary>
/// <remarks>
/// Related features: docs/features/028-azapi-resource-template (JSON string bodies),
/// docs/features/171-html-output/architecture.md (§3.3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Rebuilds a resource model from its parsed state (docs/features/171-html-output/).")]
internal static class AzApiJsonTextExpander
{
    /// <summary>The longest value on one line that is not large, as in the attribute tables of the report.</summary>
    private const int LargeValueLength = 100;

    /// <summary>
    /// Returns the resource with its JSON text payloads expanded.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="payloads">The payload attributes.</param>
    /// <param name="ignoreAzureIdCaseChanges">Whether resource IDs that differ only in casing count as equal.</param>
    /// <param name="includeUnchanged">Whether unchanged values get rows.</param>
    /// <returns>The expanded form, or <paramref name="change"/> itself when no payload is JSON text.</returns>
    internal static ResourceChangeModel Expand(ResourceChangeModel change, IReadOnlyList<string> payloads, bool ignoreAzureIdCaseChanges, bool includeUnchanged)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(payloads);
        var before = change.BeforeJson as JsonElement?;
        var after = change.AfterJson as JsonElement?;
        var expanded = payloads.Where(payload => IsExpandable(change, before, after, payload)).ToHashSet(StringComparer.Ordinal);
        if (expanded.Count == 0)
        {
            return change;
        }

        before = Parsed(before, expanded);
        after = Parsed(after, expanded);
        var rows = change.AttributeChanges.Where(row => !expanded.Any(payload => AzApiAttributeOwnership.MatchesPathPrefix(row.Name, payload))).ToList();
        foreach (var payload in payloads.Where(expanded.Contains))
        {
            rows.AddRange(Rows(change, before, after, payload, ignoreAzureIdCaseChanges, includeUnchanged));
        }

        return new ResourceChangeModel
        {
            Address = change.Address,
            ModuleAddress = change.ModuleAddress,
            Type = change.Type,
            Name = change.Name,
            Deposed = change.Deposed,
            ProviderName = change.ProviderName,
            Action = change.Action,
            ActionSymbol = change.ActionSymbol,
            AttributeChanges = rows,
            BeforeJson = before,
            AfterJson = after,
            BeforeSensitive = change.BeforeSensitive,
            AfterSensitive = change.AfterSensitive,
            AfterUnknown = change.AfterUnknown,
            ShowSensitive = change.ShowSensitive,
            ReplacePaths = change.ReplacePaths,
            CodeAnalysisFindings = change.CodeAnalysisFindings,
            ResourceChange = change.ResourceChange,
            NamedElements = change.NamedElements,
        };
    }

    /// <summary>
    /// Returns whether a payload is JSON text on a side and readable on the other one. A payload known only after apply
    /// keeps its row, which says so.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="before">The state before the change.</param>
    /// <param name="after">The state after the change.</param>
    /// <param name="payload">The payload attribute.</param>
    /// <returns><c>true</c> to expand the payload.</returns>
    private static bool IsExpandable(ResourceChangeModel change, JsonElement? before, JsonElement? after, string payload)
    {
        if (change.AttributeChanges.Any(row => string.Equals(row.Name, payload, StringComparison.Ordinal)
            && row.After?.StartsWith("(known after apply", StringComparison.Ordinal) == true))
        {
            return false;
        }

        var sides = new[] { Property(before, payload), Property(after, payload) }.OfType<JsonElement>().Where(side => side.ValueKind != JsonValueKind.Null).ToList();
        return sides.Exists(side => side.ValueKind == JsonValueKind.String)
            && sides.TrueForAll(side => side.ValueKind == JsonValueKind.Object || (side.ValueKind == JsonValueKind.String && TryParse(side) is not null));
    }

    /// <summary>
    /// Returns a state with the named payloads parsed from their JSON text.
    /// </summary>
    /// <param name="state">The state with JSON text.</param>
    /// <param name="payloads">The payloads to parse.</param>
    /// <returns>The parsed form, or the state itself when it is no object.</returns>
    private static JsonElement? Parsed(JsonElement? state, HashSet<string> payloads)
    {
        if (state is not { ValueKind: JsonValueKind.Object } root)
        {
            return state;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var property in root.EnumerateObject())
            {
                writer.WritePropertyName(property.Name);
                var parsed = payloads.Contains(property.Name) && property.Value.ValueKind == JsonValueKind.String ? TryParse(property.Value) : null;
                (parsed ?? property.Value).WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Compares the two sides of a payload value by value. A value marked sensitive on either side is masked on both.
    /// </summary>
    /// <param name="change">The resource, whose sensitivity marks apply.</param>
    /// <param name="before">The parsed state before the change.</param>
    /// <param name="after">The parsed state after the change.</param>
    /// <param name="payload">The payload attribute.</param>
    /// <param name="ignoreAzureIdCaseChanges">Whether resource IDs that differ only in casing count as equal.</param>
    /// <param name="includeUnchanged">Whether unchanged values get rows.</param>
    /// <returns>The rows, in path order of the after side and then the before side.</returns>
    private static IEnumerable<AttributeChangeModel> Rows(ResourceChangeModel change, JsonElement? before, JsonElement? after, string payload, bool ignoreAzureIdCaseChanges, bool includeUnchanged)
    {
        var oldValues = Leaves(before, payload);
        var newValues = Leaves(after, payload);
        var marks = new[] { change.BeforeSensitive, change.AfterSensitive }
            .Select(sensitive => AzApiSensitivityHelper.Flatten(AzApiMetadataExtractor.AttributeSensitivity(sensitive, payload))).ToList();
        var oneSided = change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget;
        foreach (var path in newValues.Keys.Concat(oldValues.Keys.Where(path => !newValues.ContainsKey(path))))
        {
            var oldValue = oldValues.GetValueOrDefault(path);
            var newValue = newValues.GetValueOrDefault(path);
            var equal = AreEqual(oldValue, newValue, ignoreAzureIdCaseChanges);
            if (equal && !oneSided && !includeUnchanged)
            {
                continue;
            }

            var sensitive = marks.Exists(mark => AzApiSensitivityHelper.IsPathSensitive(path, mark));
            var masked = sensitive && !change.ShowSensitive;
            yield return new AttributeChangeModel
            {
                Name = payload + "." + path,
                Before = Mask(oldValue, masked),
                After = Mask(newValue, masked),
                IsSensitive = masked,
                IsLarge = !masked && (IsLarge(oldValue) || IsLarge(newValue)),
                IsUnchanged = equal,
            };
        }
    }

    /// <summary>
    /// Returns whether two values count as equal.
    /// </summary>
    /// <param name="before">The value before the change.</param>
    /// <param name="after">The value after the change.</param>
    /// <param name="ignoreAzureIdCaseChanges">Whether resource IDs that differ only in casing count as equal.</param>
    /// <returns><c>true</c> for equal values.</returns>
    private static bool AreEqual(string? before, string? after, bool ignoreAzureIdCaseChanges)
        => string.Equals(before, after, StringComparison.Ordinal)
            || (ignoreAzureIdCaseChanges && string.Equals(before, after, StringComparison.OrdinalIgnoreCase) && AzureScopeParser.IsAzureResourceId(after));

    /// <summary>
    /// Replaces a masked value by the placeholder; a missing value stays missing.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="masked">Whether the value is masked.</param>
    /// <returns>The value to show.</returns>
    private static string? Mask(string? value, bool masked) => masked && value is not null ? SensitiveValueTokens.Placeholder : value;

    /// <summary>
    /// Returns the values of a payload by path.
    /// </summary>
    /// <param name="state">The parsed state.</param>
    /// <param name="payload">The payload attribute.</param>
    /// <returns>The values, in document order.</returns>
    private static Dictionary<string, string?> Leaves(JsonElement? state, string payload)
    {
        var leaves = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (Property(state, payload) is { ValueKind: JsonValueKind.Object } root)
        {
            foreach (var property in AzApiBodyFlattener.Flatten(root))
            {
                leaves[property.Path] = property.Value?.ToString();
            }
        }

        return leaves;
    }

    /// <summary>
    /// Returns whether a value is shown below the table: it has several lines, or is long and not an Azure resource ID,
    /// which the report shows in its short readable form.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> for a large value.</returns>
    internal static bool IsLarge(string? value)
        => value is not null && (value.AsSpan().ContainsAny('\n', '\r') || (value.Length > LargeValueLength && !AzureScopeParser.IsAzureResourceId(value)));

    /// <summary>
    /// Returns a top-level property of a state.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value, or <c>null</c>.</returns>
    private static JsonElement? Property(JsonElement? state, string name)
        => state is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty(name, out var value) ? value : null;

    /// <summary>
    /// Parses JSON text that holds an object.
    /// </summary>
    /// <param name="text">The string value.</param>
    /// <returns>The object, or <c>null</c> for any other text.</returns>
    private static JsonElement? TryParse(JsonElement text)
    {
        try
        {
            using var document = JsonDocument.Parse(text.GetString()!);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
