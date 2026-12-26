namespace Oocx.TfPlan2Md.Reporting.SameChanges;

/// <summary>
/// Resources of one type that change in the same way.
/// </summary>
/// <param name="Type">The resource type.</param>
/// <param name="Common">The changes that every resource of the group has.</param>
/// <param name="Equal">The resources with exactly these changes, in report order.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </remarks>
internal sealed record SameChangeGroup(string Type, IReadOnlyList<ComparedChange> Common, IReadOnlyList<ResourceChangeModel> Equal)
{
    /// <summary>Gets the resources that have all changes of the group and more, in report order.</summary>
    internal List<DifferentResource> Different { get; } = [];

    /// <summary>Gets the groups that have all changes of this group and more.</summary>
    internal List<LargerChangeGroup> Larger { get; } = [];

    /// <summary>Gets the number of resources that have all changes of the group and more.</summary>
    internal int DifferentCount => Different.Count + Larger.Sum(larger => larger.Group.Equal.Count);

    /// <summary>
    /// Returns every resource that has the changes of the group.
    /// </summary>
    /// <returns>The equal ones, then the others.</returns>
    internal IEnumerable<ResourceChangeModel> Resources()
        => Equal.Concat(Different.Select(different => different.Resource)).Concat(Larger.SelectMany(larger => larger.Group.Equal));
}

/// <summary>
/// A group whose resources have all changes of another group and more.
/// </summary>
/// <param name="Group">The group with more changes.</param>
/// <param name="Extra">The changes that the other group does not have.</param>
internal sealed record LargerChangeGroup(SameChangeGroup Group, IReadOnlyList<ComparedChange> Extra);

/// <summary>
/// A resource that has all changes of a group and more.
/// </summary>
/// <param name="Resource">The resource.</param>
/// <param name="Extra">The changes that the group does not have.</param>
internal sealed record DifferentResource(ResourceChangeModel Resource, IReadOnlyList<ComparedChange> Extra);
