using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Reporting.Links;

/// <summary>
/// Reads the IDs and names of a resource from its masked states.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </remarks>
internal static class ResourceIdentifiers
{
    /// <summary>The shortest ID that is no GUID: a shorter one, such as a name or a number, can belong to anything.</summary>
    private const int MinIdLength = 20;

    /// <summary>
    /// Returns whether a resource shows a value in one of its top-level attributes, before or after the change.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> when it does; never for a masked value.</returns>
    internal static bool Shows(ResourceChangeModel resource, string value)
        => new[] { resource.MaskedBeforeJson, resource.MaskedAfterJson }
            .SelectMany(TopLevelStrings)
            .Any(property => string.Equals(property.Value, value, StringComparison.Ordinal));

    /// <summary>
    /// Reads the IDs of a resource: its own ID, the object and client ID of a directory object, and the principal ID of
    /// a managed identity.
    /// </summary>
    /// <param name="state">A masked state.</param>
    /// <returns>The IDs.</returns>
    internal static IEnumerable<string> Of(object? state)
    {
        var strings = TopLevelStrings(state).ToList();
        var isIdentity = strings.Exists(property => property.Name == "client_id");
        foreach (var (name, value) in strings)
        {
            // Other resources have a principal_id too, but it is the ID of someone else, as in a role assignment.
            var isId = name is "id" or "object_id" or "client_id" || (name == "principal_id" && isIdentity);

            // A resource that only connects others can take over the ID of one of them.
            var isBorrowed = name == "id" && strings.Exists(property => property.Name is not ("id" or "object_id" or "client_id" or "principal_id")
                && string.Equals(property.Value, value, StringComparison.OrdinalIgnoreCase));
            if (isId && !isBorrowed && IsUnique(value))
            {
                yield return value;
            }
        }
    }

    /// <summary>
    /// Checks whether a value has the form of an ID that belongs to one object only.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> for a GUID, a path or an ARN.</returns>
    private static bool IsUnique(string value)
        => Guid.TryParseExact(value, "D", out _) || (value.Length >= MinIdLength && value.AsSpan().ContainsAny('/', ':'));

    /// <summary>
    /// Lists the visible texts among the top-level attributes of a state.
    /// </summary>
    /// <param name="state">A masked state.</param>
    /// <returns>The attributes with their texts.</returns>
    private static IEnumerable<(string Name, string Value)> TopLevelStrings(object? state)
        => state is JsonElement { ValueKind: JsonValueKind.Object } json
            ? json.EnumerateObject()
                .Where(property => property.Value.ValueKind == JsonValueKind.String)
                .Select(property => (property.Name, Value: property.Value.GetString()!))
                .Where(property => property.Value.Length > 0 && !ElementState.IsMasked(property.Value))
            : [];
}
