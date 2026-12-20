namespace Oocx.TfPlan2Md.Reporting.Values;

/// <summary>
/// Says whether a part of a display value is shown as code or as plain text.
/// </summary>
internal enum DisplayPartKind
{
    /// <summary>Plain text, such as <c>in resource group</c>.</summary>
    Text,

    /// <summary>A value shown as code, such as <c>📁 rg-demo</c>.</summary>
    Code,
}

/// <summary>
/// One part of a display value.
/// </summary>
/// <param name="Kind">Whether the part is code or plain text.</param>
/// <param name="Text">The plain text of the part, without any markup.</param>
internal sealed record DisplayPart(DisplayPartKind Kind, string Text);

/// <summary>
/// One row of an identifier legend: a name shown in place of an identifier, the identifier, and where the name came from.
/// </summary>
/// <param name="Name">The name shown in the report.</param>
/// <param name="Id">The identifier as written in the plan.</param>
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
/// An attribute value as the report shows it: icons, readable Azure resource IDs and resolved names, without markup.
/// </summary>
/// <param name="Parts">The parts in reading order.</param>
/// <param name="Identities">The identifiers that resolved names stand for; the report lists them in a legend.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
/// </remarks>
internal sealed record DisplayValue(IReadOnlyList<DisplayPart> Parts, IReadOnlyList<DisplayIdentity> Identities);
