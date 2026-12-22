using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// One list element for <see cref="SensitiveMarkSharing"/>. Elements are compared by reference, so equal elements of one
/// list stay apart.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
/// <param name="value">The element's value.</param>
/// <param name="marks">The element's marks.</param>
/// <param name="identity">The text that identifies the element in the other state.</param>
/// <param name="isNamed">Whether <paramref name="identity"/> is the element's name.</param>
/// <param name="index">The element's position in its list.</param>
internal sealed class SensitiveListElement(JsonElement value, SensitiveMarkNode marks, string identity, bool isNamed, int index)
{
    /// <summary>Gets the element's value.</summary>
    internal JsonElement Value { get; } = value;

    /// <summary>Gets the element's marks.</summary>
    internal SensitiveMarkNode Marks { get; } = marks;

    /// <summary>Gets the text that identifies the element in the other state: its name, or its content.</summary>
    internal string Identity { get; } = identity;

    /// <summary>Gets a value indicating whether <see cref="Identity"/> is the element's name.</summary>
    internal bool IsNamed { get; } = isNamed;

    /// <summary>Gets the element's position in its list.</summary>
    internal int Index { get; } = index;

    /// <summary>
    /// Reads the objects and lists in a list with their marks and identities.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="marks">The marks of the list.</param>
    /// <returns>The elements in their order.</returns>
    internal static List<SensitiveListElement> ReadContainers(JsonElement list, SensitiveMarkNode marks)
        => list.EnumerateArray()
            .Select((value, index) => (value, index))
            .Where(item => item.value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            .Select(item => Read(item.value, marks.Item(item.index), item.index))
            .ToList();

    /// <summary>
    /// Returns the content of a named element without its name, which stays the same when the element is renamed.
    /// </summary>
    /// <returns>The content as text.</returns>
    internal string ContentWithoutName()
        => string.Join('\n', Value.EnumerateObject()
            .Where(property => property.Name != "name")
            .Select(property => $"{property.Name}:{CollectionValues.Compact(property.Value)}"));

    /// <summary>
    /// Reads one element.
    /// </summary>
    private static SensitiveListElement Read(JsonElement value, SensitiveMarkNode marks, int index)
    {
        var name = value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty("name", out var property)
            && property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;

        // Azure DevOps matches variable names without case, so names that differ only in case belong together.
        return string.IsNullOrEmpty(name)
            ? new SensitiveListElement(value, marks, "value:" + CollectionValues.Compact(value), isNamed: false, index)
            : new SensitiveListElement(value, marks, "name:" + name.ToUpperInvariant(), isNamed: true, index);
    }
}
