using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// Joins the virtual networks of a plan with their subnets and peerings.
/// </summary>
/// <remarks>
/// It reads every resource of the plan, because an unchanged subnet can be merged into the card of its network or be
/// removed by a filter, and it still uses its range.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins three resource types with the configuration (docs/features/171-html-output/).")]
internal sealed class NetworkPlan
{
    /// <summary>The attribute with the name of a network, of its own subnets and of its peerings.</summary>
    private const string NetworkName = "virtual_network_name";

    /// <summary>The attribute with the ID of the network at the other end of a peering.</summary>
    private const string RemoteId = "remote_virtual_network_id";

    /// <summary>The attribute with the subnets inside a network.</summary>
    private const string InlineSubnets = "subnet";

    /// <summary>Finds the resources behind the references of the configuration.</summary>
    private readonly OwnerFinder _finder;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetworkPlan"/> class.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    private NetworkPlan(ReportModel model)
    {
        var resources = PlanOwner.Managed(model);
        var owners = PlanOwner.OfType(resources, "azurerm_virtual_network").Select(PlanOwner (resource) => new VirtualNetwork(resource)).ToList();
        owners.ForEach(owner => Networks.Add((VirtualNetwork)owner));
        _finder = new OwnerFinder(owners, resources, model.Configuration);
        foreach (var subnet in PlanOwner.OfType(resources, "azurerm_subnet"))
        {
            _finder.Assign(subnet, NetworkName, (network, before, after) => ((VirtualNetwork)network).Subnets.Add(SubnetReader.Separate(subnet, before, after)));
        }

        foreach (var network in Networks)
        {
            AddInlineSubnets(network);
        }

        foreach (var peering in PlanOwner.OfType(resources, "azurerm_virtual_network_peering"))
        {
            AddPeering(peering);
        }
    }

    /// <summary>Gets the networks.</summary>
    internal CompactList<VirtualNetwork> Networks { get; } = [];

    /// <summary>
    /// Reads the networks of a plan.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The networks; empty for a plan without one.</returns>
    internal static CompactList<VirtualNetwork> Read(ReportModel model)
        => PlanOwner.OfType(model.PlanResources, "azurerm_virtual_network").Any() ? new NetworkPlan(model).Networks : [];

    /// <summary>
    /// Adds the subnets inside a network. The provider also lists subnets there that have a resource of their own; that
    /// resource says more, for example that the subnet is destroyed.
    /// </summary>
    /// <param name="network">The network.</param>
    private void AddInlineSubnets(VirtualNetwork network)
    {
        // Terraform also says "known after apply" when the configuration of a new network has no subnet inside it.
        var isNew = network.After?[InlineSubnets].Gap == StateGap.Unknown && network.Before is null;
        var before = network.Inline(network.Before, InlineSubnets);
        var after = isNew && !_finder.IsConfigured(network.Resource, InlineSubnets) ? [] : network.Inline(network.After, InlineSubnets);
        PlanOwner.Pair(before, after, (old, added) => network.Subnets.Add(SubnetReader.Inline(network, old, added)));
    }

    /// <summary>
    /// Adds a peering that exists after the change to the networks at both ends.
    /// </summary>
    /// <param name="peering">The peering.</param>
    private void AddPeering(ResourceChangeModel peering)
    {
        if (StateNode.Of(peering, before: false) is not { } state)
        {
            return;
        }

        var local = _finder.Owner(peering, state, NetworkName, isBefore: false) as VirtualNetwork;
        var remote = _finder.ById(peering, state, RemoteId) as VirtualNetwork;

        // Only then, whole networks are not peered, and their address spaces may overlap.
        // Source, checked on 2026-12-26: https://learn.microsoft.com/azure/virtual-network/how-to-configure-subnet-peering
        var scope = state["peer_complete_virtual_networks_enabled"];
        var notCompared = scope switch
        {
            { Text: "false" } => " is peered only with single subnets, so the address spaces were not compared.",
            { Gap: not StateGap.None } => " may be peered only with single subnets, so the address spaces were not compared.",
            _ => null,
        };
        Connect(local, remote, state[RemoteId]);
        Connect(remote, local, state[NetworkName]);

        void Connect(VirtualNetwork? network, VirtualNetwork? other, StateNode otherName)
        {
            if (network is null || ReferenceEquals(network, other))
            {
                return;
            }

            var peer = new PeeredNetwork(other?.Name ?? otherName.Text?.Split('/')[^1] ?? string.Empty, other, peering, notCompared);
            var known = network.Peers.FindIndex(candidate => other is null ? candidate.Network is null && peer.Name.Length > 0 && candidate.Name == peer.Name : ReferenceEquals(candidate.Network, other));
            if (known < 0)
            {
                network.Peers.Add(peer);
            }
            else if (notCompared is not null)
            {
                network.Peers[known] = peer;
            }
        }
    }
}
