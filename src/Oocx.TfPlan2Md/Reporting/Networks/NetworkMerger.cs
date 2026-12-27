namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// Joins what the mapping file and the plan say about the same range.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§4).
/// </summary>
internal static class NetworkMerger
{
    /// <summary>
    /// Joins the entries of one range.
    /// </summary>
    /// <param name="entries">The entries of the mapping file.</param>
    /// <param name="planned">The networks of the plan.</param>
    /// <returns>One item for each owner of the range.</returns>
    internal static List<NamedNetwork> Merge(IReadOnlyList<NetworkMappingEntry> entries, IReadOnlyList<NamedNetwork> planned)
    {
        var networks = new List<NamedNetwork>();
        foreach (var network in planned)
        {
            var index = networks.FindIndex(known => IsSameOwner(known, network));
            if (index < 0)
            {
                networks.Add(network);
            }
            else if (network.Change > networks[index].Change)
            {
                networks[index] = network with { ResourceId = network.ResourceId ?? networks[index].ResourceId };
            }
        }

        // An entry with the ID of a network comes first, so that no entry that only seems to mean this network takes it.
        // An entry without an ID can only mean the network of the plan if there is one of each.
        var withoutId = entries.Where(entry => entry.ResourceId is null).ToList();
        var others = new List<NamedNetwork>();
        foreach (var entry in entries.OrderBy(entry => entry.ResourceId is null).ThenByDescending(entry => networks.Exists(network => HasIdOf(network, entry))).ToList())
        {
            var index = withoutId.Contains(entry) ? OnlyNetwork(networks, withoutId.Count) : FindMeant(networks, entry);
            if (index < 0)
            {
                others.Add(new NamedNetwork(entry.Range, entry.Name)
                {
                    Description = entry.Description,
                    ResourceId = entry.ResourceId,
                    Resource = entry.Resource,
                    IsInFile = true,
                    IsNetwork = entry.IsNetwork,
                });
                continue;
            }

            networks[index] = networks[index] with
            {
                Name = entry.Name,
                Description = entry.Description ?? networks[index].Description,
                ResourceId = entry.ResourceId ?? networks[index].ResourceId,
                Resource = entry.Resource ?? networks[index].Resource,
                IsInFile = true,
            };
        }

        networks.AddRange(others);
        return networks;
    }

    private static int OnlyNetwork(List<NamedNetwork> networks, int entries)
    {
        if (entries != 1)
        {
            return -1;
        }

        var remaining = networks.FindAll(network => !network.IsGone && !network.IsInFile);
        if (remaining.Count == 0 && networks.TrueForAll(network => network.IsGone))
        {
            remaining = networks;
        }

        return remaining.Count == 1 ? networks.IndexOf(remaining[0]) : -1;
    }

    private static bool IsSameOwner(NamedNetwork first, NamedNetwork second)
        => first.ResourceId is not null && second.ResourceId is not null
            ? IsSameText(first.ResourceId, second.ResourceId)
            : IsSamePath(first.Resource!, second.Resource!) && first.Owner is not null && second.Owner is not null && first.IsGone == second.IsGone;

    private static int FindMeant(List<NamedNetwork> networks, NetworkMappingEntry entry)
    {
        var index = networks.FindIndex(network => !network.IsInFile && HasIdOf(network, entry));
        return index >= 0 ? index : networks.FindIndex(network => !network.IsInFile && SeemsMeantBy(network, entry));
    }

    private static bool HasIdOf(NamedNetwork network, NetworkMappingEntry entry)
        => IsSameText(network.ResourceId, entry.ResourceId) || network.Related.Any(id => IsSameText(id, entry.ResourceId));

    /// <summary>
    /// Checks a network whose ID is not the one of the entry. Only one resource can have a public address, whatever the script
    /// and the plan call it.
    /// </summary>
    private static bool SeemsMeantBy(NamedNetwork network, NetworkMappingEntry entry)
        => (network.ResourceId is null && entry.Resource is not null && IsSamePath(network.Resource!, entry.Resource))
            || (entry.Range.IsSingle && !network.IsNetwork && PublicAddresses.Contain(entry.Range));

    /// <summary>
    /// Compares two resources, of which one may not know the network around it.
    /// </summary>
    private static bool IsSamePath(NetworkResource first, NetworkResource second)
        => first.Kind == second.Kind && first.Path.Reverse().Zip(second.Path.Reverse()).All(names => IsSameText(names.First, names.Second));

    private static bool IsSameText(string? first, string? second) => first is not null && string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Tells the addresses that exist only once in the Internet from those that many networks use.
/// </summary>
internal static class PublicAddresses
{
    private static readonly AddressRange[] Shared = new[]
    {
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12", "192.168.0.0/16", "224.0.0.0/3",
        "::/8", "fc00::/7", "fe80::/10", "ff00::/8",
    }.Select(text => AddressRange.TryParse(text)!).ToArray();

    /// <summary>
    /// Checks a single address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns><c>true</c> if only one resource can have it.</returns>
    internal static bool Contain(AddressRange address) => !Array.Exists(Shared, range => range.Contains(address));
}
