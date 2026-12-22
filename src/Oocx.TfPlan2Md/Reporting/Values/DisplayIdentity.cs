namespace Oocx.TfPlan2Md.Reporting.Values;

/// <summary>
/// One row of an identifier legend: a name shown in place of an identifier, the identifier, and where the name came from.
/// </summary>
/// <param name="Name">The name shown in the report.</param>
/// <param name="Id">The identifier as written in the plan (GUID, keyword or descriptor).</param>
/// <param name="Source">Where the name came from, such as <c>mapping: users</c> or <c>built-in</c>.</param>
internal sealed record DisplayIdentity(string Name, string Id, string Source)
{
    /// <summary>
    /// Returns whether two identities are the same legend row: IDs compare without case, as GUIDs do (feature 147).
    /// </summary>
    /// <param name="left">One identity.</param>
    /// <param name="right">The other identity.</param>
    /// <returns><c>true</c> for the same row.</returns>
    internal static bool SameRow(DisplayIdentity left, DisplayIdentity right)
        => string.Equals(left.Id, right.Id, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.Name, right.Name, StringComparison.Ordinal)
            && string.Equals(left.Source, right.Source, StringComparison.Ordinal);
}

/// <summary>
/// The identifiers one occurrence in the report stands for.
/// </summary>
/// <param name="Rows">The legend rows the occurrence contributes (one, or every candidate of an ambiguous value).</param>
/// <param name="SuffixId">The identifier shown as <c> (id)</c> on a same-name collision, or <c>null</c> when the
/// occurrence never gets a suffix (ambiguous values).</param>
/// <param name="Name">The name compared for same-name collisions, or <c>null</c> for ambiguous values.</param>
/// <remarks>Related decision: docs/adr-014-identity-resolution-and-legend-markers.md.</remarks>
internal sealed record DisplayIdentityReference(IReadOnlyList<DisplayIdentity> Rows, string? SuffixId, string? Name)
{
    /// <summary>
    /// Returns the names that more than one identifier of a scope resolves to.
    /// </summary>
    /// <param name="occurrences">The occurrences in the scope.</param>
    /// <returns>The names.</returns>
    internal static HashSet<string> CollidingNames(IEnumerable<DisplayIdentityReference> occurrences)
        => occurrences
            .Where(occurrence => occurrence.Name is not null && occurrence.Rows.Count > 0)
            .GroupBy(occurrence => occurrence.Name!, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(occurrence => occurrence.Rows[0].Id.ToLowerInvariant()).Distinct(StringComparer.Ordinal).Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
