using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// Reads a subnet from its own resource or from the list inside its network.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
internal static class SubnetReader
{
    /// <summary>The attribute with the ranges. Before version 4 of the provider, a subnet inside a network has <see cref="Prefix"/>.</summary>
    private const string Prefixes = "address_prefixes";

    /// <summary>The attribute with the only range.</summary>
    private const string Prefix = "address_prefix";

    /// <summary>
    /// Reads a subnet with a resource of its own.
    /// </summary>
    /// <param name="resource">The resource.</param>
    /// <param name="before">The state before the change, or <c>null</c> if it is not in the network then.</param>
    /// <param name="after">The state after the change, or <c>null</c> if it is not in the network then.</param>
    /// <returns>The subnet.</returns>
    internal static Subnet Separate(ResourceChangeModel resource, StateNode? before, StateNode? after)
        => Create(resource, resource.Action, before, after);

    /// <summary>
    /// Reads a subnet inside a network.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <param name="before">The subnet before the change, or <c>null</c>.</param>
    /// <param name="after">The subnet after the change, or <c>null</c>.</param>
    /// <returns>The subnet.</returns>
    internal static Subnet Inline(VirtualNetwork network, StateNode? before, StateNode? after)
    {
        var action = network.Resource.Action;
        if (action is not (TerraformActions.Replace or TerraformActions.ReplaceKeep))
        {
            action = StateNode.LookTheSame(before, after) ? TerraformActions.NoOp : TerraformActions.Update;
        }

        // Without its name, nothing says which subnet on the other side it is.
        var isUnclear = (after ?? before)!["name"].Text is null && network.Before is not null && network.After is not null;
        return Create(resource: null, action, before, after, isUnclear);
    }

    /// <summary>
    /// Creates a subnet.
    /// </summary>
    /// <param name="resource">Its own resource, or <c>null</c>.</param>
    /// <param name="action">What happens to it when it exists on both sides.</param>
    /// <param name="before">The state before the change, or <c>null</c>.</param>
    /// <param name="after">The state after the change, or <c>null</c>.</param>
    /// <param name="isUnclear">Whether the plan does not say what happens to it.</param>
    /// <returns>The subnet.</returns>
    private static Subnet Create(ResourceChangeModel? resource, string action, StateNode? before, StateNode? after, bool isUnclear = false)
    {
        var name = (after ?? before)!["name"];
        if (before is null || after is null)
        {
            action = before is null ? TerraformActions.Create : TerraformActions.Delete;
        }

        var sameRanges = before is not null && after is not null && StateNode.LookTheSame(before[Prefixes], after[Prefixes]) && StateNode.LookTheSame(before[Prefix], after[Prefix]);
        return new Subnet(name, resource, Ranges(before), Ranges(after), isUnclear ? TerraformActions.Unknown : action, sameRanges);
    }

    /// <summary>
    /// Reads the ranges of a subnet.
    /// </summary>
    /// <param name="subnet">The state of the subnet, or <c>null</c>.</param>
    /// <returns>The ranges, or <c>null</c>.</returns>
    private static AddressRanges? Ranges(StateNode? subnet)
    {
        if (subnet is null)
        {
            return null;
        }

        return AddressRanges.Read(subnet[Prefixes] is { IsEmpty: false } list ? list : subnet[Prefix]);
    }
}
