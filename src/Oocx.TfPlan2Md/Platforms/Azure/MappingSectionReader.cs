using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Platforms.Azure;

/// <summary>
/// Reads a mapping file section in either of its accepted shapes into an id-to-display-name map:
/// an object map (<c>{ "id": "name" }</c>) or an array of objects (<c>[{ "id": "…", "displayName": "…" }]</c>),
/// as produced by <c>az ad user|group|sp list --query "[].{id:id, displayName:displayName}"</c>.
/// </summary>
/// <remarks>
/// Array entries without a string <c>id</c> or <c>displayName</c> (matched case-insensitively) and object-map entries
/// with a <c>null</c> name are skipped; other properties are ignored.
/// Any other JSON shape is rejected with a <see cref="JsonException"/>.
/// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 5).
/// </remarks>
internal static class MappingSectionReader
{
    /// <summary>
    /// Reads a section.
    /// </summary>
    /// <param name="reader">The reader, positioned on the section value.</param>
    /// <returns>The id-to-display-name map, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static Dictionary<string, string>? Read(ref JsonBindingReader reader)
    {
        if (reader.ReadOptionalElement() is not { } section)
        {
            return null;
        }

        try
        {
            return section.ValueKind switch
            {
                JsonValueKind.Object => ReadObjectMap(section),
                JsonValueKind.Array => ReadEntryArray(section),
                _ => throw new JsonException("A mapping section must be an object map or an array of { \"id\", \"displayName\" } objects."),
            };
        }
        catch (InvalidOperationException exception)
        {
            // An escape such as \ud800 that is not a complete character.
            throw new JsonException("A mapping section contains an invalid text.", exception);
        }
    }

    /// <summary>
    /// Reads the object-map shape, in which each property name is an id and its string value the display name.
    /// </summary>
    /// <param name="section">The object.</param>
    /// <returns>The id-to-display-name map.</returns>
    private static Dictionary<string, string> ReadObjectMap(JsonElement section)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in section.EnumerateObject())
        {
            var id = entry.Name;
            switch (entry.Value.ValueKind)
            {
                case JsonValueKind.Null:
                    // A null display name is skipped like an incomplete array entry, instead of dropping the whole file.
                    break;
                case JsonValueKind.String:
                    result[id] = entry.Value.GetString()!;
                    break;
                default:
                    throw new JsonException($"The display name of mapping entry '{id}' must be a string.");
            }
        }

        return result;
    }

    /// <summary>
    /// Reads the array shape, in which each element is an object with <c>id</c> and <c>displayName</c>.
    /// </summary>
    /// <param name="section">The array.</param>
    /// <returns>The id-to-display-name map.</returns>
    private static Dictionary<string, string> ReadEntryArray(JsonElement section)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in section.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("Each mapping array entry must be an object with \"id\" and \"displayName\".");
            }

            var id = GetString(entry, "id");
            var displayName = GetString(entry, "displayName");
            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(displayName))
            {
                result[id] = displayName;
            }
        }

        return result;
    }

    /// <summary>
    /// Gets a string property of an array entry. The first match counts when a name is repeated.
    /// </summary>
    /// <param name="entry">The array entry.</param>
    /// <param name="propertyName">Name of the property to read.</param>
    /// <returns>The string value, or null when the property is missing or not a string.</returns>
    private static string? GetString(JsonElement entry, string propertyName)
    {
        // Matches the property name case-insensitively, like the rest of the mapping file (PascalCase "Id" and
        // "DisplayName" from PowerShell exports are accepted).
        var match = entry.EnumerateObject()
            .FirstOrDefault(property => string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase));
        return match.Value.ValueKind == JsonValueKind.String ? match.Value.GetString() : null;
    }
}
