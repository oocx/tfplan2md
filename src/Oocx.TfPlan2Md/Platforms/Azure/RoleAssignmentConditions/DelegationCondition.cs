namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// A recognised role assignment delegation condition (spec D1). A <c>null</c> clause means the
/// condition does not restrict that action. Record equality is semantic, because
/// <see cref="ConstraintSet"/> compares sets; it drives the "unchanged (reformatted)" verdict (C4).
/// Related feature: docs/features/159-abac-condition-display/design.md (section 2.2).
/// </summary>
/// <param name="Write">The clause for <c>roleAssignments/write</c>, or <c>null</c>.</param>
/// <param name="Delete">The clause for <c>roleAssignments/delete</c>, or <c>null</c>.</param>
internal sealed record DelegationCondition(DelegationClause? Write, DelegationClause? Delete);

/// <summary>
/// The constraints of one action. A <c>null</c> set means the clause does not constrain that dimension ("any").
/// </summary>
/// <param name="Roles">Allowed or excluded role definition IDs.</param>
/// <param name="PrincipalTypes">Allowed or excluded principal types.</param>
/// <param name="Principals">Allowed or excluded principal object IDs.</param>
internal sealed record DelegationClause(ConstraintSet? Roles, ConstraintSet? PrincipalTypes, ConstraintSet? Principals);

/// <summary>
/// An inclusion ("is one of") or exclusion ("is none of") list. Values keep their source order
/// for display (D5); equality ignores order, duplicates and case, so a reordered or re-cased
/// list counts as unchanged (C4).
/// </summary>
/// <param name="IsExclusion">Whether the values are excluded rather than allowed.</param>
/// <param name="Values">The values in source order.</param>
internal sealed record ConstraintSet(bool IsExclusion, IReadOnlyList<string> Values)
{
    /// <summary>
    /// Determines semantic equality: same mode and the same set of values, compared case-insensitively.
    /// </summary>
    /// <param name="other">The other set.</param>
    /// <returns><c>true</c> when both sets have the same meaning.</returns>
    public bool Equals(ConstraintSet? other)
    {
        if (other is null)
        {
            return false;
        }

        return IsExclusion == other.IsExclusion
            && new HashSet<string>(Values, StringComparer.OrdinalIgnoreCase).SetEquals(other.Values);
    }

    /// <summary>
    /// Returns a hash code consistent with the case-insensitive set equality.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = IsExclusion ? 1 : 0;
        foreach (var value in Values.Select(value => value.ToUpperInvariant()).Distinct(StringComparer.Ordinal))
        {
            hash ^= StringComparer.Ordinal.GetHashCode(value);
        }

        return hash;
    }
}
