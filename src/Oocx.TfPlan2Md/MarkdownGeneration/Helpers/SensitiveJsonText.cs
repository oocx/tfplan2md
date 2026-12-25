using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Handles attributes that the plan holds as JSON text (<c>jsonencode</c>). Terraform marks such a text only as a whole, so
/// the values in it are compared one by one. Views show the AzApi payloads value by value, so their marks are kept below
/// the text; in every other text, <see cref="SensitiveTextMask"/> replaces the hidden values.
/// Related issue: docs/issues/174-json-text-leak-and-duplicate-variables/analysis.md.
/// </summary>
internal static class SensitiveJsonText
{
    /// <summary>Start of the names of all AzApi resource types.</summary>
    private const string AzApiTypePrefix = "azapi_";

    /// <summary>The AzApi attributes whose text is shown value by value.</summary>
    private static readonly string[] AzApiPayloads = ["body", "output"];

    /// <summary>
    /// Returns the attributes of a resource type whose JSON text is shown value by value.
    /// </summary>
    /// <param name="resourceType">The resource type.</param>
    /// <returns>The attribute names; empty for resources that show every text as one value.</returns>
    internal static IReadOnlyList<string> AttributesOf(string? resourceType)
        => resourceType?.StartsWith(AzApiTypePrefix, StringComparison.Ordinal) == true ? AzApiPayloads : [];

    /// <summary>
    /// Parses JSON text that holds an object or a list.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The object or list, or <c>null</c> for any other text.</returns>
    internal static JsonElement? TryParse(string? text)
    {
        if (text is null || text.AsSpan().TrimStart() is not ['{' or '[', ..])
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return IsReadable(document.RootElement) ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Returns whether all names and texts can be read. JSON allows an escape for half of a surrogate pair, which is no text.
    /// </summary>
    private static bool IsReadable(JsonElement value)
    {
        try
        {
            return value.ValueKind switch
            {
                JsonValueKind.Object => value.EnumerateObject().All(property => property.Name is not null && IsReadable(property.Value)),
                JsonValueKind.Array => value.EnumerateArray().All(IsReadable),
                JsonValueKind.String => value.GetString() is not null,
                _ => true
            };
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// Returns the marks for views that show a text as one value: a text that contains a marked value is marked as a whole.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="marks">The marks of the state.</param>
    /// <returns>The marks, which are the given ones when no text contains a marked value.</returns>
    internal static object? MarkWholeTexts(object? state, object? marks)
    {
        if (state is not JsonElement { ValueKind: JsonValueKind.Object } attributes
            || marks is not JsonElement { ValueKind: JsonValueKind.Object } own)
        {
            return marks;
        }

        var texts = own.EnumerateObject()
            .Where(mark => mark.Value.ValueKind != JsonValueKind.True
                && SensitiveStateMasker.HasTrueMark(mark.Value)
                && attributes.TryGetProperty(mark.Name, out var value)
                && value.ValueKind == JsonValueKind.String)
            .Select(mark => mark.Name)
            .ToList();
        if (texts.Count == 0)
        {
            return marks;
        }

        var node = SensitiveMarkJson.Read(marks);
        texts.ForEach(name => node.Property(name).Mark());
        return SensitiveMarkJson.ToJson(node);
    }
}
