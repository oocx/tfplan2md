using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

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
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Reads two JSON shapes with the low-level reader by design.")]
internal sealed class MappingSectionJsonConverter : JsonConverter<Dictionary<string, string>>
{
    private const string IdProperty = "id";
    private const string DisplayNameProperty = "displayName";

    /// <inheritdoc />
    public override Dictionary<string, string>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.Null => null,
            JsonTokenType.StartObject => ReadObjectMap(ref reader),
            JsonTokenType.StartArray => ReadEntryArray(ref reader),
            _ => throw new JsonException("A mapping section must be an object map or an array of { \"id\", \"displayName\" } objects."),
        };
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Dictionary<string, string> value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        writer.WriteStartObject();
        foreach (var (id, displayName) in value)
        {
            writer.WriteString(id, displayName);
        }

        writer.WriteEndObject();
    }

    /// <summary>
    /// Reads the object-map shape, in which each property name is an id and its string value the display name.
    /// </summary>
    /// <param name="reader">Reader positioned on the start of the object.</param>
    /// <returns>The id-to-display-name map.</returns>
    private static Dictionary<string, string> ReadObjectMap(ref Utf8JsonReader reader)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var id = reader.GetString()!;
            reader.Read();
            if (reader.TokenType == JsonTokenType.Null)
            {
                // A null display name is skipped like an incomplete array entry, instead of dropping the whole file.
                continue;
            }

            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException($"The display name of mapping entry '{id}' must be a string.");
            }

            result[id] = reader.GetString()!;
        }

        return result;
    }

    /// <summary>
    /// Reads the array shape, in which each element is an object with <c>id</c> and <c>displayName</c>.
    /// </summary>
    /// <param name="reader">Reader positioned on the start of the array.</param>
    /// <returns>The id-to-display-name map.</returns>
    private static Dictionary<string, string> ReadEntryArray(ref Utf8JsonReader reader)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        using var document = JsonDocument.ParseValue(ref reader);
        foreach (var entry in document.RootElement.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("Each mapping array entry must be an object with \"id\" and \"displayName\".");
            }

            var id = GetString(entry, IdProperty);
            var displayName = GetString(entry, DisplayNameProperty);
            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(displayName))
            {
                result[id] = displayName;
            }
        }

        return result;
    }

    /// <summary>
    /// Gets a string property of an array entry.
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
