using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// Finds address ranges that Azure does not allow: subnets that overlap or lie outside their network, and peered networks
/// that overlap.
/// </summary>
/// <remarks>
/// Only ranges that can be read are compared. Source of the rules, checked on 2026-12-26:
/// https://learn.microsoft.com/azure/virtual-network/virtual-networks-faq (sections "Configuration" and "Virtual network
/// peering").
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5, review notes).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the network model with the notes of the report (docs/features/171-html-output/).")]
internal static class NetworkNotes
{
    /// <summary>
    /// Finds the notes of a plan.
    /// </summary>
    /// <param name="networks">The networks.</param>
    /// <param name="cards">The addresses of the resources that have a card.</param>
    /// <returns>The notes.</returns>
    internal static IEnumerable<ReviewNote> Find(CompactList<VirtualNetwork> networks, IReadOnlySet<string> cards)
    {
        var pairs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var network in networks)
        {
            if (network.SpaceAfter is null)
            {
                continue;
            }

            if (CardOf(network, cards) is { } card)
            {
                if (Overlaps(network) is { } overlaps)
                {
                    yield return new ReviewNote(card, overlaps);
                }

                if (Outside(network) is { } outside)
                {
                    yield return new ReviewNote(card, outside);
                }
            }

            foreach (var peer in network.Peers)
            {
                // Both networks know the peering, but one note is enough. Without a card for it, nothing about them changes.
                var target = CardOf(network, peer, cards);
                if (target is not null && peer.Clash(network) is { Count: > 0 } clash && pairs.Add(peer.Network!.Resource.Address + "\n" + network.Resource.Address) && pairs.Add(network.Resource.Address + "\n" + peer.Network.Resource.Address))
                {
                    yield return Peering(network, peer, clash, target);
                }
            }
        }
    }

    /// <summary>
    /// Creates the note about two peered networks that overlap.
    /// </summary>
    /// <param name="network">The network at one end.</param>
    /// <param name="peer">The network at the other end.</param>
    /// <param name="clash">The addresses that both have.</param>
    /// <param name="card">The resource whose card gets the note.</param>
    /// <returns>The note.</returns>
    private static ReviewNote Peering(VirtualNetwork network, PeeredNetwork peer, List<AddressRange> clash, ResourceChangeModel card)
    {
        var remote = peer.Network!;
        var isRemote = IsAbout(card, remote);
        var owner = isRemote ? remote : network;
        var note = new NoteText().Text("The address space of ").Code(owner.Name).Text(" overlaps the peered network ").Code((isRemote ? network : remote).Name).Text(" at ");
        foreach (var range in clash)
        {
            note.Item().Code(range.Text);
        }

        return new ReviewNote(card, note.End(". Azure does not allow a peering between networks that overlap.")!);
    }

    /// <summary>
    /// Finds the card for a note about two peered networks: that of the network whose address space changes, else of the
    /// one that has a card, else of the peering, else of a subnet that shows the map of one of them.
    /// </summary>
    /// <param name="network">The network at one end.</param>
    /// <param name="peer">The network at the other end.</param>
    /// <param name="cards">The addresses of the resources that have a card.</param>
    /// <returns>The resource, or <c>null</c> if none of them has a card.</returns>
    private static ResourceChangeModel? CardOf(VirtualNetwork network, PeeredNetwork peer, IReadOnlySet<string> cards)
    {
        if (peer.Network is not { } remote)
        {
            return null;
        }

        var isRemote = Holds(remote, cards) && (!Holds(network, cards) || (!network.ChangesSpace && remote.ChangesSpace));
        var owner = isRemote ? remote : network;
        if (Holds(owner, cards))
        {
            return owner.Resource;
        }

        return cards.Contains(peer.Peering.Address) ? peer.Peering : CardOf(network, cards) ?? CardOf(remote, cards);
    }

    /// <summary>
    /// Tells whether a resource is a network or one of its subnets.
    /// </summary>
    /// <param name="card">The resource.</param>
    /// <param name="network">The network.</param>
    /// <returns><c>true</c> if it is.</returns>
    private static bool IsAbout(ResourceChangeModel card, VirtualNetwork network)
        => ReferenceEquals(card, network.Resource) || network.Subnets.Exists(subnet => ReferenceEquals(subnet.Resource, card));

    /// <summary>
    /// Finds the resource whose card shows the map of a network.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <param name="cards">The addresses of the resources that have a card.</param>
    /// <returns>The network, else its first changed subnet with a card, else <c>null</c>.</returns>
    internal static ResourceChangeModel? CardOf(VirtualNetwork network, IReadOnlySet<string> cards)
        => cards.Contains(network.Resource.Address)
            ? network.Resource
            : network.Subnets.Find(subnet => subnet.Resource is { } resource && subnet.Action != TerraformActions.NoOp && cards.Contains(resource.Address))?.Resource;

    /// <summary>
    /// Returns the subnets that share addresses after the change.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <returns>Each pair with the shared range.</returns>
    internal static List<SubnetClash> Clashes(VirtualNetwork network)
    {
        var clashes = new List<SubnetClash>();
        var subnets = network.Subnets.FindAll(subnet => subnet.After is not null);
        for (var first = 0; first < subnets.Count; first++)
        {
            for (var second = first + 1; second < subnets.Count; second++)
            {
                // A network also lists the subnets with a resource of their own. Without a name, both can be the same one.
                var (one, other) = (subnets[first], subnets[second]);
                if (one.Resource is null == other.Resource is null || (one.Name.Text is not null && other.Name.Text is not null))
                {
                    one.After!.Shared(other.After!).ForEach(shared => clashes.Add(new SubnetClash(one, other, shared)));
                }
            }
        }

        return clashes;
    }

    /// <summary>
    /// Returns the ranges of a subnet that are not inside the address space.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <param name="subnet">The subnet.</param>
    /// <returns>The ranges; empty when a part of the address space cannot be read.</returns>
    internal static List<AddressRange> NotCovered(VirtualNetwork network, Subnet subnet)
    {
        var outside = new List<AddressRange>();
        if (network.SpaceAfter is { Gaps: StateGap.None } space && subnet.After is { } ranges)
        {
            foreach (var range in ranges.Known)
            {
                if (!space.Cover(range))
                {
                    outside.Add(range);
                }
            }
        }

        return outside;
    }

    /// <summary>
    /// Returns the name of a subnet.
    /// </summary>
    /// <param name="subnet">The subnet.</param>
    /// <returns>The name, else the address of its resource, else a placeholder.</returns>
    internal static string SubnetName(Subnet subnet)
        => subnet.Name.Text ?? subnet.Resource?.Address ?? (subnet.Name.Gap == StateGap.Sensitive ? Reporting.Masking.SensitiveValueTokens.Placeholder : "(known after apply)");

    /// <summary>
    /// Tells whether a network has a card.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <param name="cards">The addresses of the resources that have a card.</param>
    /// <returns><c>true</c> if it has.</returns>
    private static bool Holds(VirtualNetwork network, IReadOnlySet<string> cards) => cards.Contains(network.Resource.Address);

    /// <summary>
    /// Writes the notes about subnets that overlap.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <returns>The text, or <c>null</c>.</returns>
    private static IReadOnlyList<DisplayPart>? Overlaps(VirtualNetwork network)
    {
        var note = new NoteText().Text("Subnets of ").Code(network.Name).Text(" overlap: ");
        foreach (var clash in Clashes(network))
        {
            note.Item().Code(SubnetName(clash.First)).Text(" and ").Code(SubnetName(clash.Second)).Text(" at ").Code(clash.Shared.Text);
        }

        return note.End(". Azure does not allow that.");
    }

    /// <summary>
    /// Writes the note about subnets outside the address space.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <returns>The text, or <c>null</c>.</returns>
    private static IReadOnlyList<DisplayPart>? Outside(VirtualNetwork network)
    {
        var note = new NoteText().Text("Not inside the address space of ").Code(network.Name).Text(": ");
        foreach (var subnet in network.Subnets)
        {
            foreach (var range in NotCovered(network, subnet))
            {
                note.Item().Code(SubnetName(subnet)).Text(" ").Code(range.Text);
            }
        }

        return note.End(". Azure does not allow a subnet there.");
    }
}
