namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Numbers the values of an open-ended filter (modules, providers, types) into the stylesheet's fixed slots.
/// </summary>
/// <remarks>
/// Values get slots in order while they fit. When a plan has more values than slots, the last slot takes every
/// remaining value and its filter entry reads "N other …".
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.1 facet filters).
/// </remarks>
internal static class FacetSlots
{
    /// <summary>
    /// Numbers the distinct values of an open-ended facet in ordinal order.
    /// </summary>
    /// <param name="values">The value of each resource.</param>
    /// <param name="slots">The number of slots.</param>
    /// <param name="otherName">The plural noun for the "other" entry.</param>
    /// <returns>The filter entries and the slot of each value.</returns>
    internal static (IReadOnlyList<FacetValue> Entries, Dictionary<string, int> Slots) Assign(IEnumerable<string> values, int slots, string otherName)
    {
        var counts = values
            .GroupBy(value => value, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => (Label: group.Key, Count: group.Count()))
            .ToList();
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < counts.Count; index++)
        {
            map[counts[index].Label] = Slot(index, counts.Count, slots);
        }

        return (Fold(counts, slots, otherName), map);
    }

    /// <summary>
    /// Builds the filter entries: one per value while they fit, and one "other" entry for the rest.
    /// </summary>
    /// <param name="counts">The values in slot order with their counts.</param>
    /// <param name="slots">The number of slots.</param>
    /// <param name="otherName">The plural noun for the "other" entry.</param>
    /// <returns>The entries.</returns>
    internal static List<FacetValue> Fold(List<(string Label, int Count)> counts, int slots, string otherName)
    {
        if (counts.Count <= slots)
        {
            return counts.Select((entry, index) => new FacetValue(entry.Label, index, entry.Count)).ToList();
        }

        var entries = counts.Take(slots - 1).Select((entry, index) => new FacetValue(entry.Label, index, entry.Count)).ToList();
        var rest = counts.Skip(slots - 1).ToList();
        var label = $"{rest.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)} other {otherName}";
        entries.Add(new FacetValue(label, slots - 1, rest.Sum(entry => entry.Count)));
        return entries;
    }

    /// <summary>
    /// Finds the slot of the value at an index.
    /// </summary>
    /// <param name="index">The value's index in slot order.</param>
    /// <param name="count">The number of values.</param>
    /// <param name="slots">The number of slots.</param>
    /// <returns>The index, or the last slot for every value beyond the others.</returns>
    internal static int Slot(int index, int count, int slots)
        => count <= slots ? index : Math.Min(index, slots - 1);
}
