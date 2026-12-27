using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// The popovers with some lines of text. All cards of the report share the ones with the same text.
/// </summary>
/// <remarks>
/// They stand at the end of the report, because a popover inside a closed card cannot open.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="ids">Creates the IDs.</param>
internal sealed class TextPopovers(ElementIds ids)
{
    /// <summary>The IDs of the popovers by their texts.</summary>
    private readonly Dictionary<string, string> _ids = new(StringComparer.Ordinal);

    /// <summary>The popovers.</summary>
    private readonly CompactList<Popover> _popovers = [];

    /// <summary>
    /// Returns the ID of the popover with a text.
    /// </summary>
    /// <param name="prefix">What the ID starts with.</param>
    /// <param name="label">What the popover is called.</param>
    /// <param name="lines">The lines.</param>
    /// <returns>The ID.</returns>
    internal string IdOf(string prefix, string label, CompactList<NoteText> lines)
    {
        var key = Text(lines);
        if (!_ids.TryGetValue(key, out var id))
        {
            id = ids.Next(prefix);
            _ids.Add(key, id);
            _popovers.Add(new Popover(id, label, lines));
        }

        return id;
    }

    /// <summary>
    /// Writes the popovers.
    /// </summary>
    /// <param name="html">The writer.</param>
    internal void WriteAll(HtmlWriter html)
    {
        foreach (var popover in _popovers)
        {
            html.Start("div", "value-popover").Attribute("popover").Attribute("id", popover.Id).Attribute("role", "group").Attribute("aria-label", popover.Label);
            foreach (var line in popover.Lines)
            {
                html.Start("p");
                ValueView.WriteParts(html, new DisplayValue(line.Parts));
                html.End();
            }

            html.End();
        }
    }

    /// <summary>
    /// Returns the text of some lines.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The text.</returns>
    internal static string Text(CompactList<NoteText> lines)
    {
        var text = new System.Text.StringBuilder();
        foreach (var line in lines)
        {
            foreach (var part in line.Parts)
            {
                text.Append(part.Text).Append('\n');
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// A popover.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="label">The name.</param>
    /// <param name="lines">The lines.</param>
    private sealed class Popover(string id, string label, CompactList<NoteText> lines)
    {
        /// <summary>Gets the ID.</summary>
        internal string Id { get; } = id;

        /// <summary>Gets the name.</summary>
        internal string Label { get; } = label;

        /// <summary>Gets the lines.</summary>
        internal CompactList<NoteText> Lines { get; } = lines;
    }
}
