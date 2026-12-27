namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// The name of an address.
/// </summary>
/// <param name="Text">The text next to the address, for example <c>in snet-build</c>.</param>
/// <param name="Networks">The networks that the text names.</param>
/// <param name="Around">The wider networks around them, the smallest first.</param>
internal sealed record AddressName(string Text, IReadOnlyList<NamedNetwork> Networks, IReadOnlyList<NamedNetwork> Around)
{
    /// <summary>Gets a value indicating whether the networks are wider than the address.</summary>
    internal bool IsInside { get; init; }
}

/// <summary>
/// Finds the names of addresses in the networks of the plan and the mapping file.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§4).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins both sources of names; most of the coupling is collections and LINQ.")]
internal sealed class NetworkNames
{
    private const string Separator = " or ";
    private readonly NetworkIndex _index;
    private readonly HashSet<string> _ambiguous;

    private NetworkNames(IReadOnlyList<NetworkMappingEntry> entries, IReadOnlyList<NamedNetwork> planned, string? fileName, bool recordsUsage)
    {
        FileName = fileName;
        Usage = recordsUsage ? new NetworkNameUsage(fileName, entries.Count) : null;
        _index = new NetworkIndex(Merge(entries, planned));
        _ambiguous = _index.Networks.Where(network => network.IsNetwork)
            .GroupBy(network => network.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(network => network.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any())
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets the instance without any names.</summary>
    internal static NetworkNames None { get; } = new([], [], null, recordsUsage: false);

    /// <summary>Gets the name of the mapping file, or <c>null</c>.</summary>
    internal string? FileName { get; }

    /// <summary>Gets the names that the reports use, or <c>null</c> without debug information.</summary>
    internal NetworkNameUsage? Usage { get; }

    /// <summary>Gets a value indicating whether there is nothing to look up.</summary>
    internal bool IsEmpty => _index.Networks.Count == 0 && Usage is null;

    /// <summary>
    /// Joins the names of both sources.
    /// </summary>
    /// <param name="entries">The entries of the mapping file.</param>
    /// <param name="planned">The networks of the plan.</param>
    /// <param name="fileName">The name of the mapping file, or <c>null</c>.</param>
    /// <param name="recordsUsage">Whether to record which names the reports use.</param>
    /// <returns>The names.</returns>
    internal static NetworkNames Create(IReadOnlyList<NetworkMappingEntry> entries, IReadOnlyList<NamedNetwork> planned, string? fileName = null, bool recordsUsage = false)
        => entries.Count + planned.Count == 0 && !recordsUsage ? None : new NetworkNames(entries, planned, fileName, recordsUsage);

    /// <summary>
    /// Finds the name of an address or a range.
    /// </summary>
    /// <param name="address">The text of the address.</param>
    /// <param name="card">The Terraform addresses of the resources in the card that shows it. The card does not repeat their names.</param>
    /// <returns>The name, or <c>null</c>.</returns>
    internal AddressName? Find(string address, IReadOnlySet<string>? card = null)
    {
        if (IsEmpty || AddressRange.TryParseAny(address) is not { Length: > 0 } range)
        {
            return null;
        }

        var found = _index.Around(range);
        if (found.Count > 0 && card is not null && found[0][0].Range.Length == range.Length
            && found[0].FindAll(network => network.Owner is not null && card.Contains(network.Owner)) is { Count: > 0 } own)
        {
            if (own.FindAll(network => !string.Equals(network.Name, network.OwnName, StringComparison.OrdinalIgnoreCase)) is { Count: > 0 } renamed)
            {
                found[0] = renamed;
            }
            else if (own.Exists(network => network.IsNetwork))
            {
                return null;
            }
            else
            {
                found.RemoveAt(0);
            }
        }

        if (found.Count == 0)
        {
            Usage?.Add(range, null);
            return null;
        }

        var isInside = found[0][0].Range.Length != range.Length;
        var name = new AddressName((isInside ? "in " : string.Empty) + Text(found[0]), found[0], found.Skip(1).SelectMany(networks => networks).ToList()) { IsInside = isInside };
        Usage?.Add(range, name);
        return name;
    }

    /// <summary>
    /// Returns the resources whose names a card shows anyway.
    /// </summary>
    /// <param name="change">The resource of the card.</param>
    /// <returns>The Terraform addresses of the resource and of the resources that the card joins with it.</returns>
    internal static IReadOnlySet<string> OwnersIn(ResourceChangeModel change)
    {
        var owners = new HashSet<string>(StringComparer.Ordinal);
        Add(change);
        return owners;

        void Add(ResourceChangeModel resource)
        {
            owners.Add(resource.Address);
            foreach (var child in resource.MergedChildResources)
            {
                Add(child);
            }
        }
    }

    /// <summary>
    /// Lists the widest named networks inside a range.
    /// </summary>
    /// <param name="address">The text of the range.</param>
    /// <returns>The networks, sorted by address. None for a range with all addresses.</returns>
    internal IReadOnlyList<NamedNetwork> Inside(string address)
        => !IsEmpty && AddressRange.TryParseAny(address) is { Length: > 0, IsSingle: false } range ? _index.Inside(range) : [];

    /// <summary>
    /// Returns the name of a network, with the network around it if the name alone is not clear.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <returns>The name.</returns>
    internal string NameOf(NamedNetwork network)
        => network.IsNetwork && _ambiguous.Contains(network.Name) && network.Resource is { } resource && string.Equals(resource.Path[^1], network.Name, StringComparison.OrdinalIgnoreCase)
            ? resource.FullName
            : network.Name;

    private static List<NamedNetwork> Merge(IReadOnlyList<NetworkMappingEntry> entries, IReadOnlyList<NamedNetwork> planned)
    {
        var entriesByRange = entries.ToLookup(entry => NetworkIndex.Key(entry.Range));
        var plannedByRange = planned.Where(network => network.Range.Length > 0).ToLookup(network => NetworkIndex.Key(network.Range));
        return entriesByRange.Select(group => group.Key).Union(plannedByRange.Select(group => group.Key))
            .SelectMany(key => NetworkMerger.Merge([.. entriesByRange[key]], [.. plannedByRange[key]]))
            .ToList();
    }

    private string Text(List<NamedNetwork> networks)
    {
        var current = Names(networks.FindAll(network => !network.IsGone));
        var gone = networks.FindAll(network => network.IsGone);
        var old = Names(gone).Except(current, StringComparer.Ordinal).ToList();
        if (old.Count == 0)
        {
            return Join(current);
        }

        if (current.Count > 0)
        {
            return $"{Join(current)}, before: {Join(old)}";
        }

        return Join(old) + (gone.Exists(network => network.Change == NetworkChange.Left) ? ", before" : ", removed");
    }

    private List<string> Names(List<NamedNetwork> networks) => networks.Select(NameOf).Distinct(StringComparer.Ordinal).ToList();

    private static string Join(List<string> names)
    {
        const int named = 2;
        var text = string.Join(Separator, names.Take(named));
        var others = names.Count - named;
        if (others <= 0)
        {
            return text;
        }

        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{text} and {others} ") + (others == 1 ? "other" : "others");
    }
}
