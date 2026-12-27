using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Reporting.Networks;

/// <summary>
/// A part of a resource that owns addresses in one state of the resource.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Resource">The kind and the names of the owner.</param>
/// <param name="ResourceId">The ID, or <c>null</c> if it is not known yet.</param>
/// <param name="Ranges">The ranges.</param>
/// <param name="IsNetwork">Whether the owner is itself a network.</param>
/// <param name="IsInline">Whether the owner is written inside another resource, such as a subnet in its virtual network.</param>
internal sealed record OwnedNetwork(string Name, NetworkResource Resource, string? ResourceId, IReadOnlyList<AddressRange> Ranges, bool IsNetwork, bool IsInline = false)
{
    /// <summary>Gets the IDs of other resources that the addresses also belong to.</summary>
    internal IReadOnlyList<string> Related { get; init; } = [];
}

/// <summary>
/// The owners of addresses in one state of a resource.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§3).
/// </summary>
internal sealed class OwnedNetworks
{
    /// <summary>Gets the owners.</summary>
    internal List<OwnedNetwork> Items { get; } = [];

    /// <summary>
    /// Gets a value indicating whether a name or a range is sensitive, known only after apply or not understood. Nothing may
    /// be concluded then from an owner or a range that is missing here.
    /// </summary>
    internal bool IsIncomplete { get; private set; }

    /// <summary>
    /// Adds an owner. A name or a range that the state hides or does not know yet is left out.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="name">The name.</param>
    /// <param name="id">The ID.</param>
    /// <param name="ranges">The attributes with addresses or ranges.</param>
    /// <param name="related">The IDs of other resources that the addresses also belong to.</param>
    internal void Add(string kind, StateNode name, StateNode id, IEnumerable<StateNode> ranges, IEnumerable<StateNode>? related = null)
    {
        var known = Ranges(ranges);
        if (NameOf(name) is { } ownName)
        {
            Items.Add(new OwnedNetwork(ownName, new NetworkResource(kind, [ownName]), NetworkText.OneLine(id.Text), known, IsNetwork: false)
            {
                Related = (related ?? []).Select(node => node.Text).OfType<string>().ToList(),
            });
        }
    }

    /// <summary>
    /// Adds a network, or a part of one.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="name">The name.</param>
    /// <param name="parent">The name of the network around it, or <c>null</c>.</param>
    /// <param name="id">The ID.</param>
    /// <param name="ranges">The attribute with the ranges.</param>
    /// <param name="isInline">Whether the network is written inside another resource.</param>
    internal void AddNetwork(string kind, StateNode name, string? parent, StateNode id, StateNode ranges, bool isInline = false)
    {
        var known = Ranges([ranges]);
        if (NameOf(name) is { } ownName)
        {
            Items.Add(new OwnedNetwork(ownName, new NetworkResource(kind, NetworkText.OneLine(parent) is { } around ? [around, ownName] : [ownName]), NetworkText.OneLine(id.Text), known, IsNetwork: true, isInline));
        }
    }

    /// <summary>
    /// Records that the state hides or does not know a part of the owners.
    /// </summary>
    /// <param name="node">The attribute with them.</param>
    internal void Check(StateNode node) => IsIncomplete |= node.Gap != StateGap.None;

    private string? NameOf(StateNode name)
    {
        var text = NetworkText.OneLine(name.Text);
        IsIncomplete |= text is null;
        return text;
    }

    private List<AddressRange> Ranges(IEnumerable<StateNode> nodes)
    {
        var known = new List<AddressRange>();
        foreach (var node in nodes.SelectMany(range => range.Filled()))
        {
            if (node.Text is { } text && AddressRange.TryParseAny(text) is { } range)
            {
                known.Add(range);
            }
            else
            {
                IsIncomplete = true;
            }
        }

        return known;
    }
}

/// <summary>
/// Reads the owners of addresses from the resources of a Terraform provider.
/// </summary>
internal interface INetworkOwnerReader
{
    /// <summary>
    /// Reads one state of a resource.
    /// </summary>
    /// <param name="resourceType">The type of the resource.</param>
    /// <param name="state">The state, with hidden values marked.</param>
    /// <returns>The owners, or <c>null</c> if resources of this type own no addresses.</returns>
    OwnedNetworks? Read(string resourceType, StateNode state);
}
