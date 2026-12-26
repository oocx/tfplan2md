using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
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
    private readonly NetworkFinder _finder;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetworkPlan"/> class.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    private NetworkPlan(ReportModel model)
    {
        var resources = model.PlanResources.Where(resource => string.IsNullOrWhiteSpace(resource.Deposed) && !resource.ModuleRelativeAddress.StartsWith("data.", StringComparison.Ordinal)).ToList();
        Networks = OfType(resources, "azurerm_virtual_network").Select(resource => new VirtualNetwork(resource, StateNode.Of(resource, before: true), StateNode.Of(resource, before: false))).ToList();
        _finder = new NetworkFinder(Networks, resources, model.Configuration);
        foreach (var subnet in OfType(resources, "azurerm_subnet"))
        {
            AddSubnet(subnet);
        }

        foreach (var network in Networks)
        {
            AddInlineSubnets(network);
        }

        foreach (var peering in OfType(resources, "azurerm_virtual_network_peering"))
        {
            AddPeering(peering);
        }
    }

    /// <summary>Gets the networks.</summary>
    internal IReadOnlyList<VirtualNetwork> Networks { get; }

    /// <summary>
    /// Reads the networks of a plan.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The networks; empty for a plan without one.</returns>
    internal static IReadOnlyList<VirtualNetwork> Read(ReportModel model)
        => model.PlanResources.Any(resource => IsType(resource, "azurerm_virtual_network")) ? new NetworkPlan(model).Networks : [];

    /// <summary>
    /// Returns the resources of a type.
    /// </summary>
    /// <param name="resources">The resources.</param>
    /// <param name="type">The type.</param>
    /// <returns>The matching resources.</returns>
    private static IEnumerable<ResourceChangeModel> OfType(IEnumerable<ResourceChangeModel> resources, string type)
        => resources.Where(resource => IsType(resource, type));

    /// <summary>
    /// Checks the type of a resource.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <param name="type">The type.</param>
    /// <returns><c>true</c> if it matches.</returns>
    private static bool IsType(ResourceChangeModel resource, string type) => string.Equals(resource.Type, type, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Adds a subnet resource to its network. A subnet that moves to another network is in both.
    /// </summary>
    /// <param name="resource">The subnet.</param>
    private void AddSubnet(ResourceChangeModel resource)
    {
        var before = StateNode.Of(resource, before: true);
        var after = StateNode.Of(resource, before: false);
        var old = before is null ? null : _finder.Owner(resource, before, NetworkName, isBefore: true);
        var current = after is null ? null : _finder.Owner(resource, after, NetworkName, isBefore: false);
        Add(old, before, ReferenceEquals(old, current) ? after : null);
        Add(ReferenceEquals(old, current) ? null : current, null, after);
        if (after is not null && current is null)
        {
            foreach (var network in _finder.PossibleOwners(after, NetworkName))
            {
                network.PossibleSubnets.Add(resource);
            }
        }

        void Add(VirtualNetwork? network, StateNode? old, StateNode? added)
        {
            if (network is not null)
            {
                network.Subnets.Add(SubnetReader.Separate(resource, old, added));
                network.SeparateSubnets.Add(NameOf(old));
                network.SeparateSubnets.Add(NameOf(added));
            }
        }
    }

    /// <summary>
    /// Returns the name of a subnet in a form that can be compared: Azure ignores upper and lower case.
    /// </summary>
    /// <param name="subnet">The subnet, or <c>null</c>.</param>
    /// <returns>The name; empty if it cannot be read.</returns>
    private static string NameOf(StateNode? subnet) => subnet?["name"].Text?.ToUpperInvariant() ?? string.Empty;

    /// <summary>
    /// Adds the subnets inside a network. The provider also lists subnets there that have a resource of their own; that
    /// resource says more, for example that the subnet is destroyed.
    /// </summary>
    /// <param name="network">The network.</param>
    private void AddInlineSubnets(VirtualNetwork network)
    {
        // Terraform also says "known after apply" when the configuration of a new network has no subnet inside it.
        var isNew = network.After?[InlineSubnets].Gap == StateGap.Unknown && network.Before is null;
        var before = Inline(network.Before);
        var after = isNew && !_finder.IsConfigured(network.Resource, InlineSubnets) ? [] : Inline(network.After);
        foreach (var old in before)
        {
            var name = NameOf(old);
            var index = name.Length == 0 ? -1 : after.FindIndex(candidate => NameOf(candidate) == name);
            network.Subnets.Add(SubnetReader.Inline(network, old, index < 0 ? null : after[index]));
            if (index >= 0)
            {
                after.RemoveAt(index);
            }
        }

        after.ForEach(added => network.Subnets.Add(SubnetReader.Inline(network, null, added)));

        List<StateNode> Inline(StateNode? state) => state is null
            ? []
            : state[InlineSubnets].Filled().FindAll(subnet => NameOf(subnet) is not { Length: > 0 } name || !network.SeparateSubnets.Contains(name));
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

        var local = _finder.Owner(peering, state, NetworkName, isBefore: false);
        var remote = _finder.ById(peering, state, RemoteId);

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
