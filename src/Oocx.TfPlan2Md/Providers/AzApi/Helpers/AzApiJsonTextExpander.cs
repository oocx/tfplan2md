using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Payloads;
using Oocx.TfPlan2Md.Reporting.Tables;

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
    /// <summary>The text of a value known only after apply, as the report model writes it.</summary>
    private const string KnownAfterApply = "(known after apply)";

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
        var (beforeMarks, afterMarks) = Marks(change, before, after);
        var rows = change.AttributeChanges.Where(row => !expanded.Any(payload => PayloadPaths.MatchesPathPrefix(row.Name, payload))).ToList();
        foreach (var payload in payloads.Where(expanded.Contains))
        {
            rows.AddRange(Rows(change, (before, beforeMarks), (after, afterMarks), payload, ignoreAzureIdCaseChanges, includeUnchanged));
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
            BeforeSensitive = beforeMarks,
            AfterSensitive = afterMarks,
            AfterUnknown = change.AfterUnknown,
            ShowSensitive = change.ShowSensitive,
            ReplacePaths = change.ReplacePaths,
            CodeAnalysisFindings = change.CodeAnalysisFindings,
            ResourceChange = change.ResourceChange,
            NamedElements = change.NamedElements,
        };
    }

    /// <summary>
    /// Returns whether a payload is JSON text on a side and readable on the other one. A payload known only after
    /// apply keeps its row, which says so.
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
    /// Adds the values that are known only after apply, by the marks of Terraform's <c>after_unknown</c>: they are missing
    /// in the planned state and would read as removed.
    /// </summary>
    /// <param name="mark">The mark at a path.</param>
    /// <param name="path">The path; empty for the payload itself.</param>
    /// <param name="values">The planned values, which get the unknown ones.</param>
    private static void AddUnknown(JsonElement? mark, string path, Dictionary<string, string?> values)
    {
        switch (mark)
        {
            case { ValueKind: JsonValueKind.True } when path.Length > 0:
                values[path] = KnownAfterApply;
                break;
            case { ValueKind: JsonValueKind.Object } obj:
                foreach (var property in obj.EnumerateObject())
                {
                    AddUnknown(property.Value, Child(path, property.Name), values);
                }

                break;
            case { ValueKind: JsonValueKind.Array } array:
                var index = 0;
                foreach (var item in array.EnumerateArray())
                {
                    AddUnknown(item, Item(path, index++), values);
                }

                break;
        }
    }

    /// <summary>Returns the path of a property.</summary>
    /// <param name="path">The path of the object; empty for the payload itself.</param>
    /// <param name="name">The property.</param>
    /// <returns>The path.</returns>
    private static string Child(string path, string name) => path.Length == 0 ? name : path + "." + name;

    /// <summary>Returns the path of a list item.</summary>
    /// <param name="path">The path of the list.</param>
    /// <param name="index">The position.</param>
    /// <returns>The path.</returns>
    private static string Item(string path, int index) => path + "[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]";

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
    /// Returns the marks of both parsed states. The report shares the marks of equal values before it renders, but it
    /// sees JSON text as one value, so the values inside it are shared here.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="before">The parsed state before the change.</param>
    /// <param name="after">The parsed state after the change.</param>
    /// <returns>The marks before and after the change.</returns>
    private static (object? Before, object? After) Marks(ResourceChangeModel change, JsonElement? before, JsonElement? after)
    {
        var states = new[] { new SensitiveState(before, change.BeforeSensitive), new SensitiveState(after, change.AfterSensitive) };
        SensitiveState.HideOldValues(states);
        return (states[0].ResultingMarks(), states[1].ResultingMarks());
    }

    /// <summary>
    /// Compares the two sides of a payload value by value. A value is masked on the side that marks it.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="before">The parsed state before the change and its sensitivity marks.</param>
    /// <param name="after">The parsed state after the change and its sensitivity marks.</param>
    /// <param name="payload">The payload attribute.</param>
    /// <param name="ignoreAzureIdCaseChanges">Whether resource IDs that differ only in casing count as equal.</param>
    /// <param name="includeUnchanged">Whether unchanged values get rows.</param>
    /// <returns>The rows, in path order of the after side and then the before side.</returns>
    private static IEnumerable<AttributeChangeModel> Rows(ResourceChangeModel change, (JsonElement? State, object? Marks) before, (JsonElement? State, object? Marks) after, string payload, bool ignoreAzureIdCaseChanges, bool includeUnchanged)
    {
        var oldValues = Leaves(before.State, payload);
        var newValues = Leaves(after.State, payload);
        AddUnknown(Property(change.AfterUnknown as JsonElement?, payload), string.Empty, newValues);
        var beforeMarks = AzApiSensitivityHelper.Flatten(AzApiMetadataExtractor.AttributeSensitivity(before.Marks, payload));
        var afterMarks = AzApiSensitivityHelper.Flatten(AzApiMetadataExtractor.AttributeSensitivity(after.Marks, payload));
        var oneSided = change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget;
        foreach (var path in newValues.Keys.Concat(oldValues.Keys.Where(path => !newValues.ContainsKey(path))))
        {
            var oldValue = oldValues.GetValueOrDefault(path);
            var newValue = newValues.GetValueOrDefault(path);
            var equal = AreEqual(oldValue, newValue, ignoreAzureIdCaseChanges);
            if ((equal && !oneSided && !includeUnchanged) || IsReplacedByContent(path, oldValue, newValues) || IsReplacedByContent(path, newValue, oldValues))
            {
                continue;
            }

            var hidden = change.ShowSensitive
                ? (Before: false, After: false)
                : SensitivityHelper.HiddenSides(
                    AzApiSensitivityHelper.IsPathSensitive(path, beforeMarks),
                    AzApiSensitivityHelper.IsPathSensitive(path, afterMarks),
                    oldValue is not null,
                    newValue is not null);
            var shownOld = Mask(oldValue, hidden.Before);
            var shownNew = Mask(newValue, hidden.After);
            yield return new AttributeChangeModel
            {
                Name = payload + "." + path,
                Before = shownOld,
                After = shownNew,
                IsSensitive = hidden.Before || hidden.After,
                IsLarge = PayloadPaths.IsLarge(shownOld) || PayloadPaths.IsLarge(shownNew),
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
            CollectLeaves(root, string.Empty, leaves);
        }

        return leaves;
    }

    /// <summary>
    /// Collects the values below a node. An empty object or list is a value too (<c>{}</c>, <c>[]</c>), so a change
    /// between them, or their removal, has a row.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="path">Its path; empty for the payload itself.</param>
    /// <param name="leaves">The values found so far.</param>
    private static void CollectLeaves(JsonElement node, string path, Dictionary<string, string?> leaves)
    {
        var count = leaves.Count;
        if (node.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in node.EnumerateObject())
            {
                CollectLeaves(property.Value, Child(path, property.Name), leaves);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in node.EnumerateArray())
            {
                CollectLeaves(item, Item(path, index++), leaves);
            }
        }

        if (leaves.Count == count && path.Length > 0)
        {
            leaves[path] = ElementState.Scalar(node);
        }
    }

    /// <summary>
    /// Returns whether an empty object or list got content, or lost it: the rows of the content say so.
    /// </summary>
    /// <param name="path">The path of the value.</param>
    /// <param name="value">The value on one side.</param>
    /// <param name="others">The values on the other side.</param>
    /// <returns><c>true</c> to leave the row out.</returns>
    private static bool IsReplacedByContent(string path, string? value, Dictionary<string, string?> others)
        => value is "{}" or "[]" && others.Keys.Any(other => other.Length > path.Length && other.StartsWith(path, StringComparison.Ordinal) && other[path.Length] is '.' or '[');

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
