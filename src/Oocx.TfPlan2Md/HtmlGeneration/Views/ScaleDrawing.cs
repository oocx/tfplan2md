using System.Globalization;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Draws rows of bars on a common scale, such as the subnets of a network or the days that data stays in a storage tier.
/// </summary>
/// <remarks>
/// Positions are parts of the scale, from 0 to 1. The drawing keeps a readable width: a narrow card scrolls it. Every
/// drawing needs a table with the same data next to it (<see cref="DataTableView"/>), because the parts of an image are
/// hidden from screen readers. Its styles are in <c>Assets/css/components/scale-drawing.css</c>, with the height of the
/// bars and their place in a row, so that a report with hundreds of drawings does not repeat them.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 5 and 9, rule 5).
/// </remarks>
internal sealed class ScaleDrawing
{
    /// <summary>The space above the first row, which has the labels of the scale.</summary>
    private const int Top = 28;

    /// <summary>The height of a row.</summary>
    private const int RowHeight = 60;

    /// <summary>Where the scale starts; the space before it holds the names of the rows.</summary>
    private const double Left = 150;

    /// <summary>The width of the scale.</summary>
    private const double Width = 800;

    /// <summary>The usual width of a letter.</summary>
    private const double Letter = 7.5;

    /// <summary>The writer.</summary>
    private readonly HtmlWriter _html;

    /// <summary>The number of rows.</summary>
    private readonly int _rows;

    /// <summary>The lines through all rows.</summary>
    private readonly System.Text.StringBuilder _lines = new();

    /// <summary>The number of rows that have been started.</summary>
    private int _row;

    /// <summary>Whether every bar shows its label.</summary>
    private bool _isNamed = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScaleDrawing"/> class and starts the drawing.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">What the drawing shows.</param>
    /// <param name="rows">The number of rows.</param>
    internal ScaleDrawing(HtmlWriter html, string name, int rows)
    {
        _html = html;
        _rows = rows;

        // Chromium lets the keyboard scroll a box without controls, so the box needs no tabindex.
        html.Start("div", "scale-drawing").Start("svg").Attribute("viewbox", "0 0 960 " + HtmlWriterExtensions.Number(Top + (rows * RowHeight)))
            .Attribute("role", "img").Attribute("aria-label", name).Start("g", "quiet");
    }

    /// <summary>
    /// Draws a line through all rows with a label above it. All lines come before the first row.
    /// </summary>
    /// <param name="at">The position.</param>
    /// <param name="text">The label, or <c>null</c>.</param>
    internal void Tick(double at, string? text)
    {
        _lines.Append(CultureInfo.InvariantCulture, $"M{X(at)} 22V{Top - 8 + (_rows * RowHeight)}");
        if (text is not null)
        {
            Text(X(at), 14, text, null, at > 0.9 ? "end" : null);
        }
    }

    /// <summary>
    /// Starts a row.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="detail">A second line, or <c>null</c>.</param>
    internal void Row(string name, string? detail = null)
    {
        EndRow();
        _html.Start("g").Attribute("transform", $"translate(0 {HtmlWriterExtensions.Number(Top + 26 + (_row++ * RowHeight))})");
        Text(null, detail is null ? 0 : -8, Shorten(name, Left), null, null);
        if (detail is not null)
        {
            Text(null, 9, Shorten(detail, Left), "quiet", null);
        }
    }

    /// <summary>
    /// Draws an area without a label.
    /// </summary>
    /// <param name="cssClass">The class, or <c>null</c>.</param>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <param name="fill">The fill, or <c>null</c> to leave it to the class.</param>
    internal void Area(string? cssClass, double from, double to, string? fill = null)
    {
        _html.Start("rect");
        Set("class", cssClass);

        // A tiny part stays visible: it is the one that is easily missed in a list.
        _html.Attribute("x", X(from)).Attribute("width", Number(Math.Max(2, (to - from) * Width)));
        Set("fill", fill);
        _html.End();
    }

    /// <summary>
    /// Draws a bar. Its label is written when it fits.
    /// </summary>
    /// <param name="kind">The kind of bar, which selects its colours.</param>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <param name="label">The label.</param>
    /// <param name="title">The full text.</param>
    /// <param name="hasTitle">Whether the title says more than a visible label, so that it is always written.</param>
    internal void Bar(string kind, double from, double to, string label, string title, bool hasTitle)
    {
        var fits = Length(label) + 12 <= (to - from) * Width;
        _html.Start("g").Attribute("data-kind", kind);
        _isNamed &= fits;
        if (hasTitle || !fits)
        {
            _html.Element("title", title);
        }

        Area(null, from, to);
        if (fits)
        {
            Text(Number(Left + (from * Width) + 7), 0, label, null, null);
        }

        _html.End();
    }

    /// <summary>
    /// Draws the end of a row: a line with a text next to it.
    /// </summary>
    /// <param name="at">The position.</param>
    /// <param name="text">The text.</param>
    internal void EndMark(double at, string text)
    {
        _html.Start("path").Attribute("d", $"M{X(at)}-23v38").End();

        // Without room at its right side, the text goes below the bar.
        var fits = (at * Width) + 8 + Length(text) <= Width;
        Text(Number(Left + (at * Width) + (fits ? 8 : -4)), fits ? 0 : 28, text, null, fits ? null : "end");
    }

    /// <summary>
    /// Writes a pattern of diagonal lines for areas that need attention.
    /// </summary>
    /// <param name="id">The id of the pattern.</param>
    /// <returns>The fill that uses the pattern.</returns>
    internal string Hatch(string id)
    {
        _html.Start("pattern", "hatch").Attribute("id", id).Attribute("width", "8").Attribute("height", "8")
            .Attribute("patternunits", "userSpaceOnUse").Attribute("patterntransform", "rotate(45)")
            .Start("rect").Attribute("width", "8").Attribute("height", "8").End()
            .Start("path").Attribute("d", "M0 0V8").End().End();
        return $"url(#{id})";
    }

    /// <summary>
    /// Ends the drawing.
    /// </summary>
    /// <returns><c>true</c> if every bar shows its label; otherwise the table should be open, because it has the names.</returns>
    internal bool End()
    {
        EndRow();
        _html.End().End();
        return _isNamed;
    }

    /// <summary>
    /// Returns the horizontal position.
    /// </summary>
    /// <param name="at">The position on the scale.</param>
    /// <returns>The coordinate.</returns>
    private static string X(double at) => Number(Left + (at * Width));

    /// <summary>
    /// Formats a coordinate.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The text with at most one decimal.</returns>
    private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>
    /// Estimates the width of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The width.</returns>
    private static double Length(string text) => text.Length * Letter;

    /// <summary>
    /// Shortens a text that is wider than its place.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="width">The place.</param>
    /// <returns>The text; the table has all of it.</returns>
    private static string Shorten(string text, double width)
    {
        var letters = (int)(width / Letter) - 1;
        if (text.Length <= letters)
        {
            return text;
        }

        var end = char.IsHighSurrogate(text[letters - 2]) ? letters - 2 : letters - 1;
        return text[..end] + "…";
    }

    /// <summary>
    /// Ends the labels of the scale, with the lines through all rows, or the row before.
    /// </summary>
    private void EndRow()
    {
        if (_row == 0)
        {
            _html.Start("path").Attribute("d", _lines.ToString()).End();
        }

        _html.End();
    }

    /// <summary>
    /// Writes a text.
    /// </summary>
    /// <param name="left">The horizontal position, or <c>null</c> for the left side.</param>
    /// <param name="baseline">The baseline in its row.</param>
    /// <param name="text">The text.</param>
    /// <param name="cssClass">The class, or <c>null</c>.</param>
    /// <param name="anchor">The side at the position, or <c>null</c> for the start.</param>
    private void Text(string? left, int baseline, string text, string? cssClass, string? anchor)
    {
        _html.Start("text");
        Set("class", cssClass);
        Set("text-anchor", anchor);
        Set("x", left);
        Set("y", baseline == 0 ? null : HtmlWriterExtensions.Number(baseline));
        _html.Text(text).End();
    }

    /// <summary>
    /// Writes an attribute that has a value.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value, or <c>null</c>.</param>
    private void Set(string name, string? value)
    {
        if (value is not null)
        {
            _html.Attribute(name, value);
        }
    }
}
