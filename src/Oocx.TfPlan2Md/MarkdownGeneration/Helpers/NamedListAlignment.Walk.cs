using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Parallel JSON traversal and pairing logic for <see cref="NamedListAlignment"/>.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2).
/// </summary>
internal sealed partial class NamedListAlignment
{
    /// <summary>
    /// Recursively walks before and after JSON trees in parallel to detect qualifying named lists and pair elements.
    /// </summary>
    /// <param name="keyed">The current name-keyed attribute path.</param>
    /// <param name="beforePath">The indexed path on the before side, or <c>null</c> when absent.</param>
    /// <param name="afterPath">The indexed path on the after side, or <c>null</c> when absent.</param>
    /// <param name="before">The before-side JSON value, or <c>null</c>.</param>
    /// <param name="after">The after-side JSON value, or <c>null</c>.</param>
    /// <param name="parentElement">The keyed path of the enclosing named element, or <c>null</c> at root.</param>
    private void Visit(string keyed, string? beforePath, string? afterPath, JsonElement? before, JsonElement? after, string? parentElement)
    {
        if (before is { ValueKind: JsonValueKind.Array } || after is { ValueKind: JsonValueKind.Array })
        {
            if (keyed.Length > 0)
            {
                VisitList(keyed, beforePath, afterPath, before, after, parentElement);
            }

            return;
        }

        if (!IsObjectOrAbsent(before) || !IsObjectOrAbsent(after))
        {
            return;
        }

        var names = new List<string>(PropertyNames(before));
        foreach (var name in PropertyNames(after))
        {
            if (!names.Contains(name, StringComparer.Ordinal))
            {
                names.Add(name);
            }
        }

        foreach (var name in names)
        {
            Visit(
                Join(keyed, name),
                beforePath is null ? null : Join(beforePath, name),
                afterPath is null ? null : Join(afterPath, name),
                Property(before, name),
                Property(after, name),
                parentElement);
        }
    }

    /// <summary>
    /// Dispatches an array property to either name-based or index-based traversal based on qualification (G1).
    /// </summary>
    /// <param name="keyed">The current name-keyed list path.</param>
    /// <param name="beforePath">The indexed before-side list path, or <c>null</c>.</param>
    /// <param name="afterPath">The indexed after-side list path, or <c>null</c>.</param>
    /// <param name="before">The before-side array element, or <c>null</c>.</param>
    /// <param name="after">The after-side array element, or <c>null</c>.</param>
    /// <param name="parentElement">The keyed path of the enclosing named element, or <c>null</c>.</param>
    private void VisitList(string keyed, string? beforePath, string? afterPath, JsonElement? before, JsonElement? after, string? parentElement)
    {
        var beforeItems = Items(before);
        var afterItems = Items(after);

        if (_qualifier.Qualifies(beforePath, afterPath, before, after, beforeItems, afterItems))
        {
            VisitNamedList(keyed, beforePath, afterPath, beforeItems, afterItems, parentElement);
        }
        else
        {
            VisitIndexedList(keyed, beforePath, afterPath, beforeItems, afterItems, parentElement);
        }
    }

    /// <summary>
    /// Walks a non-qualifying list by positional index so qualifying lists nested inside its elements are still keyed.
    /// </summary>
    /// <param name="keyed">The current name-keyed list path.</param>
    /// <param name="beforePath">The indexed before-side list path, or <c>null</c>.</param>
    /// <param name="afterPath">The indexed after-side list path, or <c>null</c>.</param>
    /// <param name="beforeItems">The before-side list items.</param>
    /// <param name="afterItems">The after-side list items.</param>
    /// <param name="parentElement">The keyed path of the enclosing named element, or <c>null</c>.</param>
    private void VisitIndexedList(
        string keyed,
        string? beforePath,
        string? afterPath,
        List<JsonElement> beforeItems,
        List<JsonElement> afterItems,
        string? parentElement)
    {
        for (var index = 0; index < Math.Max(beforeItems.Count, afterItems.Count); index++)
        {
            JsonElement? beforeChild = index < beforeItems.Count ? beforeItems[index] : null;
            JsonElement? afterChild = index < afterItems.Count ? afterItems[index] : null;
            if (beforeChild is { ValueKind: JsonValueKind.Array } || afterChild is { ValueKind: JsonValueKind.Array })
            {
                // A list of lists keeps indexed rows throughout.
                continue;
            }

            var suffix = IndexSuffix(index);
            Visit(
                keyed + suffix,
                beforeChild is null ? null : beforePath + suffix,
                afterChild is null ? null : afterPath + suffix,
                beforeChild,
                afterChild,
                parentElement);
        }
    }

    /// <summary>
    /// Pairs elements of a qualifying list by ordinal <c>name</c>, records element skeleton entries and detects
    /// order-only changes (G2, G7).
    /// </summary>
    /// <param name="keyed">The current name-keyed list path.</param>
    /// <param name="beforePath">The indexed before-side list path, or <c>null</c>.</param>
    /// <param name="afterPath">The indexed after-side list path, or <c>null</c>.</param>
    /// <param name="beforeItems">The before-side list items.</param>
    /// <param name="afterItems">The after-side list items.</param>
    /// <param name="parentElement">The keyed path of the enclosing named element, or <c>null</c>.</param>
    private void VisitNamedList(
        string keyed,
        string? beforePath,
        string? afterPath,
        List<JsonElement> beforeItems,
        List<JsonElement> afterItems,
        string? parentElement)
    {
        var listName = parentElement is null ? keyed : keyed[(parentElement.Length + 1)..];
        var beforeNames = beforeItems.ConvertAll(NameOf);
        var afterNames = afterItems.ConvertAll(NameOf);
        var allNames = new List<string>(beforeNames);
        allNames.AddRange(afterNames.Where(name => !beforeNames.Contains(name, StringComparer.Ordinal)));

        var pairs = new List<NamedElementPair>(allNames.Count);
        _lists[keyed] = pairs;
        var contentEqual = true;
        foreach (var name in allNames)
        {
            var beforeIndex = beforeNames.IndexOf(name);
            var afterIndex = afterNames.IndexOf(name);
            var pair = new NamedElementPair(
                keyed + TerraformKeyPath.FormatKey(name),
                beforeIndex >= 0 ? beforeItems[beforeIndex] : null,
                afterIndex >= 0 ? afterItems[afterIndex] : null,
                beforeIndex >= 0 ? beforePath + IndexSuffix(beforeIndex) : null,
                afterIndex >= 0 ? afterPath + IndexSuffix(afterIndex) : null);
            pairs.Add(pair);
            AddElement(new NamedElementModel(
                pair.KeyedPath,
                keyed,
                listName,
                name,
                parentElement,
                beforeIndex >= 0,
                afterIndex >= 0,
                pair.BeforePath,
                pair.AfterPath));

            contentEqual = contentEqual && HasEqualContent(pair);
            Visit(pair.KeyedPath, pair.BeforePath, pair.AfterPath, pair.Before, pair.After, pair.KeyedPath);
        }

        if (contentEqual && !beforeNames.SequenceEqual(afterNames, StringComparer.Ordinal))
        {
            _orderChanges.Add(new NamedListOrderChange(keyed, beforeNames, afterNames));
        }
    }

    /// <summary>
    /// Records an element in insertion order and in the lookup dictionary.
    /// </summary>
    /// <param name="element">The element model to add.</param>
    private void AddElement(NamedElementModel element)
    {
        _elements.Add(element);
        _elementsByPath[element.Path] = element;
    }

    /// <summary>
    /// Determines whether a paired element exists on both sides with identical serialized content.
    /// </summary>
    /// <param name="pair">The element pair.</param>
    /// <returns><c>true</c> when both sides exist and match canonically.</returns>
    private static bool HasEqualContent(NamedElementPair pair)
        => pair.Before is { } before
            && pair.After is { } after
            && string.Equals(CollectionValues.Compact(before), CollectionValues.Compact(after), StringComparison.Ordinal);

    /// <summary>
    /// Formats an integer array index suffix such as <c>[0]</c>.
    /// </summary>
    /// <param name="index">The zero-based index.</param>
    /// <returns>The bracketed index suffix.</returns>
    private static string IndexSuffix(int index) => string.Create(CultureInfo.InvariantCulture, $"[{index}]");

    /// <summary>
    /// Extracts the validated string <c>name</c> property from a qualifying element object.
    /// </summary>
    /// <param name="item">The element JSON object.</param>
    /// <returns>The element name.</returns>
    private static string NameOf(JsonElement item) => item.GetProperty(NameProperty).GetString()!;

    /// <summary>
    /// Joins a parent path prefix with a child property name.
    /// </summary>
    /// <param name="prefix">The parent path, or empty at root.</param>
    /// <param name="name">The child property name.</param>
    /// <returns>The joined path.</returns>
    private static string Join(string prefix, string name) => prefix.Length == 0 ? name : $"{prefix}.{name}";

    /// <summary>
    /// Casts a boxed plan state value to <see cref="JsonElement"/> when present.
    /// </summary>
    /// <param name="value">The raw state value.</param>
    /// <returns>The JSON element, or <c>null</c>.</returns>
    private static JsonElement? AsElement(object? value) => value is JsonElement element ? element : null;

    /// <summary>
    /// Determines whether a JSON node is absent, <c>null</c>, or a JSON object.
    /// </summary>
    /// <param name="side">The JSON node.</param>
    /// <returns><c>true</c> when object traversal can proceed.</returns>
    private static bool IsObjectOrAbsent(JsonElement? side)
        => side is null or { ValueKind: JsonValueKind.Object or JsonValueKind.Null };

    /// <summary>
    /// Enumerates array elements when <paramref name="side"/> is a JSON array; otherwise returns an empty list.
    /// </summary>
    /// <param name="side">The JSON node.</param>
    /// <returns>The array elements.</returns>
    private static List<JsonElement> Items(JsonElement? side)
        => side is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray().ToList() : [];

    /// <summary>
    /// Enumerates property names when <paramref name="side"/> is a JSON object.
    /// </summary>
    /// <param name="side">The JSON node.</param>
    /// <returns>The property names in JSON order.</returns>
    private static IEnumerable<string> PropertyNames(JsonElement? side)
        => side is { ValueKind: JsonValueKind.Object } obj ? obj.EnumerateObject().Select(p => p.Name) : [];

    /// <summary>
    /// Reads a property value from a JSON object when present.
    /// </summary>
    /// <param name="side">The JSON node.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property value, or <c>null</c>.</returns>
    private static JsonElement? Property(JsonElement? side, string name)
        => side is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var value) ? value : null;
}
