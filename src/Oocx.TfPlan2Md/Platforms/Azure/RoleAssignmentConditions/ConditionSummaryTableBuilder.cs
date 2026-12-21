namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Builds the summary table rows (D4, D5) and the Referenced IDs rows (P4) as escaped markdown.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 4).
/// </summary>
internal static class ConditionSummaryTableBuilder
{
    /// <summary>Cell text of an action without a clause.</summary>
    internal const string NotRestricted = "not restricted by this condition";

    /// <summary>Resolution text of a GUID that could not be resolved.</summary>
    internal const string NotResolved = "not resolved";

    /// <summary>
    /// Builds the table for one recognised side.
    /// </summary>
    /// <param name="condition">The recognised condition.</param>
    /// <param name="label">The label above the table, or <c>null</c>.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>The table.</returns>
    internal static ConditionSummaryTable Build(DelegationCondition condition, string? label, ConditionReferences references) => new(
        label,
        [
            Row("Assign roles (" + ConditionText.Code("roleAssignments/write") + ")", condition.Write, references),
            Row("Remove roles (" + ConditionText.Code("roleAssignments/delete") + ")", condition.Delete, references),
            new ConditionSummaryRow(ConditionText.Literal("Any other action"), ConditionText.Literal(NotRestricted), ConditionText.Empty, ConditionText.Empty),
        ]);

    /// <summary>
    /// Builds the Referenced IDs rows.
    /// </summary>
    /// <param name="references">The resolved references.</param>
    /// <returns>One row per GUID, in order of first appearance.</returns>
    internal static IReadOnlyList<ConditionReferenceRow> ReferenceRows(ConditionReferences references)
        => references.All
            .Select(reference => new ConditionReferenceRow(
                reference.Id,
                reference.DisplayName is null ? ConditionText.Literal(NotResolved) : ConditionText.Text(reference.DisplayName)))
            .ToList();

    /// <summary>
    /// Builds the row of one action.
    /// </summary>
    /// <param name="action">The action cell.</param>
    /// <param name="clause">The clause, or <c>null</c> when the action is not restricted.</param>
    /// <param name="references">The resolved references.</param>
    /// <returns>The row.</returns>
    private static ConditionSummaryRow Row(ConditionText action, DelegationClause? clause, ConditionReferences references)
        => clause is null
            ? new ConditionSummaryRow(action, ConditionText.Literal(NotRestricted), ConditionText.Empty, ConditionText.Empty)
            : new ConditionSummaryRow(
                action,
                ConditionCellFormatter.FormatCell(clause.Roles, ConstraintDimension.Roles, references),
                ConditionCellFormatter.FormatCell(clause.PrincipalTypes, ConstraintDimension.PrincipalTypes, references),
                ConditionCellFormatter.FormatCell(clause.Principals, ConstraintDimension.Principals, references));
}
