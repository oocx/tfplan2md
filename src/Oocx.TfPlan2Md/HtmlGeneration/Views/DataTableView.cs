namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the table with the same data as a drawing, closed until the reader opens it.
/// </summary>
/// <remarks>
/// In a narrow card, each cell shows the name of its column. The table has these names once, as <c>data-c2</c> to <c>data-c4</c>
/// (Assets/css/components/stacked-table.css), because a report can have hundreds of these tables.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (rule 5).
/// </remarks>
internal sealed class DataTableView
{
    /// <summary>The writer.</summary>
    private readonly HtmlWriter _html;

    /// <summary>Whether a row is open.</summary>
    private bool _hasRow;

    /// <summary>
    /// Initializes a new instance of the <see cref="DataTableView"/> class and starts the table.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">The name for screen readers.</param>
    /// <param name="open">Whether the table is open, because there is no drawing.</param>
    /// <param name="headers">The names of the four columns.</param>
    internal DataTableView(HtmlWriter html, string name, bool open, params string[] headers)
    {
        _html = html;
        html.Start("details");
        if (open)
        {
            html.Attribute("open");
        }

        html.Element("summary", "Show as table").Start("table", "stacked").Attribute("aria-label", name)
            .Attribute("data-c2", headers[1]).Attribute("data-c3", headers[2]).Attribute("data-c4", headers[3]).Start("thead").Start("tr");
        foreach (var header in headers)
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End().Start("tbody");
    }

    /// <summary>
    /// Starts the next row with its first cell.
    /// </summary>
    /// <returns>The writer for the cell.</returns>
    internal HtmlWriter Row()
    {
        EndRow();
        _hasRow = true;
        return _html.Start("tr").Start("th").Attribute("scope", "row");
    }

    /// <summary>
    /// Starts the next cell of the row.
    /// </summary>
    /// <returns>The writer for the cell.</returns>
    internal HtmlWriter Cell() => _html.End().Start("td");

    /// <summary>Ends the table.</summary>
    internal void End()
    {
        EndRow();
        _html.End().End().End();
    }

    /// <summary>Ends the open row, if there is one.</summary>
    private void EndRow()
    {
        if (_hasRow)
        {
            _html.End().End();
        }
    }
}
