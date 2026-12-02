using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;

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
internal sealed record NamedElementPair(string KeyedPath, System.Text.Json.JsonElement? Before, System.Text.Json.JsonElement? After, string? BeforePath, string? AfterPath);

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
internal sealed partial class NamedListAlignment
{
    /// <summary>The property name used to identify elements in qualifying lists.</summary>
    private const string NameProperty = "name";

    /// <summary>Element pairs keyed by their qualifying name-keyed list path.</summary>
    private readonly Dictionary<string, List<NamedElementPair>> _lists = new(StringComparer.Ordinal);

    /// <summary>Element models indexed by their full name-keyed element path.</summary>
    private readonly Dictionary<string, NamedElementModel> _elementsByPath = new(StringComparer.Ordinal);

    /// <summary>Ordered element skeleton with parents before children.</summary>
    private readonly List<NamedElementModel> _elements = [];

    /// <summary>Order-only changes detected on qualifying lists.</summary>
    private readonly List<NamedListOrderChange> _orderChanges = [];

    /// <summary>Qualification evaluator using pre-flattened sensitivity maps and after-unknown metadata.</summary>
    private readonly NamedListQualifier _qualifier;

    /// <summary>
    /// Initializes a new instance of the <see cref="NamedListAlignment"/> class.
    /// </summary>
    /// <param name="qualifier">The qualifier for evaluating list eligibility.</param>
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
}
