namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// Records which names the reports use, for the debug information.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§8).
/// </summary>
/// <param name="fileName">The name of the mapping file, or <c>null</c>.</param>
/// <param name="entries">The number of entries in it.</param>
internal sealed class NetworkNameUsage(string? fileName, int entries)
{
    private readonly SortedSet<string> _fromFile = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _fromPlan = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, string> _unnamed = new(StringComparer.Ordinal);

    /// <summary>
    /// Records an address that a report shows.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="name">Its name, or <c>null</c>.</param>
    internal void Add(AddressRange address, AddressName? name)
    {
        if (name is null)
        {
            _unnamed[address.SortKey] = address.Shown;
            return;
        }

        foreach (var network in name.Networks)
        {
            (network.IsInFile ? _fromFile : _fromPlan).Add(network.Name);
        }
    }

    /// <summary>
    /// Lists the facts.
    /// </summary>
    /// <returns>A label and the names or addresses for each fact.</returns>
    internal IReadOnlyList<(string Label, IReadOnlyCollection<string> Items)> Facts()
    {
        var facts = new List<(string Label, IReadOnlyCollection<string> Items)>();
        if (fileName is not null)
        {
            facts.Add(($"Entries read from {fileName}: {Number(entries)}", []));
            facts.Add(($"Names used from {fileName}: {Number(_fromFile.Count)}", _fromFile));
        }

        facts.Add(($"Names used from this plan: {Number(_fromPlan.Count)}", _fromPlan));
        facts.Add(($"Addresses without a name: {Number(_unnamed.Count)}", _unnamed.Values));
        return facts;
    }

    private static string Number(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
