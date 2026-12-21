namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Describes what an update changes in a recognised condition, per action and dimension (spec C2),
/// so the reviewer does not have to read a text diff of the whole expression.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 4, change list).
/// </summary>
internal static class ConditionChangeList
{
    /// <summary>Dimensions in display order.</summary>
    private static readonly ConstraintDimension[] Dimensions = [ConstraintDimension.Roles, ConstraintDimension.PrincipalTypes, ConstraintDimension.Principals];

    /// <summary>
    /// Builds the change items; empty when both sides mean the same (C4).
    /// </summary>
    /// <param name="before">The recognised condition before the change.</param>
    /// <param name="after">The recognised condition after the change.</param>
    /// <param name="references">The resolved references for value display.</param>
    /// <returns>One escaped markdown item per changed action and dimension, write before delete.</returns>
    internal static IReadOnlyList<ConditionText> Build(DelegationCondition before, DelegationCondition after, ConditionReferences references)
    {
        List<ConditionText> items = [];
        AddAction(items, "Assign roles", before.Write, after.Write, references);
        AddAction(items, "Remove roles", before.Delete, after.Delete, references);
        return items;
    }

    /// <summary>
    /// Adds the items of one action.
    /// </summary>
    /// <param name="items">The items being built.</param>
    /// <param name="action">The action label.</param>
    /// <param name="before">The clause before, or <c>null</c>.</param>
    /// <param name="after">The clause after, or <c>null</c>.</param>
    /// <param name="references">The resolved references.</param>
    private static void AddAction(List<ConditionText> items, string action, DelegationClause? before, DelegationClause? after, ConditionReferences references)
    {
        switch (before, after)
        {
            case (null, null):
                return;
            case (null, _):
                items.Add(ConditionText.Literal($"{action}: now restricted"));
                return;
            case (_, null):
                items.Add(ConditionText.Literal($"{action}: no longer restricted"));
                return;
        }

        foreach (var dimension in Dimensions)
        {
            var oldSet = ConditionCellFormatter.Get(before, dimension);
            var newSet = ConditionCellFormatter.Get(after, dimension);
            if (!Equals(oldSet, newSet))
            {
                items.Add(DescribeDimension(action, dimension, oldSet, newSet, references));
            }
        }
    }

    /// <summary>
    /// Describes a changed dimension: added and removed values when the mode stays the same,
    /// otherwise the old and the new cell.
    /// </summary>
    /// <param name="action">The action label.</param>
    /// <param name="dimension">The dimension.</param>
    /// <param name="oldSet">The set before.</param>
    /// <param name="newSet">The set after.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>The change item.</returns>
    private static ConditionText DescribeDimension(string action, ConstraintDimension dimension, ConstraintSet? oldSet, ConstraintSet? newSet, ConditionReferences references)
    {
        var label = ConditionCellFormatter.Label(dimension);
        if (oldSet is null || newSet is null || oldSet.IsExclusion != newSet.IsExclusion)
        {
            var oldCell = ConditionCellFormatter.FormatCell(oldSet, dimension, references);
            var newCell = ConditionCellFormatter.FormatCell(newSet, dimension, references);
            return $"{action} — allowed {label}: " + oldCell + " → " + newCell;
        }

        var added = newSet.Values.Where(value => !oldSet.Values.Contains(value, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var removed = oldSet.Values.Where(value => !newSet.Values.Contains(value, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        List<ConditionText> halves = [];
        if (added.Count > 0)
        {
            halves.Add("added " + ConditionCellFormatter.FormatValues(added, dimension, references));
        }

        if (removed.Count > 0)
        {
            halves.Add("removed " + ConditionCellFormatter.FormatValues(removed, dimension, references));
        }

        var mode = newSet.IsExclusion ? "excluded" : "allowed";
        return $"{action} — {mode} {label}: " + ConditionText.Join("; ", halves);
    }
}
