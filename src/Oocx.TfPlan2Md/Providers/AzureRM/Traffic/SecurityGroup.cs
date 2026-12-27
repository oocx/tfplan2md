using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// A network security group with its rules.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="resource">The security group.</param>
internal sealed class SecurityGroup(ResourceChangeModel resource) : PlanOwner(resource)
{
    /// <summary>Gets the rules, those with a resource of their own first.</summary>
    internal CompactList<SecurityRule> Rules { get; } = [];

    /// <summary>Gets the inbound traffic.</summary>
    internal TrafficDirection Inbound { get; private set; } = null!;

    /// <summary>Gets the outbound traffic.</summary>
    internal TrafficDirection Outbound { get; private set; } = null!;

    /// <summary>
    /// Works out the traffic from the rules.
    /// </summary>
    /// <param name="networks">The address ranges of the virtual networks in the plan.</param>
    internal void Complete(List<AddressRange> networks)
    {
        Inbound = new TrafficDirection(this, true, networks);
        Outbound = new TrafficDirection(this, false, networks);
    }
}

/// <summary>
/// A rule of a security group on both sides of the change.
/// </summary>
/// <param name="resource">The resource of the rule, or <c>null</c> for a rule inside the group.</param>
/// <param name="before">The rule before the change, or <c>null</c>.</param>
/// <param name="after">The rule after the change, or <c>null</c>.</param>
internal sealed class SecurityRule(ResourceChangeModel? resource, RuleState? before, RuleState? after)
{
    /// <summary>The attributes that say what a rule does. A rule inside a group and one with its own resource both have them.</summary>
    private static readonly string[] Attributes =
    [
        "name", "description", "priority", "direction", "access", "protocol",
        "source_port_range", "source_port_ranges", "destination_port_range", "destination_port_ranges",
        "source_address_prefix", "source_address_prefixes", "destination_address_prefix", "destination_address_prefixes",
        "source_application_security_group_ids", "destination_application_security_group_ids",
    ];

    /// <summary>Gets the resource of the rule, or <c>null</c> for a rule inside the group.</summary>
    internal ResourceChangeModel? Resource { get; } = resource;

    /// <summary>Gets the rule before the change, or <c>null</c>.</summary>
    internal RuleState? Before { get; } = before;

    /// <summary>Gets the rule after the change, or <c>null</c>.</summary>
    internal RuleState? After { get; } = after;

    /// <summary>Gets a value indicating whether the plan adds, changes or removes the rule.</summary>
    internal bool IsChanged { get; } = before?.Node is not { } old || after?.Node is not { } current
        || !Array.TrueForAll(Attributes, attribute => StateNode.LookTheSame(old[attribute], current[attribute]));
}
