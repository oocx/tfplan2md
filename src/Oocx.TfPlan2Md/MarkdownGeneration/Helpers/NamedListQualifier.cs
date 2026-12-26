using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Decides whether a list of objects is matched by the elements' <c>name</c> (G1).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2).
/// </summary>
internal sealed class NamedListQualifier
{
    /// <summary>The JSON property name used as element identity.</summary>
    private const string NameProperty = "name";

    /// <summary>Shared empty sensitivity dictionary used when querying a single side at a time.</summary>
    private static readonly Dictionary<AttributePath, string?> NoSensitivity = [];

    /// <summary>Flattened before-side sensitivity map.</summary>
    private readonly Dictionary<AttributePath, string?> _beforeSensitive;

    /// <summary>Flattened after-side sensitivity map.</summary>
    private readonly Dictionary<AttributePath, string?> _afterSensitive;

    /// <summary>Raw <c>after_unknown</c> JSON tree for the resource.</summary>
    private readonly object? _afterUnknown;

    /// <summary>
    /// Initializes a new instance of the <see cref="NamedListQualifier"/> class.
    /// </summary>
    /// <param name="beforeSensitive">The raw <c>before_sensitive</c> map.</param>
    /// <param name="afterSensitive">The raw <c>after_sensitive</c> map.</param>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> map.</param>
    internal NamedListQualifier(object? beforeSensitive, object? afterSensitive, object? afterUnknown)
    {
        _beforeSensitive = JsonFlattener.ConvertToFlatPathDictionary(beforeSensitive);
        _afterSensitive = JsonFlattener.ConvertToFlatPathDictionary(afterSensitive);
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
        AttributePath? beforePath,
        AttributePath? afterPath,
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
                var elementPath = afterPath.AppendIndex(index);
                if (AfterUnknownHelper.IsAttributeUnknownAfterApply(_afterUnknown, elementPath)
                    || AfterUnknownHelper.IsAttributeUnknownAfterApply(_afterUnknown, elementPath.AppendProperty(NameProperty)))
                {
                    return false;
                }
            }
        }

        return !IsAnySensitive(beforePath, beforeItems.Count, _beforeSensitive)
            && !IsAnySensitive(afterPath, afterItems.Count, _afterSensitive);
    }

    /// <summary>
    /// Checks whether a list, any ancestor of it, any element, or any element's <c>name</c> is marked sensitive.
    /// </summary>
    /// <param name="listPath">The indexed path of the list on one side, or <c>null</c>.</param>
    /// <param name="count">The number of elements on that side.</param>
    /// <param name="sensitivity">The flattened sensitivity map for that side.</param>
    /// <returns><c>true</c> if any sensitivity mark disqualifies name matching.</returns>
    private static bool IsAnySensitive(
        AttributePath? listPath,
        int count,
        Dictionary<AttributePath, string?> sensitivity)
    {
        if (listPath is null)
        {
            return false;
        }

        if (SensitivityHelper.IsSensitiveAttribute(listPath, null, sensitivity, NoSensitivity))
        {
            return true;
        }

        for (var index = 0; index < count; index++)
        {
            // The hierarchical check of the name path covers the element, the list and every ancestor.
            var namePath = listPath.AppendIndex(index).AppendProperty(NameProperty);
            if (SensitivityHelper.IsSensitiveAttribute(namePath, null, sensitivity, NoSensitivity))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks that every element is a JSON object with a non-empty string <c>name</c> that appears at most once.
    /// </summary>
    /// <param name="items">The elements on one side.</param>
    /// <returns><c>true</c> when all names are valid and unique.</returns>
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

    /// <summary>
    /// Determines whether a list value is absent, <c>null</c>, or a JSON array.
    /// </summary>
    /// <param name="side">The JSON node on one side.</param>
    /// <returns><c>true</c> when the value can represent a list side.</returns>
    private static bool IsArrayOrEmpty(JsonElement? side)
        => side is null or { ValueKind: JsonValueKind.Array or JsonValueKind.Null };
}
