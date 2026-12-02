using System;
using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// The change status of a named element.
/// </summary>
internal enum NamedElementStatus
{
    /// <summary>The element exists only after.</summary>
    Added,

    /// <summary>The element exists only before.</summary>
    Removed,

    /// <summary>The element exists on both sides and something in it changed.</summary>
    Changed,

    /// <summary>The element exists on both sides and nothing in it changed.</summary>
    Unchanged,
}

/// <summary>
/// One named element in a <see cref="NamedElementTree"/>.
/// </summary>
internal sealed class NamedElementNode
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NamedElementNode"/> class.
    /// </summary>
    /// <param name="element">The element skeleton.</param>
    internal NamedElementNode(NamedElementModel element)
    {
        Element = element;
    }

    /// <summary>Gets the element skeleton.</summary>
    internal NamedElementModel Element { get; }

    /// <summary>Gets or sets the element's status.</summary>
    internal NamedElementStatus Status { get; set; }

    /// <summary>Gets or sets a value indicating whether the element is shown.</summary>
    internal bool IsVisible { get; set; }

    /// <summary>Gets the rows that belong directly to this element (not to a nested element).</summary>
    internal List<AttributeChangeModel> Rows { get; } = [];

    /// <summary>Gets the directly nested elements.</summary>
    internal List<NamedElementNode> Children { get; } = [];

    /// <summary>Gets or sets the shown rows and nested elements in display order.</summary>
    internal IReadOnlyList<NamedTreeItem> Items { get; set; } = [];

    /// <summary>Gets the change marker of the element.</summary>
    internal string Marker => Status switch
    {
        NamedElementStatus.Added => ActionIcons.Add,
        NamedElementStatus.Removed => ActionIcons.Delete,
        NamedElementStatus.Changed => ActionIcons.Update,
        _ => ActionIcons.Unchanged,
    };
}

/// <summary>
/// One shown item at one level of a <see cref="NamedElementTree"/>: either an attribute row or a named element.
/// </summary>
/// <param name="Row">The attribute row, or <c>null</c>.</param>
/// <param name="Node">The named element, or <c>null</c>.</param>
internal sealed record NamedTreeItem(AttributeChangeModel? Row, NamedElementNode? Node);

/// <summary>
/// One entry of the changed-attribute summary: an attribute row outside named elements, or a named element.
/// </summary>
/// <param name="Row">The attribute row, or <c>null</c>.</param>
/// <param name="Node">The named element, or <c>null</c>.</param>
internal sealed record NamedSummaryEntry(AttributeChangeModel? Row, NamedElementNode? Node);

/// <summary>
/// The rows of a resource grouped by named element, with element status, visibility and display order.
/// Built on demand after attribute filtering and parent-child pruning, so it reflects both.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 5).
/// </summary>
internal sealed class NamedElementTree
{
    /// <summary>Attribute rows that sit outside any named element.</summary>
    private readonly List<AttributeChangeModel> _rootRows = [];

    /// <summary>Top-level named element nodes.</summary>
    private readonly List<NamedElementNode> _rootNodes = [];

    /// <summary>All named element nodes indexed by their keyed path.</summary>
    private readonly Dictionary<string, NamedElementNode> _nodes = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="NamedElementTree"/> class.
    /// </summary>
    private NamedElementTree()
    {
    }

    /// <summary>
    /// Gets the shown top-level rows and elements in display order.
    /// </summary>
    internal IReadOnlyList<NamedTreeItem> Items { get; private set; } = [];

    /// <summary>
    /// Builds the tree of a resource change.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="includeUnchanged">Whether unchanged elements are shown.</param>
    /// <returns>The tree.</returns>
    internal static NamedElementTree Build(ResourceChangeModel change, bool includeUnchanged)
        => Build(change.AttributeChanges, change.NamedElements, includeUnchanged);

    /// <summary>
    /// Builds the tree from rows and element skeleton.
    /// </summary>
    /// <param name="rows">The attribute rows.</param>
    /// <param name="elements">The named elements.</param>
    /// <param name="includeUnchanged">Whether unchanged elements are shown.</param>
    /// <returns>The tree.</returns>
    internal static NamedElementTree Build(
        IEnumerable<AttributeChangeModel> rows,
        IEnumerable<NamedElementModel> elements,
        bool includeUnchanged)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(elements);

        var tree = new NamedElementTree();
        foreach (var element in elements)
        {
            tree._nodes[element.Path] = new NamedElementNode(element);
        }

        foreach (var node in tree._nodes.Values)
        {
            if (node.Element.ParentPath is { } parentPath && tree._nodes.TryGetValue(parentPath, out var parent))
            {
                parent.Children.Add(node);
            }
            else
            {
                tree._rootNodes.Add(node);
            }
        }

        foreach (var row in rows)
        {
            if (row.ElementPath is { } elementPath && tree._nodes.TryGetValue(elementPath, out var node))
            {
                node.Rows.Add(row);
            }
            else
            {
                tree._rootRows.Add(row);
            }
        }

        foreach (var node in tree._rootNodes)
        {
            ResolveStatus(node);
            ResolveVisibility(node, includeUnchanged);
        }

        tree.Items = NamedTreeOrder.Order(tree._rootRows, tree._rootNodes.Where(node => node.IsVisible));
        return tree;
    }

    /// <summary>
    /// Finds an element node by its keyed path.
    /// </summary>
    /// <param name="path">The keyed element path.</param>
    /// <returns>The node, or <c>null</c>.</returns>
    internal NamedElementNode? Find(string path) => _nodes.TryGetValue(path, out var node) ? node : null;

    /// <summary>
    /// Returns the entries of the changed-attribute summary in display order (G10): each top-level row as today, each
    /// added or removed element once without its nested elements, a changed element once when it has an own changed
    /// row and then its nested elements, and nothing for unchanged elements.
    /// </summary>
    /// <returns>The summary entries.</returns>
    internal IReadOnlyList<NamedSummaryEntry> ChangedEntries()
    {
        var entries = new List<NamedSummaryEntry>();
        foreach (var item in NamedTreeOrder.Order(_rootRows, _rootNodes))
        {
            if (item.Row is not null)
            {
                entries.Add(new NamedSummaryEntry(item.Row, null));
            }
            else
            {
                AddEntries(item.Node!, entries);
            }
        }

        return entries;
    }

    /// <summary>
    /// Appends summary entries for <paramref name="node"/> and its changed descendants per G10 counting rules.
    /// </summary>
    /// <param name="node">The element node to inspect.</param>
    /// <param name="entries">The accumulator list receiving summary entries.</param>
    private static void AddEntries(NamedElementNode node, List<NamedSummaryEntry> entries)
    {
        switch (node.Status)
        {
            case NamedElementStatus.Added:
            case NamedElementStatus.Removed:
                entries.Add(new NamedSummaryEntry(null, node));
                return;
            case NamedElementStatus.Changed:
                if (node.Rows.Exists(row => !row.IsUnchanged))
                {
                    entries.Add(new NamedSummaryEntry(null, node));
                }

                foreach (var child in NamedTreeOrder.Order([], node.Children))
                {
                    AddEntries(child.Node!, entries);
                }

                return;
        }
    }

    /// <summary>
    /// Bottom-up resolves <see cref="NamedElementNode.Status"/> from presence and subtree changes.
    /// </summary>
    /// <param name="node">The element node to resolve.</param>
    /// <returns>The resolved status of <paramref name="node"/>.</returns>
    private static NamedElementStatus ResolveStatus(NamedElementNode node)
    {
        var childChanged = false;
        foreach (var child in node.Children)
        {
            childChanged |= ResolveStatus(child) != NamedElementStatus.Unchanged;
        }

        node.Status = node.Element switch
        {
            { ExistsBefore: false } => NamedElementStatus.Added,
            { ExistsAfter: false } => NamedElementStatus.Removed,
            _ when childChanged || node.Rows.Exists(row => !row.IsUnchanged) => NamedElementStatus.Changed,
            _ => NamedElementStatus.Unchanged,
        };
        return node.Status;
    }

    /// <summary>
    /// Resolves node visibility and builds ordered <see cref="NamedElementNode.Items"/> for <paramref name="node"/>.
    /// </summary>
    /// <param name="node">The element node to update.</param>
    /// <param name="includeUnchanged">Whether unchanged elements are visible.</param>
    private static void ResolveVisibility(NamedElementNode node, bool includeUnchanged)
    {
        node.IsVisible = includeUnchanged || node.Status != NamedElementStatus.Unchanged;
        foreach (var child in node.Children)
        {
            ResolveVisibility(child, includeUnchanged);
        }

        node.Items = NamedTreeOrder.Order(node.Rows, node.Children.Where(child => child.IsVisible));
    }
}

/// <summary>
/// Display order of rows and element groups at one level of a <see cref="NamedElementTree"/>.
/// </summary>
internal static class NamedTreeOrder
{
    /// <summary>
    /// Interleaves rows and element groups: rows by relative name, groups by list name, then by element name.
    /// Name order is stable when a set re-sorts and matches the text order of the rest of the table.
    /// </summary>
    /// <param name="rows">The rows of the level.</param>
    /// <param name="nodes">The element groups of the level.</param>
    /// <returns>The ordered items.</returns>
    internal static List<NamedTreeItem> Order(IEnumerable<AttributeChangeModel> rows, IEnumerable<NamedElementNode> nodes)
    {
        var items = rows.Select(row => (Key: row.RelativeName, Group: 0, Name: string.Empty, Item: new NamedTreeItem(row, null)))
            .Concat(nodes.Select(node => (Key: node.Element.ListName, Group: 1, Name: node.Element.Name, Item: new NamedTreeItem(null, node))));
        return items
            .OrderBy(item => item.Key, Helpers.AttributePathComparer.Instance)
            .ThenBy(item => item.Group)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .Select(item => item.Item)
            .ToList();
    }
}
