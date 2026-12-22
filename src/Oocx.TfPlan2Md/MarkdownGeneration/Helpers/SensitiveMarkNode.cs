using System;
using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// An editable copy of one <c>before_sensitive</c> or <c>after_sensitive</c> structure. Marks can be added to it, never
/// removed, so sharing marks between two states can only hide more.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal sealed class SensitiveMarkNode
{
    /// <summary>
    /// The marks of an object's properties.
    /// </summary>
    private readonly Dictionary<string, SensitiveMarkNode> _properties = new(StringComparer.Ordinal);

    /// <summary>
    /// The marks of an array's items.
    /// </summary>
    private readonly List<SensitiveMarkNode> _items = [];

    /// <summary>
    /// Gets the marks of the properties that have an entry.
    /// </summary>
    internal IReadOnlyDictionary<string, SensitiveMarkNode> Properties => _properties;

    /// <summary>
    /// Gets the marks of the items that have an entry.
    /// </summary>
    internal IReadOnlyList<SensitiveMarkNode> Items => _items;

    /// <summary>
    /// Gets a value indicating whether the whole value is marked sensitive.
    /// </summary>
    internal bool IsMarked { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the value or anything in it is marked sensitive.
    /// </summary>
    internal bool HasMarks => IsMarked || _items.Exists(item => item.HasMarks) || _properties.Values.Any(property => property.HasMarks);

    /// <summary>
    /// Marks the whole value sensitive.
    /// </summary>
    internal void Mark() => IsMarked = true;

    /// <summary>
    /// Returns the marks of a property, adding an unmarked entry when Terraform lists none.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>The marks of the property.</returns>
    internal SensitiveMarkNode Property(string name)
    {
        if (!_properties.TryGetValue(name, out var property))
        {
            property = new SensitiveMarkNode();
            _properties[name] = property;
        }

        return property;
    }

    /// <summary>
    /// Returns the marks of an array item, adding unmarked entries when Terraform lists fewer.
    /// </summary>
    /// <param name="index">The item index.</param>
    /// <returns>The marks of the item.</returns>
    internal SensitiveMarkNode Item(int index)
    {
        while (_items.Count <= index)
        {
            _items.Add(new SensitiveMarkNode());
        }

        return _items[index];
    }

    /// <summary>
    /// Returns whether another structure marks the same values.
    /// </summary>
    /// <param name="other">The other marks.</param>
    /// <returns><see langword="true"/> when both mark the same values.</returns>
    internal bool HasSameMarks(SensitiveMarkNode other)
        => IsMarked || other.IsMarked
            ? IsMarked == other.IsMarked
            : Enumerable.Range(0, Math.Max(_items.Count, other._items.Count))
                .All(index => HasSameMarks(_items.ElementAtOrDefault(index), other._items.ElementAtOrDefault(index)))
                && _properties.Keys.Union(other._properties.Keys, StringComparer.Ordinal)
                    .All(name => HasSameMarks(_properties.GetValueOrDefault(name), other._properties.GetValueOrDefault(name)));

    /// <summary>
    /// Counts the marks. Marks are only ever added, so an equal count means nothing changed.
    /// </summary>
    /// <returns>The number of marked nodes.</returns>
    internal int CountMarks()
        => (IsMarked ? 1 : 0) + _items.Sum(item => item.CountMarks()) + _properties.Values.Sum(property => property.CountMarks());

    /// <summary>
    /// Compares two marks, where a missing entry marks nothing.
    /// </summary>
    private static bool HasSameMarks(SensitiveMarkNode? left, SensitiveMarkNode? right)
        => left is null || right is null
            ? !(left ?? right)!.HasMarks
            : left.HasSameMarks(right);
}
