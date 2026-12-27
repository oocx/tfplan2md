using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting.Models;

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
    /// <param name="keyed">The current structured name-keyed attribute path.</param>
    /// <param name="beforePath">The structured indexed path on the before side, or <c>null</c> when absent.</param>
    /// <param name="afterPath">The structured indexed path on the after side, or <c>null</c> when absent.</param>
    /// <param name="before">The before-side JSON value, or <c>null</c>.</param>
    /// <param name="after">The after-side JSON value, or <c>null</c>.</param>
    /// <param name="parentElement">The structured keyed path of the enclosing named element, or <c>null</c> at root.</param>
    private void Visit(
        AttributePath keyed,
        AttributePath? beforePath,
        AttributePath? afterPath,
        JsonElement? before,
        JsonElement? after,
        AttributePath? parentElement)
    {
        if (before is { ValueKind: JsonValueKind.Array } || after is { ValueKind: JsonValueKind.Array })
        {
            if (!keyed.IsEmpty)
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
                keyed.AppendProperty(name),
                beforePath?.AppendProperty(name),
                afterPath?.AppendProperty(name),
                Property(before, name),
                Property(after, name),
                parentElement);
        }
    }

    /// <summary>
    /// Dispatches an array property to either name-based or index-based traversal based on qualification (G1).
    /// </summary>
    private void VisitList(
        AttributePath keyed,
        AttributePath? beforePath,
        AttributePath? afterPath,
        JsonElement? before,
        JsonElement? after,
        AttributePath? parentElement)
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
    private void VisitIndexedList(
        AttributePath keyed,
        AttributePath? beforePath,
        AttributePath? afterPath,
        List<JsonElement> beforeItems,
        List<JsonElement> afterItems,
        AttributePath? parentElement)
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

            Visit(
                keyed.AppendIndex(index),
                beforeChild is null ? null : beforePath?.AppendIndex(index),
                afterChild is null ? null : afterPath?.AppendIndex(index),
                beforeChild,
                afterChild,
                parentElement);
        }
    }

    /// <summary>
    /// Pairs elements of a qualifying list by ordinal <c>name</c>, records element skeleton entries and detects
    /// order-only changes (G2, G7).
    /// </summary>
    private void VisitNamedList(
        AttributePath keyed,
        AttributePath? beforePath,
        AttributePath? afterPath,
        List<JsonElement> beforeItems,
        List<JsonElement> afterItems,
        AttributePath? parentElement)
    {
        var listDisplay = keyed.FormatDisplay();
        var listName = parentElement is null ? listDisplay : keyed.RelativeTo(parentElement).FormatDisplay();
        var beforeNames = beforeItems.ConvertAll(NameOf);
        var afterNames = afterItems.ConvertAll(NameOf);
        var allNames = new List<string>(beforeNames);
        allNames.AddRange(afterNames.Where(name => !beforeNames.Contains(name, StringComparer.Ordinal)));

        var pathPairs = new List<NamedElementPathPair>(allNames.Count);
        var displayPairs = new List<NamedElementPair>(allNames.Count);
        _listsByPath[keyed] = pathPairs;
        _lists[listDisplay] = displayPairs;
        var contentEqual = true;
        foreach (var name in allNames)
        {
            var beforeIndex = beforeNames.IndexOf(name);
            var afterIndex = afterNames.IndexOf(name);
            var elementKeyedPath = keyed.AppendNamedElement(name);
            var elementBeforePath = beforeIndex >= 0 ? beforePath?.AppendIndex(beforeIndex) : null;
            var elementAfterPath = afterIndex >= 0 ? afterPath?.AppendIndex(afterIndex) : null;
            var pathPair = new NamedElementPathPair(
                elementKeyedPath,
                beforeIndex >= 0 ? beforeItems[beforeIndex] : null,
                afterIndex >= 0 ? afterItems[afterIndex] : null,
                elementBeforePath,
                elementAfterPath);
            pathPairs.Add(pathPair);

            var displayPair = new NamedElementPair(
                elementKeyedPath.FormatDisplay(),
                pathPair.Before,
                pathPair.After,
                elementBeforePath?.FormatDisplay(),
                elementAfterPath?.FormatDisplay());
            displayPairs.Add(displayPair);

            var model = new NamedElementModel(
                displayPair.KeyedPath,
                listDisplay,
                listName,
                name,
                parentElement?.FormatDisplay(),
                beforeIndex >= 0,
                afterIndex >= 0,
                displayPair.BeforePath,
                displayPair.AfterPath);
            AddElement(model, elementKeyedPath, elementBeforePath, elementAfterPath);

            contentEqual = contentEqual && HasEqualContent(pathPair);
            Visit(elementKeyedPath, elementBeforePath, elementAfterPath, pathPair.Before, pathPair.After, elementKeyedPath);
        }

        if (contentEqual && !beforeNames.SequenceEqual(afterNames, StringComparer.Ordinal))
        {
            _orderChangesByPath.Add(new NamedListOrderPathChange(keyed, beforeNames, afterNames));
            _orderChanges.Add(new NamedListOrderChange(listDisplay, beforeNames, afterNames));
        }
    }

    /// <summary>
    /// Records an element in insertion order and in both display and structured lookup dictionaries.
    /// </summary>
    private void AddElement(
        NamedElementModel model,
        AttributePath path,
        AttributePath? beforeSourcePath,
        AttributePath? afterSourcePath)
    {
        _elements.Add(model);
        _elementsByDisplayPath[model.Path] = model;
        _elementsByPath[path] = new NamedElementPathInfo(model, path, beforeSourcePath, afterSourcePath);
    }

    /// <summary>
    /// Determines whether a paired element exists on both sides with identical serialized content.
    /// </summary>
    /// <param name="pair">The element pair.</param>
    /// <returns><c>true</c> when both sides exist and match canonically.</returns>
    private static bool HasEqualContent(NamedElementPathPair pair)
        => pair.Before is { } before
            && pair.After is { } after
            && string.Equals(CollectionValues.Compact(before), CollectionValues.Compact(after), StringComparison.Ordinal);

    /// <summary>
    /// Extracts the validated string <c>name</c> property from a qualifying element object.
    /// </summary>
    /// <param name="item">The element JSON object.</param>
    /// <returns>The element name.</returns>
    private static string NameOf(JsonElement item) => item.GetProperty(NameProperty).GetString()!;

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
