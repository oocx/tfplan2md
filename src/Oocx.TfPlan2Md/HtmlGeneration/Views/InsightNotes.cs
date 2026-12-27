using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes what the switchable views say about a resource into its card: the review notes, and the links to its group of
/// equal changes and to the drawing of replacement causes.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 2 and 3, review notes).
/// </remarks>
internal static class InsightNotes
{
    /// <summary>
    /// Marks a resource that differs from its group in the summary line.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    internal static void WriteFlag(HtmlReportContext context, ResourceChangeModel change)
    {
        if (context.PlanInsights.DifferentFrom(change) is not null)
        {
            context.Writer.Text(" ").Element("small", "⚠️\u00A0differs from its group");
        }
    }

    /// <summary>
    /// Writes the notes.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change)
    {
        var html = context.Writer;
        var insights = context.PlanInsights;
        foreach (var note in insights.NotesOf(change))
        {
            html.Start("p", "note").Attribute("role", "note").Attribute("data-tone", "warning").Text("⚠️\u00A0");
            foreach (var part in note.Parts)
            {
                if (part.ValueOf is { } path)
                {
                    FactValueView.Write(context, change, path, part.Text);
                }
                else
                {
                    WriteParts(html, [part]);
                    AddressNameView.WriteInline(html, context.Values.Addresses.AddTo(part, change).AddressName);
                }
            }

            html.End();
        }

        if (insights.NodeOf(change) is { } node)
        {
            Link(html, "⛓️\u00A0", insights.Id(node), "Shown in the replacement causes", string.Empty);
        }

        if (insights.EqualIn(change) is { } equal)
        {
            var others = equal.Equal.Count - 1;
            Link(html, "🟰\u00A0", insights.Id(equal), $"Same change as {HtmlWriterExtensions.Number(others)} others", string.Empty);
        }
        else if (insights.DifferentFrom(change) is { } different)
        {
            Link(html, "⚠️\u00A0Differs from its group: ", insights.Id(different), $"{HtmlWriterExtensions.Number(different.Equal.Count)} resources", " have only a part of these changes.");
        }
    }

    /// <summary>
    /// Writes text and code parts.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="parts">The parts.</param>
    internal static void WriteParts(HtmlWriter html, IReadOnlyList<DisplayPart> parts)
    {
        foreach (var part in parts)
        {
            if (part.Kind == DisplayPartKind.Code)
            {
                html.Code(part.Text);
            }
            else
            {
                html.Text(part.Text);
            }
        }
    }

    /// <summary>
    /// Writes a note with a link.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="before">The text before the link.</param>
    /// <param name="targetId">The id the link goes to.</param>
    /// <param name="text">The text of the link.</param>
    /// <param name="after">The text after the link.</param>
    private static void Link(HtmlWriter html, string before, string targetId, string text, string after)
        => html.Start("p", "note").Attribute("role", "note").Text(before).Link(targetId, text).Text(after).End();
}
