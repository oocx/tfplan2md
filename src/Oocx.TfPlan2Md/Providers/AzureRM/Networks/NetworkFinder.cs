using System.Text.Json;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.Links;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// Finds the virtual network that a subnet or a peering belongs to: by its ID, by the reference in the configuration, or
/// by name and resource group. Two networks can have the same name in different resource groups, so a name alone is not
/// enough.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the plan with the configuration (docs/features/171-html-output/).")]
internal sealed class NetworkFinder
{
    /// <summary>The attribute with the resource group of a network, a subnet and a peering.</summary>
    private const string ResourceGroup = "resource_group_name";

    /// <summary>The networks.</summary>
    private readonly IReadOnlyList<VirtualNetwork> _networks;

    /// <summary>The network of each network resource.</summary>
    private readonly Dictionary<ResourceChangeModel, VirtualNetwork> _byResource;

    /// <summary>The networks by their IDs.</summary>
    private readonly Dictionary<string, VirtualNetwork> _byId = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The resources by the references to them.</summary>
    private readonly PlanResourceIndex _index;

    /// <summary>Follows a reference through modules.</summary>
    private readonly UnknownSources _sources;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetworkFinder"/> class.
    /// </summary>
    /// <param name="networks">The networks of the plan.</param>
    /// <param name="resources">All resources of the plan.</param>
    /// <param name="configuration">The configuration in the plan, or <c>null</c>.</param>
    internal NetworkFinder(IReadOnlyList<VirtualNetwork> networks, IReadOnlyList<ResourceChangeModel> resources, JsonElement? configuration)
    {
        _networks = networks;
        _byResource = networks.ToDictionary(network => network.Resource, ReferenceEqualityComparer.Instance as IEqualityComparer<ResourceChangeModel>);
        _index = new PlanResourceIndex(resources);
        _sources = new UnknownSources(resources, configuration);
        foreach (var network in networks)
        {
            foreach (var id in new[] { network.Before?["id"].Text, network.After?["id"].Text }.OfType<string>().Where(id => id.Length > 0))
            {
                _byId.TryAdd(id, network);
            }
        }
    }

    /// <summary>
    /// Tells whether the configuration of a resource has an attribute or a block.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <param name="attribute">The name.</param>
    /// <returns><c>true</c> if it does, or if the plan has no configuration.</returns>
    internal bool IsConfigured(ResourceChangeModel resource, string attribute) => _sources.IsConfigured(resource, attribute);

    /// <summary>
    /// Finds the network of a subnet or a peering on one side of the change.
    /// </summary>
    /// <param name="child">The subnet or the peering.</param>
    /// <param name="state">Its state on that side.</param>
    /// <param name="attribute">The attribute with the name of the network.</param>
    /// <param name="isBefore">Whether it is the side before the change.</param>
    /// <returns>The network, or <c>null</c> if the plan does not prove one.</returns>
    internal VirtualNetwork? Owner(ResourceChangeModel child, StateNode state, string attribute, bool isBefore)
    {
        var networkId = state["id"].Text is { } id ? IdOfNetwork(id) : null;
        if (networkId is not null && _byId.TryGetValue(networkId, out var owner))
        {
            return owner;
        }

        // Another ID than all known ones: only a network without a known ID can be the right one.
        var candidates = networkId is null ? _networks : _networks.Where(network => !_byId.ContainsValue(network)).ToList();
        var referenced = isBefore ? null : Referenced(child, attribute);
        if (referenced is not null && candidates.Contains(referenced) && Matches(referenced, state, attribute, isBefore) != false)
        {
            return referenced;
        }

        var named = candidates.Where(network => Matches(network, state, attribute, isBefore) == true).ToList();
        return named.Count == 1 ? named[0] : null;
    }

    /// <summary>
    /// Returns the networks that a subnet may belong to, because the plan does not say its network or resource group.
    /// </summary>
    /// <param name="state">The state of the subnet after the change.</param>
    /// <param name="attribute">The attribute with the name of the network.</param>
    /// <returns>The networks that nothing rules out.</returns>
    internal IEnumerable<VirtualNetwork> PossibleOwners(StateNode state, string attribute)
        => state["id"].Text is { Length: > 0 } ? [] : _networks.Where(network => Matches(network, state, attribute, isBefore: false) != false);

    /// <summary>
    /// Finds the network that an attribute names with its ID.
    /// </summary>
    /// <param name="source">The resource.</param>
    /// <param name="state">Its state after the change.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The network, or <c>null</c>.</returns>
    internal VirtualNetwork? ById(ResourceChangeModel source, StateNode state, string attribute)
        => state[attribute] switch
        {
            { Text: { } id } => _byId.GetValueOrDefault(id),
            { Gap: StateGap.Unknown } => Referenced(source, attribute),
            _ => null,
        };

    /// <summary>
    /// Returns the part of an ID that names the network.
    /// </summary>
    /// <param name="id">The ID of a subnet or a peering.</param>
    /// <returns>The ID of the network, or <c>null</c>.</returns>
    private static string? IdOfNetwork(string id)
    {
        var end = Math.Max(id.LastIndexOf("/subnets/", StringComparison.OrdinalIgnoreCase), id.LastIndexOf("/virtualNetworkPeerings/", StringComparison.OrdinalIgnoreCase));
        return end > 0 ? id[..end] : null;
    }

    /// <summary>
    /// Compares the name and the resource group of a network with what a subnet or a peering says.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <param name="child">The state of the subnet or the peering.</param>
    /// <param name="attribute">The attribute with the name of the network.</param>
    /// <param name="isBefore">Whether it is the side before the change.</param>
    /// <returns><c>true</c> if both match, <c>false</c> if one differs, <c>null</c> if that cannot be told.</returns>
    private static bool? Matches(VirtualNetwork network, StateNode child, string attribute, bool isBefore)
    {
        if ((isBefore ? network.Before : network.After) is not { } state)
        {
            return false;
        }

        var name = SameText(state["name"], child[attribute]);
        var group = SameText(state[ResourceGroup], child[ResourceGroup]);
        if (name == false || group == false)
        {
            return false;
        }

        return name == true && group == true ? true : null;
    }

    /// <summary>
    /// Compares two names, which Azure treats without regard to upper and lower case.
    /// </summary>
    /// <param name="left">One name.</param>
    /// <param name="right">The other name.</param>
    /// <returns>Whether they are equal, or <c>null</c> if one of them cannot be read.</returns>
    private static bool? SameText(StateNode left, StateNode right)
        => left.Text is { } text && right.Text is { } other ? string.Equals(text, other, StringComparison.OrdinalIgnoreCase) : null;

    /// <summary>
    /// Finds the network that the configuration refers to.
    /// </summary>
    /// <param name="source">The resource with the reference.</param>
    /// <param name="attribute">The attribute with the reference.</param>
    /// <returns>The network, or <c>null</c> if there is none or more than one.</returns>
    private VirtualNetwork? Referenced(ResourceChangeModel source, string attribute)
    {
        var target = _index.ByConfiguration(source, attribute) ?? (_sources.Of(source, attribute) is [var only] ? only : null);
        return target is null ? null : _byResource.GetValueOrDefault(target);
    }
}
