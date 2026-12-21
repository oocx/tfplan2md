using Oocx.TfPlan2Md.MarkdownGeneration;

namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Severity of a condition warning. These are tfplan2md checks, not SARIF findings (spec W4).
/// </summary>
internal enum ConditionWarningSeverity
{
    /// <summary>High severity.</summary>
    High,

    /// <summary>Medium severity.</summary>
    Medium,

    /// <summary>Low severity.</summary>
    Low,
}

/// <summary>
/// One warning shown in the condition section.
/// </summary>
/// <param name="Severity">The severity.</param>
/// <param name="Text">The warning text as escaped markdown.</param>
internal sealed record ConditionWarning(ConditionWarningSeverity Severity, ConditionText Text);

/// <summary>
/// Raises the condition warnings of spec W2, W3 and W5, in the order of design section 4:
/// severity first, then W5, W2a, W2b, W2d, W2c.
/// Related feature: docs/features/159-abac-condition-display/design.md (section 4).
/// </summary>
internal static class ConditionWarnings
{
    /// <summary>Gets the action label of the write clause.</summary>
    internal static ConditionText AssignRoles { get; } = ConditionText.Code("Assign roles");

    /// <summary>Gets the action label of the delete clause.</summary>
    internal static ConditionText RemoveRoles { get; } = ConditionText.Code("Remove roles");

    /// <summary>Dimensions in the order W2c lists them.</summary>
    private static readonly ConstraintDimension[] Dimensions = [ConstraintDimension.Roles, ConstraintDimension.PrincipalTypes, ConstraintDimension.Principals];

    /// <summary>
    /// Gets the W5 warning for an update that removes or empties the condition.
    /// </summary>
    internal static ConditionWarning ConditionRemoved { get; } = new(
        ConditionWarningSeverity.High,
        ConditionText.Literal("The condition is removed. After this change, the role assignment is not constrained by a condition."));

    /// <summary>
    /// Raises the delegation warnings W2a–W2d for a recognised condition.
    /// </summary>
    /// <param name="condition">The recognised condition.</param>
    /// <param name="references">The resolved references for value display.</param>
    /// <returns>The warnings in display order.</returns>
    internal static IReadOnlyList<ConditionWarning> ForDelegation(DelegationCondition condition, ConditionReferences references)
    {
        List<ConditionWarning> warnings = [];
        if (condition.Write is null)
        {
            warnings.Add(new(ConditionWarningSeverity.High, AssignRoles + " is not restricted by this condition. Any role may be assigned to any principal."));
        }
        else
        {
            warnings.AddRange(PrivilegedRoles(condition.Write.Roles).Select(role => new ConditionWarning(
                ConditionWarningSeverity.High,
                AssignRoles + $" allows the privileged role 🛡️{MarkdownHelpers.NonBreakingSpace}{role}. The delegate can grant this role and escalate privileges.")));
        }

        if (condition.Delete is null)
        {
            warnings.Add(new(ConditionWarningSeverity.Medium, RemoveRoles + " is not restricted by this condition. Any role assignment at this scope may be removed."));
        }

        if (condition is { Write: { } write, Delete: { } delete })
        {
            foreach (var dimension in Dimensions)
            {
                var writeSet = ConditionCellFormatter.Get(write, dimension);
                var deleteSet = ConditionCellFormatter.Get(delete, dimension);
                if (!Equals(writeSet, deleteSet))
                {
                    warnings.Add(new(
                        ConditionWarningSeverity.Low,
                        AssignRoles + " and " + RemoveRoles + $" allow different {ConditionCellFormatter.Label(dimension)}: "
                        + AssignRoles + " allows " + ConditionCellFormatter.FormatCell(writeSet, dimension, references) + "; "
                        + RemoveRoles + " allows " + ConditionCellFormatter.FormatCell(deleteSet, dimension, references) + "."));
                }
            }
        }

        return warnings;
    }

    /// <summary>
    /// Lists the privileged roles a write clause allows (W3): those listed in an inclusion, those
    /// not listed in an exclusion, and all of them when roles are not constrained.
    /// </summary>
    /// <param name="roles">The role constraint of the write clause.</param>
    /// <returns>The names of the allowed privileged roles.</returns>
    private static IEnumerable<string> PrivilegedRoles(ConstraintSet? roles)
    {
        if (roles is null)
        {
            return PrivilegedAzureRoles.All.Select(role => role.Name);
        }

        if (roles.IsExclusion)
        {
            var excluded = roles.Values.Select(PrivilegedAzureRoles.Find).ToList();
            return PrivilegedAzureRoles.All.Where(role => !excluded.Contains(role)).Select(role => role.Name);
        }

        return roles.Values.Select(PrivilegedAzureRoles.Find).OfType<PrivilegedRole>().Distinct().Select(role => role.Name);
    }
}
