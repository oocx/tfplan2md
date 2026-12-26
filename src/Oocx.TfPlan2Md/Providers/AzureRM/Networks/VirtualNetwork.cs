using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// A virtual network of a plan with its subnets and the networks it is peered with.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
/// <param name="resource">The resource.</param>
/// <param name="before">The state before the change, or <c>null</c> for a new network.</param>
/// <param name="after">The state after the change, or <c>null</c> for a destroyed network.</param>
internal sealed class VirtualNetwork(ResourceChangeModel resource, StateNode? before, StateNode? after)
{
    /// <summary>The attribute with the ranges.</summary>
    internal const string AddressSpace = "address_space";

    /// <summary>Gets the resource.</summary>
    internal ResourceChangeModel Resource { get; } = resource;

    /// <summary>Gets the state before the change, or <c>null</c> for a new network.</summary>
    internal StateNode? Before { get; } = before;

    /// <summary>Gets the state after the change, or <c>null</c> for a destroyed network.</summary>
    internal StateNode? After { get; } = after;

    /// <summary>Gets the address space before the change.</summary>
    internal AddressRanges? SpaceBefore { get; } = before is null ? null : AddressRanges.Read(before[AddressSpace]);

    /// <summary>Gets the address space after the change.</summary>
    internal AddressRanges? SpaceAfter { get; } = after is null ? null : AddressRanges.Read(after[AddressSpace]);

    /// <summary>Gets the subnets.</summary>
    internal List<Subnet> Subnets { get; } = [];

    /// <summary>Gets the names, in upper case, of the subnets with a resource of their own.</summary>
    internal HashSet<string> SeparateSubnets { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the subnet resources of which the plan does not prove the network.</summary>
    internal List<ResourceChangeModel> PossibleSubnets { get; } = [];

    /// <summary>Gets the networks this one is peered with after the change.</summary>
    internal List<PeeredNetwork> Peers { get; } = [];

    /// <summary>Gets the name; the address in the plan if it cannot be read.</summary>
    internal string Name => (After ?? Before)?["name"].Text ?? Resource.Address;

    /// <summary>Gets a value indicating whether the plan changes the ranges of the network, as far as they can be read.</summary>
    internal bool ChangesSpace => Resource.Action is not (TerraformActions.NoOp or TerraformActions.Forget)
        && (Before is null || After is null || Resource.Action is TerraformActions.Replace or TerraformActions.ReplaceKeep || !StateNode.LookTheSame(Before[AddressSpace], After[AddressSpace]));

    /// <summary>
    /// Gets a value indicating whether the map says more than the attributes: the plan changes the address space or a
    /// subnet, and at least one range can be read.
    /// </summary>
    internal bool HasMap => (ChangesSpace || Subnets.Exists(subnet => subnet.Action is not (TerraformActions.NoOp or TerraformActions.Unknown)))
        && (SpaceBefore?.Known.Count > 0 || SpaceAfter?.Known.Count > 0);
}

/// <summary>
/// A subnet, from its own resource or from the list inside the network.
/// </summary>
/// <param name="name">The name.</param>
/// <param name="resource">The subnet's own resource, or <c>null</c> for one inside the network.</param>
/// <param name="before">The ranges before the change, or <c>null</c> if it does not exist then.</param>
/// <param name="after">The ranges after the change, or <c>null</c> if it does not exist then.</param>
/// <param name="action">What the plan does with it.</param>
/// <param name="sameRanges">Whether the ranges stay the same, as far as they can be read.</param>
internal sealed class Subnet(StateNode name, ResourceChangeModel? resource, AddressRanges? before, AddressRanges? after, string action, bool sameRanges)
{
    /// <summary>Gets the name.</summary>
    internal StateNode Name { get; } = name;

    /// <summary>Gets the subnet's own resource, or <c>null</c> for one inside the network.</summary>
    internal ResourceChangeModel? Resource { get; } = resource;

    /// <summary>Gets the ranges before the change, or <c>null</c> if it does not exist then.</summary>
    internal AddressRanges? Before { get; } = before;

    /// <summary>Gets the ranges after the change, or <c>null</c> if it does not exist then.</summary>
    internal AddressRanges? After { get; } = after;

    /// <summary>Gets what the plan does with it.</summary>
    internal string Action { get; } = action;

    /// <summary>Gets a value indicating whether the ranges stay the same, as far as they can be read.</summary>
    internal bool SameRanges { get; } = sameRanges;

    /// <summary>Gets the kind of change of the ranges, which selects the colour of the bar.</summary>
    internal string Kind => Action switch
    {
        TerraformActions.Update when !SameRanges => TerraformActions.Update,
        TerraformActions.Create or TerraformActions.Delete => Action,
        TerraformActions.Replace or TerraformActions.ReplaceKeep => TerraformActions.Replace,
        _ => TerraformActions.NoOp,
    };
}

/// <summary>
/// A network at the other end of a peering.
/// </summary>
/// <param name="name">The name, or the best that the plan has.</param>
/// <param name="network">The network, or <c>null</c> if it is not in the plan.</param>
/// <param name="peering">The peering.</param>
/// <param name="notCompared">Why the address spaces may overlap, as the end of a sentence; <c>null</c> if whole networks are peered.</param>
internal sealed class PeeredNetwork(string name, VirtualNetwork? network, ResourceChangeModel peering, string? notCompared)
{
    /// <summary>Gets the name, or the best that the plan has.</summary>
    internal string Name { get; } = name;

    /// <summary>Gets the network, or <c>null</c> if it is not in the plan.</summary>
    internal VirtualNetwork? Network { get; } = network;

    /// <summary>Gets the peering.</summary>
    internal ResourceChangeModel Peering { get; } = peering;

    /// <summary>Gets why the address spaces may overlap, as the end of a sentence; <c>null</c> if whole networks are peered.</summary>
    internal string? NotCompared { get; } = notCompared;

    /// <summary>
    /// Returns the ranges that both networks have after the change.
    /// </summary>
    /// <param name="network">The network at this end.</param>
    /// <returns>The shared ranges; empty when they cannot be compared.</returns>
    internal List<AddressRange> Clash(VirtualNetwork network)
        => NotCompared is not null || Network?.SpaceAfter is not { } other || network.SpaceAfter is not { } space ? [] : space.Shared(other);
}

/// <summary>
/// Two subnets with addresses in common.
/// </summary>
/// <param name="first">One subnet.</param>
/// <param name="second">The other subnet.</param>
/// <param name="shared">The addresses that both have.</param>
internal sealed class SubnetClash(Subnet first, Subnet second, AddressRange shared)
{
    /// <summary>Gets one subnet.</summary>
    internal Subnet First { get; } = first;

    /// <summary>Gets the other subnet.</summary>
    internal Subnet Second { get; } = second;

    /// <summary>Gets the addresses that both have.</summary>
    internal AddressRange Shared { get; } = shared;
}
