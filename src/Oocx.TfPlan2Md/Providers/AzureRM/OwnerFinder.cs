using System.Text.Json;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.Links;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM;

/// <summary>
/// Finds the resource that a child resource belongs to, such as the virtual network of a subnet or the security group of a
/// rule: by its ID, by the reference in the configuration, or by name and resource group. Two owners can have the same
/// name in different resource groups, so a name alone is not enough.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 5 and 6).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the plan with the configuration (docs/features/171-html-output/).")]
internal sealed class OwnerFinder
{
    /// <summary>The attribute with the resource group of an owner and of its children.</summary>
    private const string ResourceGroup = "resource_group_name";

    /// <summary>The parts of an ID that follow the ID of the owner.</summary>
    private static readonly string[] ChildTypes = ["/subnets/", "/virtualNetworkPeerings/", "/securityRules/"];

    /// <summary>The owners.</summary>
    private readonly IReadOnlyList<PlanOwner> _owners;

    /// <summary>The owner of each owning resource.</summary>
    private readonly Dictionary<ResourceChangeModel, PlanOwner> _byResource;

    /// <summary>The owners by their IDs.</summary>
    private readonly Dictionary<string, PlanOwner> _byId = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The resources by the references to them.</summary>
    private readonly PlanResourceIndex _index;

    /// <summary>Follows a reference through modules.</summary>
    private readonly UnknownSources _sources;

    /// <summary>
    /// Initializes a new instance of the <see cref="OwnerFinder"/> class.
    /// </summary>
    /// <param name="owners">The owners of the plan.</param>
    /// <param name="resources">All resources of the plan.</param>
    /// <param name="configuration">The configuration in the plan, or <c>null</c>.</param>
    internal OwnerFinder(IReadOnlyList<PlanOwner> owners, IReadOnlyList<ResourceChangeModel> resources, JsonElement? configuration)
    {
        _owners = owners;
        _byResource = owners.ToDictionary(owner => owner.Resource, ReferenceEqualityComparer.Instance as IEqualityComparer<ResourceChangeModel>);
        _index = new PlanResourceIndex(resources);
        _sources = new UnknownSources(resources, configuration);
        foreach (var owner in owners)
        {
            foreach (var id in new[] { owner.Before?["id"].Text, owner.After?["id"].Text }.OfType<string>().Where(id => id.Length > 0))
            {
                _byId.TryAdd(id, owner);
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
    /// Finds a resource by its ID.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <returns>The resource, or <c>null</c>.</returns>
    internal ResourceChangeModel? WithId(string id) => _index.ById(id);

    /// <summary>
    /// Finds the resources that will give a value that is known only after apply.
    /// </summary>
    /// <param name="resource">The resource with the value.</param>
    /// <param name="path">The path of the attribute.</param>
    /// <returns>The resources; empty when the plan does not prove all of them.</returns>
    internal IReadOnlyList<ResourceChangeModel> Sources(ResourceChangeModel resource, string path) => _sources.Of(resource, path);

    /// <summary>
    /// Adds a child resource to its owner. A child that moves to another owner is in both.
    /// </summary>
    /// <param name="child">The child resource.</param>
    /// <param name="attribute">The attribute with the name of the owner.</param>
    /// <param name="add">Gets the owner and the states of the child on the sides on which it belongs to that owner.</param>
    internal void Assign(ResourceChangeModel child, string attribute, Action<PlanOwner, StateNode?, StateNode?> add)
    {
        var before = StateNode.Of(child, before: true);
        var after = StateNode.Of(child, before: false);
        var old = before is null ? null : Owner(child, before, attribute, isBefore: true);
        var current = after is null ? null : Owner(child, after, attribute, isBefore: false);
        if (child.Action == TerraformActions.NoOp && old is null && current?.Before is not null)
        {
            // Only the side after the change has a reference. A child that does not change stays where it is.
            old = current;
        }

        Add(old, before, ReferenceEquals(old, current) ? after : null);
        Add(ReferenceEquals(old, current) ? null : current, null, after);
        if (before is not null && old is null)
        {
            PossibleOwners(before, attribute, isBefore: true).ForEach(owner => owner.PossibleOldChildren.Add(child));
        }

        if (after is not null && current is null)
        {
            PossibleOwners(after, attribute, isBefore: false).ForEach(owner => owner.PossibleChildren.Add(child));
        }

        void Add(PlanOwner? owner, StateNode? removed, StateNode? added)
        {
            if (owner is not null)
            {
                add(owner, removed, added);
                owner.SeparateChildren.Add(PlanOwner.NameOf(removed));
                owner.SeparateChildren.Add(PlanOwner.NameOf(added));
            }
        }
    }

    /// <summary>
    /// Finds the owner of a child resource on one side of the change.
    /// </summary>
    /// <param name="child">The child resource.</param>
    /// <param name="state">Its state on that side.</param>
    /// <param name="attribute">The attribute with the name of the owner.</param>
    /// <param name="isBefore">Whether it is the side before the change.</param>
    /// <returns>The owner, or <c>null</c> if the plan does not prove one.</returns>
    internal PlanOwner? Owner(ResourceChangeModel child, StateNode state, string attribute, bool isBefore)
    {
        var ownerId = state["id"].Text is { } id ? IdOfOwner(id) : null;
        if (ownerId is not null && _byId.TryGetValue(ownerId, out var owner))
        {
            return owner;
        }

        // Another ID than all known ones: only a owner without a known ID can be the right one.
        var candidates = ownerId is null ? _owners : _owners.Where(owner => !_byId.ContainsValue(owner)).ToList();
        var referenced = isBefore ? null : Referenced(child, attribute);
        if (referenced is not null && candidates.Contains(referenced) && Matches(referenced, state, attribute, isBefore) != false)
        {
            return referenced;
        }

        var named = candidates.Where(owner => Matches(owner, state, attribute, isBefore) == true).ToList();
        return named.Count == 1 ? named[0] : null;
    }

    /// <summary>
    /// Returns the owners that a child resource may belong to, because the plan does not say its owner or resource group.
    /// </summary>
    /// <param name="state">The state of the child on one side of the change.</param>
    /// <param name="attribute">The attribute with the name of the owner.</param>
    /// <param name="isBefore">Whether it is the side before the change.</param>
    /// <returns>The owners that nothing rules out.</returns>
    private List<PlanOwner> PossibleOwners(StateNode state, string attribute, bool isBefore)
    {
        // A child with an ID exists, so its owner does too. It is none of those with a known ID, or that would have proved it.
        var hasId = state["id"].Text is { Length: > 0 };
        return _owners.Where(owner => Matches(owner, state, attribute, isBefore) != false && (!hasId || (owner.Before is not null && !_byId.ContainsValue(owner)))).ToList();
    }

    /// <summary>
    /// Finds the owner that an attribute names with its ID.
    /// </summary>
    /// <param name="source">The resource.</param>
    /// <param name="state">Its state after the change.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The owner, or <c>null</c>.</returns>
    internal PlanOwner? ById(ResourceChangeModel source, StateNode state, string attribute)
        => state[attribute] switch
        {
            { Text: { } id } => _byId.GetValueOrDefault(id),
            { Gap: StateGap.Unknown } => Referenced(source, attribute),
            _ => null,
        };

    /// <summary>
    /// Returns the part of an ID that names the owner.
    /// </summary>
    /// <param name="id">The ID of a child resource.</param>
    /// <returns>The ID of the owner, or <c>null</c>.</returns>
    private static string? IdOfOwner(string id)
    {
        foreach (var type in ChildTypes)
        {
            if (id.LastIndexOf(type, StringComparison.OrdinalIgnoreCase) is > 0 and var end)
            {
                return id[..end];
            }
        }

        return null;
    }

    /// <summary>
    /// Compares the name and the resource group of a owner with what a child resource says.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="child">The state of the child resource.</param>
    /// <param name="attribute">The attribute with the name of the owner.</param>
    /// <param name="isBefore">Whether it is the side before the change.</param>
    /// <returns><c>true</c> if both match, <c>false</c> if one differs, <c>null</c> if that cannot be told.</returns>
    private static bool? Matches(PlanOwner owner, StateNode child, string attribute, bool isBefore)
    {
        if ((isBefore ? owner.Before : owner.After) is not { } state)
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
    /// Finds the owner that the configuration refers to.
    /// </summary>
    /// <param name="source">The resource with the reference.</param>
    /// <param name="attribute">The attribute with the reference.</param>
    /// <returns>The owner, or <c>null</c> if there is none or more than one.</returns>
    private PlanOwner? Referenced(ResourceChangeModel source, string attribute)
    {
        var target = Reference(source, attribute);
        return target is null ? null : _byResource.GetValueOrDefault(target);
    }

    /// <summary>
    /// Finds the only resource that the configuration of an attribute refers to, also through local values and modules.
    /// </summary>
    /// <param name="source">The resource with the attribute.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The resource, or <c>null</c>.</returns>
    internal ResourceChangeModel? Reference(ResourceChangeModel source, string attribute)
        => _index.ByConfiguration(source, attribute) ?? (_sources.Of(source, attribute) is [var only] ? only : null);
}
