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
    /// Returns a text that is equal for two structures exactly when they mark the same values.
    /// </summary>
    /// <returns>The text; empty when nothing is marked.</returns>
    internal string Signature()
        => IsMarked
            ? "*"
            : string.Concat(
                _items.Select((item, index) => (Key: $"[{index}", Marks: item.Signature()))
                    .Concat(_properties.OrderBy(property => property.Key, StringComparer.Ordinal).Select(property => (Key: $"{{{property.Key}", Marks: property.Value.Signature())))
                    .Where(entry => entry.Marks.Length > 0)
                    .Select(entry => $"{entry.Key}:{entry.Marks}}}"));

    /// <summary>
    /// Counts the marks. Marks are only ever added, so an equal count means nothing changed.
    /// </summary>
    /// <returns>The number of marked nodes.</returns>
    internal int CountMarks()
        => (IsMarked ? 1 : 0) + _items.Sum(item => item.CountMarks()) + _properties.Values.Sum(property => property.CountMarks());
}
