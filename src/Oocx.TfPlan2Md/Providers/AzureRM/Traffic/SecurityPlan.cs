using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// Reads the network security groups of a plan with their rules, inside them and as resources of their own.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the resources of a plan into security groups (docs/features/171-html-output/).")]
internal sealed class SecurityPlan
{
    /// <summary>The type of a security group.</summary>
    internal const string GroupType = "azurerm_network_security_group";

    /// <summary>The type of a rule.</summary>
    internal const string RuleType = "azurerm_network_security_rule";

    /// <summary>The attribute with the rules inside a group.</summary>
    private const string InlineRules = "security_rule";

    /// <summary>Finds resources by ID and by reference.</summary>
    private readonly OwnerFinder _finder;

    /// <summary>
    /// Initializes a new instance of the <see cref="SecurityPlan"/> class.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    private SecurityPlan(ReportModel model)
    {
        var resources = PlanOwner.Managed(model);
        Groups = PlanOwner.OfType(resources, GroupType).Select(PlanOwner (resource) => new SecurityGroup(resource)).ToList();
        _finder = new OwnerFinder(Groups, resources, model.Configuration);
        foreach (var rule in PlanOwner.OfType(resources, RuleType))
        {
            _finder.Assign(rule, "network_security_group_name", (group, before, after) => ((SecurityGroup)group).Rules.Add(new SecurityRule(rule, State(rule, before, false), State(rule, after, false))));
        }

        var networks = new List<AddressRange>();
        foreach (var network in PlanOwner.OfType(resources, "azurerm_virtual_network"))
        {
            networks.AddRange(AddressRanges.Read(network, before: true)?.Known ?? []);
            networks.AddRange(AddressRanges.Read(network, before: false)?.Known ?? []);
        }

        foreach (var group in Groups.Cast<SecurityGroup>())
        {
            AddInlineRules(group);
            foreach (var rule in group.AllPossibleChildren())
            {
                group.Rules.Add(new SecurityRule(rule, Possible(group.PossibleOldChildren, rule, isBefore: true), Possible(group.PossibleChildren, rule, isBefore: false)));
            }

            group.Complete(networks);
        }
    }

    /// <summary>Gets the security groups.</summary>
    private List<PlanOwner> Groups { get; }

    /// <summary>
    /// Reads the security groups of a plan.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The groups; empty for a plan without one.</returns>
    internal static List<PlanOwner> Read(ReportModel model)
        => PlanOwner.OfType(model.PlanResources, GroupType).Any() ? new SecurityPlan(model).Groups : [];

    /// <summary>
    /// Reads one side of a rule that may belong to a security group.
    /// </summary>
    /// <param name="rules">The rules that may belong to it on this side.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="isBefore">Whether it is the side before the change.</param>
    /// <returns>The state, or <c>null</c> if the rule does not belong to it on this side.</returns>
    private RuleState? Possible(List<ResourceChangeModel> rules, ResourceChangeModel rule, bool isBefore)
        => rules.Contains(rule) ? State(rule, StateNode.Of(rule, isBefore), true) : null;

    /// <summary>
    /// Adds the rules inside a group.
    /// </summary>
    /// <param name="group">The group.</param>
    private void AddInlineRules(SecurityGroup group)
    {
        // Terraform also says "known after apply" when the configuration of a new group has no rule inside it.
        var isNew = group.After?[InlineRules].Gap == StateGap.Unknown && group.Before is null;
        var before = group.Inline(group.Before, InlineRules);
        var after = isNew && !_finder.IsConfigured(group.Resource, InlineRules) ? [] : group.Inline(group.After, InlineRules);
        PlanOwner.Pair(before, after, (old, added) => group.Rules.Add(new SecurityRule(null, State(group.Resource, old, false), State(group.Resource, added, false))));
    }

    /// <summary>
    /// Reads a rule on one side of the change.
    /// </summary>
    /// <param name="resource">The resource with the rule.</param>
    /// <param name="node">The rule, or <c>null</c>.</param>
    /// <param name="mayApply">Whether the plan does not prove that the rule belongs to the group.</param>
    /// <returns>What it says, or <c>null</c>.</returns>
    private RuleState? State(ResourceChangeModel resource, StateNode? node, bool mayApply)
        => node is null ? null : new RuleState(node, mayApply, (rule, attribute) => ApplicationGroups(resource, rule[attribute]));

    /// <summary>
    /// Reads the application security groups of an attribute.
    /// </summary>
    /// <param name="resource">The resource that has the rule.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>One value per application security group.</returns>
    private CompactList<Peer> ApplicationGroups(ResourceChangeModel resource, StateNode attribute)
    {
        var groups = new CompactList<Peer>();
        var nodes = attribute.Filled();
        foreach (var node in nodes)
        {
            if (node.Text is { } id)
            {
                groups.Add(Named(_finder.WithId(id), id));
                continue;
            }

            groups.Add(Peer.Unread(PeerKind.Group, node));

            // One resource is the only source of what is not known, so it is in the list. Others may be there too: the plan
            // does not show known IDs next to an unknown one. The rules inside a group have no order, so nothing connects them
            // with the configuration.
            if (node.Gap == StateGap.Unknown && resource.Type == RuleType && _finder.Sources(resource, attribute.Path) is [{ Type: "azurerm_application_security_group" } source])
            {
                groups.Add(Named(source, source.Address));
            }
        }

        return groups;

        static Peer Named(ResourceChangeModel? source, string id)
            => new(PeerKind.Group, source is null ? id.Split('/')[^1] : PlanOwner.NameIn(source), source?.Address ?? id.ToUpperInvariant());
    }
}
