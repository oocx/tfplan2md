using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// One flattened leaf value together with the indexed path it came from.
/// </summary>
/// <param name="SourcePath">The indexed path on this side, for example <c>http_listener[4].protocol</c>.</param>
/// <param name="Value">The flattened value, as <see cref="JsonFlattener"/> writes it.</param>
internal readonly record struct NamedFlatEntry(string SourcePath, string? Value);

/// <summary>
/// An order-only change of a name-matched list: the same elements with identical content in a different order.
/// </summary>
/// <param name="ListPath">The name-keyed path of the list.</param>
/// <param name="BeforeNames">The element names in before order.</param>
/// <param name="AfterNames">The element names in after order.</param>
internal sealed record NamedListOrderChange(string ListPath, IReadOnlyList<string> BeforeNames, IReadOnlyList<string> AfterNames);

/// <summary>
/// One pair of a name-matched list, used to walk the list by name.
/// </summary>
/// <param name="KeyedPath">The name-keyed path of the element.</param>
/// <param name="Before">The before-side element, or <c>null</c> when absent.</param>
/// <param name="After">The after-side element, or <c>null</c> when absent.</param>
/// <param name="BeforePath">The indexed before-side path, or <c>null</c> when absent.</param>
/// <param name="AfterPath">The indexed after-side path, or <c>null</c> when absent.</param>
internal sealed record NamedElementPair(string KeyedPath, JsonElement? Before, JsonElement? After, string? BeforePath, string? AfterPath);

/// <summary>
/// Decides which lists of objects are matched by the elements' <c>name</c>, pairs their elements and flattens both
/// plan sides into name-keyed paths. Because both sides use the same key for the same element, the existing key-union
/// diff pairs elements by name. Each flattened value keeps its indexed source path for every lookup by path.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2),
/// docs/adr-012-name-keyed-attribute-paths.md.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "The alignment walks two JSON trees in parallel and owns the element bookkeeping of feature 158; qualification and flattening are already separate classes.")]
internal sealed class NamedListAlignment
{
    private const string NameProperty = "name";

    private readonly Dictionary<string, List<NamedElementPair>> _lists = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NamedElementModel> _elementsByPath = new(StringComparer.Ordinal);
    private readonly List<NamedElementModel> _elements = [];
    private readonly List<NamedListOrderChange> _orderChanges = [];
    private readonly NamedListQualifier _qualifier;

    private NamedListAlignment(NamedListQualifier qualifier)
    {
        _qualifier = qualifier;
    }

    /// <summary>
    /// Gets the flattened before state, keyed by name-keyed path.
    /// </summary>
    internal IReadOnlyDictionary<string, NamedFlatEntry> Before { get; private set; } = new Dictionary<string, NamedFlatEntry>();

    /// <summary>
    /// Gets the flattened after state, keyed by name-keyed path.
    /// </summary>
    internal IReadOnlyDictionary<string, NamedFlatEntry> After { get; private set; } = new Dictionary<string, NamedFlatEntry>();

    /// <summary>
    /// Gets the elements of all qualifying lists, parents before their children.
    /// </summary>
    internal IReadOnlyList<NamedElementModel> Elements => _elements;

    /// <summary>
    /// Gets the order-only changes of qualifying lists.
    /// </summary>
    internal IReadOnlyList<NamedListOrderChange> OrderChanges => _orderChanges;

    /// <summary>
    /// Builds the alignment for one resource change.
    /// </summary>
    /// <param name="before">The raw before state.</param>
    /// <param name="after">The raw after state.</param>
    /// <param name="beforeSensitive">The raw <c>before_sensitive</c> map.</param>
    /// <param name="afterSensitive">The raw <c>after_sensitive</c> map.</param>
    /// <param name="afterUnknown">The raw <c>after_unknown</c> map.</param>
    /// <returns>The alignment.</returns>
    internal static NamedListAlignment Build(
        object? before,
        object? after,
        object? beforeSensitive,
        object? afterSensitive,
        object? afterUnknown)
    {
        var alignment = new NamedListAlignment(new NamedListQualifier(beforeSensitive, afterSensitive, afterUnknown));
        var beforeElement = AsElement(before);
        var afterElement = AsElement(after);
        alignment.Visit(string.Empty, string.Empty, string.Empty, beforeElement, afterElement, null);

        var namedLists = new HashSet<string>(alignment._lists.Keys, StringComparer.Ordinal);
        alignment.Before = NamedListFlattener.Flatten(beforeElement, namedLists);
        alignment.After = NamedListFlattener.Flatten(afterElement, namedLists);
        return alignment;
    }

    /// <summary>
    /// Returns the pairs of a qualifying list.
    /// </summary>
    /// <param name="keyedListPath">The name-keyed list path.</param>
    /// <param name="pairs">The pairs when the list qualifies.</param>
    /// <returns><c>true</c> when the list is matched by name.</returns>
    internal bool TryGetPairs(string keyedListPath, out IReadOnlyList<NamedElementPair> pairs)
    {
        if (_lists.TryGetValue(keyedListPath, out var list))
        {
            pairs = list;
            return true;
        }

        pairs = [];
        return false;
    }

    /// <summary>
    /// Returns the innermost named element that contains a name-keyed path, or <c>null</c>.
    /// </summary>
    /// <param name="keyedPath">A name-keyed attribute path.</param>
    /// <returns>The element, or <c>null</c> when the path is not inside a named element.</returns>
    internal NamedElementModel? ElementOf(string keyedPath)
    {
        if (_elementsByPath.Count == 0)
        {
            return null;
        }

        NamedElementModel? innermost = null;
        var position = keyedPath.IndexOf("\"]", StringComparison.Ordinal);
        while (position >= 0)
        {
            var end = position + 2;
            if (end < keyedPath.Length
                && keyedPath[end] is '.' or '['
                && _elementsByPath.TryGetValue(keyedPath[..end], out var element))
            {
                innermost = element;
            }

            position = keyedPath.IndexOf("\"]", end, StringComparison.Ordinal);
        }

        return innermost;
    }

    /// <summary>
    /// Translates a name-keyed path into the indexed path of one side.
    /// </summary>
    /// <param name="keyedPath">A name-keyed attribute path.</param>
    /// <param name="afterSide"><c>true</c> for the after side; otherwise the before side.</param>
    /// <returns>The indexed path, or <c>null</c> when the containing element does not exist on that side.</returns>
    internal string? ToSourcePath(string keyedPath, bool afterSide)
    {
        var element = ElementOf(keyedPath);
        if (element is null)
        {
            return keyedPath;
        }

        var elementPath = afterSide ? element.AfterSourcePath : element.BeforeSourcePath;
        return elementPath is null ? null : elementPath + keyedPath[element.Path.Length..];
    }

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

    private void AddElement(NamedElementModel element)
    {
        _elements.Add(element);
        _elementsByPath[element.Path] = element;
    }

    private static bool HasEqualContent(NamedElementPair pair)
        => pair.Before is { } before
            && pair.After is { } after
            && string.Equals(CollectionValues.Compact(before), CollectionValues.Compact(after), StringComparison.Ordinal);

    private static string IndexSuffix(int index) => string.Create(CultureInfo.InvariantCulture, $"[{index}]");

    private static string NameOf(JsonElement item) => item.GetProperty(NameProperty).GetString()!;

    private static string Join(string prefix, string name) => prefix.Length == 0 ? name : $"{prefix}.{name}";

    private static JsonElement? AsElement(object? value) => value is JsonElement element ? element : null;

    private static bool IsObjectOrAbsent(JsonElement? side)
        => side is null or { ValueKind: JsonValueKind.Object or JsonValueKind.Null };

    private static List<JsonElement> Items(JsonElement? side)
        => side is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray().ToList() : [];

    private static IEnumerable<string> PropertyNames(JsonElement? side)
        => side is { ValueKind: JsonValueKind.Object } obj ? obj.EnumerateObject().Select(p => p.Name) : [];

    private static JsonElement? Property(JsonElement? side, string name)
        => side is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var value) ? value : null;
}
