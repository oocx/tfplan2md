using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Decides whether a list of objects is matched by the elements' <c>name</c> (G1).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2).
/// </summary>
internal sealed class NamedListQualifier
{
    private const string NameProperty = "name";

    private static readonly Dictionary<string, string?> NoSensitivity = new(StringComparer.Ordinal);

    private readonly Dictionary<string, string?> _beforeSensitive;
    private readonly Dictionary<string, string?> _afterSensitive;
    private readonly object? _afterUnknown;

    /// <summary>
    /// Initializes a new instance of the <see cref="NamedListQualifier"/> class.
    /// </summary>
    /// <param name="beforeSensitive">The raw <c>before_sensitive</c> map.</param>
    /// <param name="afterSensitive">The raw <c>after_sensitive</c> map.</param>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> map.</param>
    internal NamedListQualifier(object? beforeSensitive, object? afterSensitive, object? afterUnknown)
    {
        _beforeSensitive = JsonFlattener.ConvertToFlatDictionary(beforeSensitive);
        _afterSensitive = JsonFlattener.ConvertToFlatDictionary(afterSensitive);
        _afterUnknown = afterUnknown;
    }

    /// <summary>
    /// Decides whether a list is matched by name (G1): every element on both sides is an object with a known,
    /// non-sensitive, non-empty string <c>name</c> that is unique within its side.
    /// </summary>
    /// <param name="beforePath">The indexed before-side list path, or <c>null</c>.</param>
    /// <param name="afterPath">The indexed after-side list path, or <c>null</c>.</param>
    /// <param name="before">The before-side list.</param>
    /// <param name="after">The after-side list.</param>
    /// <param name="beforeItems">The before-side elements.</param>
    /// <param name="afterItems">The after-side elements.</param>
    /// <returns><c>true</c> when the list is matched by name.</returns>
    internal bool Qualifies(
        string? beforePath,
        string? afterPath,
        JsonElement? before,
        JsonElement? after,
        IReadOnlyList<JsonElement> beforeItems,
        IReadOnlyList<JsonElement> afterItems)
    {
        if (!IsArrayOrEmpty(before) || !IsArrayOrEmpty(after) || beforeItems.Count + afterItems.Count == 0)
        {
            return false;
        }

        if (!HasUniqueNames(beforeItems) || !HasUniqueNames(afterItems))
        {
            return false;
        }

        if (afterPath is not null)
        {
            if (AfterUnknownHelper.IsAttributeUnknownAfterApply(_afterUnknown, afterPath))
            {
                return false;
            }

            for (var index = 0; index < afterItems.Count; index++)
            {
                var elementPath = string.Create(CultureInfo.InvariantCulture, $"{afterPath}[{index}]");
                if (AfterUnknownHelper.IsAttributeUnknownAfterApply(_afterUnknown, elementPath)
                    || AfterUnknownHelper.IsAttributeUnknownAfterApply(_afterUnknown, elementPath + "." + NameProperty))
                {
                    return false;
                }
            }
        }

        return !IsAnySensitive(beforePath, beforeItems.Count, _beforeSensitive)
            && !IsAnySensitive(afterPath, afterItems.Count, _afterSensitive);
    }

    private static bool IsAnySensitive(string? listPath, int count, Dictionary<string, string?> sensitivity)
    {
        if (listPath is null)
        {
            return false;
        }

        if (SensitivityHelper.IsSensitiveAttribute(listPath, sensitivity, NoSensitivity))
        {
            return true;
        }

        for (var index = 0; index < count; index++)
        {
            // The hierarchical check of the name path covers the element, the list and every ancestor.
            var namePath = string.Create(CultureInfo.InvariantCulture, $"{listPath}[{index}].{NameProperty}");
            if (SensitivityHelper.IsSensitiveAttribute(namePath, sensitivity, NoSensitivity))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasUniqueNames(IReadOnlyList<JsonElement> items)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty(NameProperty, out var name)
                || name.ValueKind != JsonValueKind.String
                || string.IsNullOrEmpty(name.GetString())
                || !names.Add(name.GetString()!))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsArrayOrEmpty(JsonElement? side)
        => side is null or { ValueKind: JsonValueKind.Array or JsonValueKind.Null };
}
