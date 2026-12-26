namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the line of the verdict that counts the review notes on the cards.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Rules for all views, Review notes).
/// </remarks>
internal static class ReviewNotesLine
{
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
        for (var index = 0; index < addresses.Count; index++)
        {
            html.Text(index == 0 ? string.Empty : ", ");
            context.WriteResourceAddress(addresses[index]);
        }

        html.End();
    }
}
