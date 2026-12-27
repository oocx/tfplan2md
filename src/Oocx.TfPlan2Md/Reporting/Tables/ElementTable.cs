namespace Oocx.TfPlan2Md.Reporting.Tables;

/// <summary>
/// A format-neutral table of the named elements of one list, such as the rules of a firewall rule collection: one row
/// per element, one column per attribute group, with the values of both sides read from the masked state.
/// </summary>
/// <remarks>
/// Completeness by construction (ADR-013): <see cref="Claimed"/> holds exactly the attribute rows whose values the
/// table shows in full. Large rows and rows of attributes that no column names are never claimed and stay in the
/// generic attribute table. Unchanged attributes of a changed element have no model row (unless
/// <c>--show-unchanged-values</c>), so their values come from the masked state, as in the markdown views.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.4 completeness).
/// </remarks>
internal sealed class ElementTable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ElementTable"/> class.
    /// </summary>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows: added, changed, removed, then unchanged elements.</param>
    /// <param name="claimed">The attribute rows the table shows in full.</param>
    internal ElementTable(IReadOnlyList<ElementColumn> columns, IReadOnlyList<ElementRow> rows, IReadOnlySet<AttributeChangeModel> claimed)
    {
        Columns = columns;
        Rows = rows;
        Claimed = claimed;
    }

    /// <summary>Gets the columns.</summary>
    internal IReadOnlyList<ElementColumn> Columns { get; }

    /// <summary>Gets every row, unchanged elements included.</summary>
    internal IReadOnlyList<ElementRow> Rows { get; }

    /// <summary>Gets the attribute rows the table shows in full.</summary>
    internal IReadOnlySet<AttributeChangeModel> Claimed { get; }

    /// <summary>
    /// Returns the rows to show: every row on create and destroy, the changed ones otherwise unless unchanged values
    /// are shown.
    /// </summary>
    /// <param name="includeUnchanged">Whether unchanged elements are shown.</param>
    /// <returns>The rows to show.</returns>
    internal IReadOnlyList<ElementRow> Visible(bool includeUnchanged)
        => includeUnchanged ? Rows : Rows.Where(row => row.Change != ElementRowChange.Unchanged).ToList();
}
