namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// Finds the named networks around and inside a range without comparing it with all of them.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§4).
/// </summary>
internal sealed class NetworkIndex
{
    private readonly Dictionary<(bool IsIpv6, int Length, UInt128 First), List<NamedNetwork>> _byRange;
    private readonly (bool IsIpv6, int Length)[] _lengths;
    private readonly List<NamedNetwork> _sorted;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetworkIndex"/> class.
    /// </summary>
    /// <param name="networks">The networks.</param>
    internal NetworkIndex(IEnumerable<NamedNetwork> networks)
    {
        _byRange = networks.GroupBy(network => Key(network.Range)).ToDictionary(group => group.Key, group => group.ToList());
        _lengths = _byRange.Keys.Select(key => (key.IsIpv6, key.Length)).Distinct().OrderByDescending(key => key.Length).ToArray();
        _sorted = _byRange.Values.SelectMany(items => items)
            .OrderBy(network => network.Range.SortKey, StringComparer.Ordinal).ThenBy(network => network.FullName, StringComparer.Ordinal).ToList();
    }

    /// <summary>Gets the networks, sorted by address, and a wider one before those in it.</summary>
    internal IReadOnlyList<NamedNetwork> Networks => _sorted;

    /// <summary>
    /// Returns what identifies a range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <returns>The key.</returns>
    internal static (bool IsIpv6, int Length, UInt128 First) Key(AddressRange range) => (range.IsIpv6, range.Length, range.First);

    /// <summary>
    /// Finds the networks with exactly this range or a wider one.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <returns>The networks of each size, the smallest first.</returns>
    internal List<List<NamedNetwork>> Around(AddressRange range)
    {
        var found = new List<List<NamedNetwork>>();
        foreach (var (isIpv6, length) in _lengths)
        {
            if (isIpv6 == range.IsIpv6 && length <= range.Length && _byRange.TryGetValue((isIpv6, length, range.FirstWith(length)), out var networks))
            {
                found.Add(networks);
            }
        }

        return found;
    }

    /// <summary>
    /// Finds the widest networks inside a range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <returns>The networks, sorted by address.</returns>
    internal List<NamedNetwork> Inside(AddressRange range)
    {
        var inside = new List<NamedNetwork>();
        for (var index = FirstFrom(range.SortKey); index < _sorted.Count && range.Contains(_sorted[index].Range); index++)
        {
            var network = _sorted[index].Range;
            if (network.Length > range.Length && (inside.Count == 0 || !inside[^1].Range.Contains(network) || inside[^1].Range.Length == network.Length))
            {
                inside.Add(_sorted[index]);
            }
        }

        return inside;
    }

    private int FirstFrom(string sortKey)
    {
        var (low, high) = (0, _sorted.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (string.CompareOrdinal(_sorted[middle].Range.SortKey, sortKey) < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}
