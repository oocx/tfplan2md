namespace Oocx.TfPlan2Md.Platforms.Azure.RoleAssignmentConditions;

/// <summary>
/// Everything the condition section shows, already decided and escaped, so the renderer only
/// writes markdown. Parts that do not apply are empty or <c>null</c>.
/// Related feature: docs/features/159-abac-condition-display/design.md (sections 4 and 6).
/// </summary>
/// <param name="VersionText">The version shown in the heading, such as <c>ABAC v2.0</c>, or <c>null</c>.</param>
/// <param name="Verdict">The heading verdict (P2, C1).</param>
/// <param name="Warnings">The warnings in display order (W1).</param>
/// <param name="Changes">The change list items (C2).</param>
/// <param name="Table">The summary table, or <c>null</c> when no side is recognised.</param>
/// <param name="RawView">The collapsed raw view, or <c>null</c> for a masked or unknown condition.</param>
internal sealed record ConditionSectionModel(
    string? VersionText,
    string Verdict,
    IReadOnlyList<ConditionWarning> Warnings,
    IReadOnlyList<ConditionText> Changes,
    ConditionSummaryTable? Table,
    ConditionRawView? RawView)
{
    /// <summary>Gets a value indicating whether the section has warnings, which opens the resource in <c>--details auto</c> (W6).</summary>
    internal bool HasWarnings => Warnings.Count > 0;
}

/// <summary>
/// The delegation summary table (D4).
/// </summary>
/// <param name="Label">The label above the table (C3), or <c>null</c>.</param>
/// <param name="Rows">The rows: write, delete, any other action.</param>
internal sealed record ConditionSummaryTable(string? Label, IReadOnlyList<ConditionSummaryRow> Rows);

/// <summary>
/// One row of the summary table; every cell is escaped markdown.
/// </summary>
/// <param name="Action">The action cell.</param>
/// <param name="Roles">The allowed roles cell.</param>
/// <param name="PrincipalTypes">The allowed principal types cell.</param>
/// <param name="Principals">The allowed principals cell.</param>
internal sealed record ConditionSummaryRow(ConditionText Action, ConditionText Roles, ConditionText PrincipalTypes, ConditionText Principals);

/// <summary>
/// The collapsed raw view (P3, P4).
/// </summary>
/// <param name="Before">The before text, or <c>null</c> to show a single value.</param>
/// <param name="After">The after text, or <c>null</c> to show a single value.</param>
/// <param name="ReferencedIds">The Referenced IDs rows; empty when the condition has no GUID.</param>
internal sealed record ConditionRawView(string? Before, string? After, IReadOnlyList<ConditionReferenceRow> ReferencedIds);

/// <summary>
/// One row of the Referenced IDs table.
/// </summary>
/// <param name="Id">The GUID.</param>
/// <param name="ResolvedAs">The escaped resolved name, or <c>not resolved</c>.</param>
internal sealed record ConditionReferenceRow(string Id, ConditionText ResolvedAs);

/// <summary>
/// The options of the condition section, the same for each output format.
/// </summary>
/// <param name="ShowSensitive">Whether sensitive values are shown (<c>--show-sensitive</c>).</param>
/// <param name="ShowUnchangedValues">Whether an unchanged condition is shown (<c>--show-unchanged-values</c>).</param>
/// <param name="Identity">The identity services that resolve other IDs, or <c>null</c>.</param>
internal sealed record ConditionSectionOptions(bool ShowSensitive, bool ShowUnchangedValues, MarkdownGeneration.Identity.IdentityServices? Identity);
