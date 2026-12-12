using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Provides helpers for detecting Terraform <c>after_unknown</c> values.
/// </summary>
/// <remarks>
/// The Terraform plan JSON can represent unknown post-apply values either as a root boolean
/// (<c>after_unknown: true</c>) or as a nested object/array tree where leaf nodes are
/// <see langword="true"/> for unknown attributes.
/// Related feature: docs/features/102-known-after-apply-rendering/specification.md.
/// </remarks>
internal static class AfterUnknownHelper
{
    /// <summary>
    /// Determines whether the whole resource is marked unknown after apply.
    /// </summary>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> value from Terraform plan JSON.</param>
    /// <returns><see langword="true"/> when <paramref name="afterUnknown"/> is a root boolean true; otherwise <see langword="false"/>.</returns>
    internal static bool IsWholeResourceUnknownAfterApply(object? afterUnknown)
    {
        if (!TryGetJsonElement(afterUnknown, out var root))
        {
            return false;
        }

        return root.ValueKind == JsonValueKind.True;
    }

    /// <summary>
    /// Determines whether a structured attribute path is marked unknown after apply.
    /// </summary>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> value from Terraform plan JSON.</param>
    /// <param name="path">Structured path to inspect.</param>
    /// <returns><see langword="true"/> if the path or one of its parent subtrees is marked unknown; otherwise <see langword="false"/>.</returns>
    internal static bool IsAttributeUnknownAfterApply(object? afterUnknown, AttributePath? path)
    {
        if (path is null or { IsEmpty: true } || !TryGetJsonElement(afterUnknown, out var current))
        {
            return false;
        }

        foreach (var segment in path.Segments)
        {
            if (current.ValueKind == JsonValueKind.True)
            {
                return true;
            }

            if (!TryMoveNext(current, segment, out current))
            {
                return false;
            }
        }

        return current.ValueKind == JsonValueKind.True;
    }

    /// <summary>
    /// Determines whether a flattened attribute key is marked unknown after apply.
    /// </summary>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> value from Terraform plan JSON.</param>
    /// <param name="flattenedKey">Flattened key, e.g. <c>tags.env</c>, <c>tags["kubernetes.io/app"]</c>, or <c>rules[0].priority</c>.</param>
    /// <returns><see langword="true"/> if the path or one of its parent subtrees is marked unknown; otherwise <see langword="false"/>.</returns>
    internal static bool IsAttributeUnknownAfterApply(object? afterUnknown, string flattenedKey)
        => AttributePath.TryParseDisplay(flattenedKey, out var path) && IsAttributeUnknownAfterApply(afterUnknown, path);

    /// <summary>
    /// Returns the <c>after_unknown</c> node at a structured path without throwing on malformed shapes.
    /// </summary>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> value from Terraform plan JSON.</param>
    /// <param name="path">Structured attribute path.</param>
    /// <returns>The node when the path resolves inside the tree; otherwise <see langword="null"/>.</returns>
    internal static JsonElement? TryGetNode(object? afterUnknown, AttributePath? path)
    {
        if (path is null or { IsEmpty: true } || !TryGetJsonElement(afterUnknown, out var current))
        {
            return null;
        }

        foreach (var segment in path.Segments)
        {
            if (!TryMoveNext(current, segment, out current))
            {
                return null;
            }
        }

        return current;
    }

    /// <summary>
    /// Returns the <c>after_unknown</c> node at a flattened path without throwing on malformed shapes.
    /// </summary>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> value from Terraform plan JSON.</param>
    /// <param name="flattenedKey">Flattened key, e.g. <c>rules[0].prefixes</c>.</param>
    /// <returns>The node when the path resolves inside the tree; otherwise <see langword="null"/>.</returns>
    internal static JsonElement? TryGetNode(object? afterUnknown, string flattenedKey)
        => AttributePath.TryParseDisplay(flattenedKey, out var path) ? TryGetNode(afterUnknown, path) : null;

    /// <summary>
    /// Tries to move to the next path segment in an <c>after_unknown</c> tree.
    /// </summary>
    /// <param name="current">Current node in the JSON tree.</param>
    /// <param name="segment">Next path segment.</param>
    /// <param name="next">Resolved next node when successful.</param>
    /// <returns><see langword="true"/> when segment resolution succeeds; otherwise <see langword="false"/>.</returns>
    private static bool TryMoveNext(JsonElement current, AttributePathSegment segment, out JsonElement next)
    {
        next = default;

        if (segment.Kind == AttributePathSegmentKind.Index)
        {
            if (current.ValueKind != JsonValueKind.Array || segment.Index < 0 || segment.Index >= current.GetArrayLength())
            {
                return false;
            }

            next = current[segment.Index];
            return true;
        }

        if (segment.Kind == AttributePathSegmentKind.Property && current.ValueKind == JsonValueKind.Object)
        {
            return current.TryGetProperty(segment.Name!, out next);
        }

        return false;
    }

    /// <summary>
    /// Tries to normalize the incoming unknown object into a <see cref="JsonElement"/>.
    /// </summary>
    /// <param name="afterUnknown">Raw unknown object.</param>
    /// <param name="element">Parsed JSON element when successful.</param>
    /// <returns><see langword="true"/> when the input is a <see cref="JsonElement"/>; otherwise <see langword="false"/>.</returns>
    private static bool TryGetJsonElement(object? afterUnknown, out JsonElement element)
    {
        if (afterUnknown is JsonElement jsonElement)
        {
            element = jsonElement;
            return true;
        }

        if (afterUnknown is bool boolValue)
        {
            using var document = JsonDocument.Parse(boolValue ? "true" : "false");
            element = document.RootElement.Clone();
            return true;
        }

        element = default;
        return false;
    }
}
