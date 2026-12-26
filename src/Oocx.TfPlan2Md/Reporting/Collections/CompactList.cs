using System.Collections;

namespace Oocx.TfPlan2Md.Reporting.Collections;

/// <summary>
/// A list for small classes of a single view. It has the members of <see cref="List{T}"/> that these views need.
/// </summary>
/// <remarks>
/// Every class that is used in a <see cref="List{T}"/> or in a query adds three to nine kilobytes to the binary: the
/// framework's list has about 50 related types, and each query method adds more. This list has no generic interface, so
/// it adds almost nothing per class (docs/adr-015-size-sensitive-framework-features.md). Use it for a class that only
/// lives inside a view; use the framework's list where other code needs its interfaces.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (size).
/// </remarks>
/// <typeparam name="T">The class.</typeparam>
internal sealed class CompactList<T> : IEnumerable
    where T : class
{
    /// <summary>The items, with free places at the end.</summary>
    private object[] _items = [];

    /// <summary>Gets the number of items.</summary>
    internal int Count { get; private set; }

    /// <summary>
    /// Gets an item.
    /// </summary>
    /// <param name="index">The position.</param>
    internal T this[int index] => (T)_items[index];

    /// <summary>
    /// Adds an item.
    /// </summary>
    /// <param name="item">The item.</param>
    internal void Add(T item)
    {
        if (Count == _items.Length)
        {
            Array.Resize(ref _items, Math.Max(4, Count * 2));
        }

        _items[Count++] = item;
    }

    /// <summary>
    /// Adds items.
    /// </summary>
    /// <param name="items">The items.</param>
    internal void AddRange(CompactList<T> items) => items.ForEach(Add);

    /// <summary>
    /// Adds an item before the first one that has a higher place in an order, so the list stays in this order.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="compare">Compares two items.</param>
    internal void Insert(T item, Comparison<T> compare)
    {
        var low = 0;
        var high = Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (compare(this[middle], item) > 0)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        Add(item);
        Array.Copy(_items, low, _items, low + 1, Count - 1 - low);
        _items[low] = item;
    }

    /// <summary>
    /// Tells whether an item is in the list.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns><c>true</c> if it is.</returns>
    internal bool Contains(T item) => Exists(other => ReferenceEquals(other, item));

    /// <summary>
    /// Tells whether an item meets a condition.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns><c>true</c> if one does.</returns>
    internal bool Exists(Func<T, bool> condition) => Find(condition) is not null;

    /// <summary>
    /// Finds the first item that meets a condition.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns>The item, or <c>null</c>.</returns>
    internal T? Find(Func<T, bool> condition)
    {
        for (var index = 0; index < Count; index++)
        {
            if (condition(this[index]))
            {
                return this[index];
            }
        }

        return null;
    }

    /// <summary>
    /// Finds all items that meet a condition.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns>The items.</returns>
    internal CompactList<T> FindAll(Func<T, bool> condition)
    {
        var found = new CompactList<T>();
        ForEach(item =>
        {
            if (condition(item))
            {
                found.Add(item);
            }
        });
        return found;
    }

    /// <summary>
    /// Does something with each item.
    /// </summary>
    /// <param name="action">What to do.</param>
    internal void ForEach(Action<T> action)
    {
        for (var index = 0; index < Count; index++)
        {
            action(this[index]);
        }
    }

    /// <summary>
    /// Starts a <c>foreach</c> loop.
    /// </summary>
    /// <returns>The place before the first item.</returns>
    public Enumerator GetEnumerator() => new(this);

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => _items.Take(Count).GetEnumerator();

    /// <summary>
    /// The place of a <c>foreach</c> loop.
    /// </summary>
    /// <param name="list">The list.</param>
    internal struct Enumerator(CompactList<T> list)
    {
        /// <summary>The number of items that the loop has started.</summary>
        private int _started;

        /// <summary>Gets the item.</summary>
        public readonly T Current => list[_started - 1];

        /// <summary>
        /// Goes to the next item.
        /// </summary>
        /// <returns><c>false</c> after the last item.</returns>
        public bool MoveNext() => ++_started <= list.Count;
    }
}
