namespace Oocx.TfPlan2Md.Reporting.SameChanges;

/// <summary>
/// Finds the resources of one type that change in the same way, and the ones that also change something else.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </remarks>
internal static class SameChangeGroups
{
    /// <summary>The smallest number of equal resources that form a group.</summary>
    internal const int MinResources = 5;

    /// <summary>
    /// Finds the groups.
    /// </summary>
    /// <param name="resources">The resources of the report, in its order.</param>
    /// <returns>The groups, the largest first.</returns>
    internal static IReadOnlyList<SameChangeGroup> Find(IEnumerable<ResourceChangeModel> resources)
        => [.. resources
            .Where(resource => resource.Action == TerraformActions.Update)
            .GroupBy(resource => resource.Type, StringComparer.Ordinal)
            .Where(type => type.Count() >= MinResources)
            .SelectMany(type => OfType(type.Key, [.. type.Select(resource => new Candidate(resource, ComparedChanges.Of(resource)))]))
            .OrderByDescending(group => group.Equal.Count + group.Different.Count)];

    /// <summary>
    /// Finds the groups of one resource type.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="candidates">The changed resources of this type.</param>
    /// <returns>The groups.</returns>
    private static List<SameChangeGroup> OfType(string type, List<Candidate> candidates)
    {
        var groups = candidates
            .Where(candidate => candidate.Signature is not null)
            .GroupBy(candidate => candidate.Signature, StringComparer.Ordinal)
            .Where(equal => equal.Count() >= MinResources)
            .Select(equal => (First: equal.First(), Group: new SameChangeGroup(type, Listed(equal.First().Changes), [.. equal.Select(candidate => candidate.Resource)])))
            .OrderByDescending(entry => entry.First.Keys.Count)
            .ThenByDescending(entry => entry.Group.Equal.Count)
            .ToList();
        var grouped = groups.SelectMany(entry => entry.Group.Equal).ToHashSet<ResourceChangeModel>(ReferenceEqualityComparer.Instance);

        // A resource that has more than one group's changes belongs to the one it shares most with, so its card names one.
        foreach (var candidate in candidates.Where(candidate => !grouped.Contains(candidate.Resource)))
        {
            var (first, group) = groups.Find(entry => entry.First.Keys.IsSubsetOf(candidate.Keys));
            group?.Different.Add(new DifferentResource(
                candidate.Resource,
                Listed([.. candidate.Changes.Where(change => change.Key is null || !first.Keys.Contains(change.Key))])));
        }

        return [.. groups.Select(entry => entry.Group)];
    }

    /// <summary>
    /// Leaves out the details that belong to a listed change.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <returns>The changes to list; the details only if there is nothing else.</returns>
    private static List<ComparedChange> Listed(List<ComparedChange> changes)
        => changes.Exists(change => !change.IsDetail) ? changes.FindAll(change => !change.IsDetail) : changes;

    /// <summary>
    /// A resource with its changes.
    /// </summary>
    /// <param name="Resource">The resource.</param>
    /// <param name="Changes">Its changes.</param>
    private sealed record Candidate(ResourceChangeModel Resource, List<ComparedChange> Changes)
    {
        /// <summary>Gets the keys of the changes that can be compared.</summary>
        internal HashSet<string> Keys { get; } = Changes.Select(change => change.Key).OfType<string>().ToHashSet(StringComparer.Ordinal);

        /// <summary>Gets the text that equal resources share, or <c>null</c> if one of the changes cannot be compared.</summary>
        internal string? Signature { get; } = Changes.Count == 0 || Changes.Exists(change => change.Key is null)
            ? null
            : string.Join("\u0001", Changes.Select(change => change.Key).Order(StringComparer.Ordinal));
    }
}
