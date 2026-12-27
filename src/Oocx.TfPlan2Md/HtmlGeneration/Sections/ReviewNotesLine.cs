namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the line of the verdict that counts the review notes on the cards.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Rules for all views, Review notes).
/// </remarks>
internal static class ReviewNotesLine
{
    /// <summary>The number of resources that are always visible. The others fold, so that the verdict stays short.</summary>
    private const int Open = 10;

    /// <summary>
    /// Tells whether the report has a review note.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <returns><c>true</c> if the verdict needs the line.</returns>
    internal static bool IsNeeded(HtmlReportContext context) => context.PlanInsights.ReviewNotes.Count > 0;

    /// <summary>
    /// Writes the number of review notes with a link to each resource that has one.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var notes = context.PlanInsights.ReviewNotes;
        if (notes.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("li").Text("🔎\u00A0").Count(notes.Count).Text(notes.Count == 1 ? " review note: " : " review notes: ");
        var addresses = notes.Select(note => note.Resource.Address).Distinct(StringComparer.Ordinal).ToList();
        WriteAddresses(context, addresses, 0, Open);
        if (addresses.Count > Open)
        {
            html.Start("details").Element("summary", $"Show {HtmlWriterExtensions.Number(addresses.Count - Open)} more");
            WriteAddresses(context, addresses, Open, addresses.Count);
            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes links to some of the resources.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="addresses">The addresses of all resources with a note.</param>
    /// <param name="first">The position of the first one to write.</param>
    /// <param name="end">The position after the last one to write.</param>
    private static void WriteAddresses(HtmlReportContext context, List<string> addresses, int first, int end)
    {
        for (var index = first; index < Math.Min(end, addresses.Count); index++)
        {
            context.Writer.Text(index == first ? string.Empty : ", ");
            if (first == 0 || context.FindCard(addresses[index]) is not { } card)
            {
                context.WriteResourceAddress(addresses[index]);
            }
            else
            {
                // Without previews, which would add up to 1 KB for each of hundreds of resources.
                context.WriteCardLink(card, addresses[index]);
            }
        }
    }
}
