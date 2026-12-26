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
}

/// <summary>
/// A resource that has all changes of a group and more.
/// </summary>
/// <param name="Resource">The resource.</param>
/// <param name="Extra">The changes that the group does not have.</param>
internal sealed record DifferentResource(ResourceChangeModel Resource, IReadOnlyList<ComparedChange> Extra);
