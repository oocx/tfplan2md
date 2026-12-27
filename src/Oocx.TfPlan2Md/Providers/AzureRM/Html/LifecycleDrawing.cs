using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Draws how long a rule keeps data in each tier: one drawing for each kind of data and each event from which the days
/// count, because days since different events cannot be compared.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the rules with the shared drawing (docs/features/171-html-output/).")]
internal static class LifecycleDrawing
{
    /// <summary>The part of the scale that two labels need to be apart.</summary>
    private const double LabelDistance = 0.05;

    /// <summary>
    /// Writes the drawings of a rule.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="rule">The rule.</param>
    /// <returns><c>true</c> if there is at least one and all bars show their tier.</returns>
    internal static bool Write(HtmlWriter html, LifecycleRule rule)
    {
        var any = false;
        var isNamed = true;
        foreach (var track in LifecycleTrack.All)
        {
            var before = Drawable(rule.Before, track);
            var after = Drawable(rule.After, track);
            if (before is not null || after is not null)
            {
                isNamed &= WriteOne(html, rule, track, before, after);
                any = true;
            }
        }

        return any && isNamed;
    }

    /// <summary>
    /// Returns the limits of a side if they can be drawn.
    /// </summary>
    /// <param name="side">The side, or <c>null</c> if the rule does not exist there.</param>
    /// <param name="track">The kind of data and the event from which the days count.</param>
    /// <returns>The limits, or <c>null</c>.</returns>
    private static LifecycleLimits? Drawable(LifecycleSide? side, LifecycleTrack track)
        => side is { IsOn: true } && side.Limits(track) is { IsEmpty: false, Gaps: Reporting.States.StateGap.None } limits ? limits : null;

    /// <summary>
    /// Writes a drawing.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="track">The kind of data and the event from which the days count.</param>
    /// <param name="before">The limits before the change, or <c>null</c>.</param>
    /// <param name="after">The limits after the change, or <c>null</c>.</param>
    /// <returns><c>true</c> if all bars show their tier.</returns>
    private static bool WriteOne(HtmlWriter html, LifecycleRule rule, LifecycleTrack track, LifecycleLimits? before, LifecycleLimits? after)
    {
        var title = $"{LifecycleTerms.Data(track.Data)}, days since {LifecycleTerms.Event(track.Clock)}";
        html.Element("p", char.ToUpperInvariant(title[0]) + title[1..]);
        var days = new List<int>();
        AddDays(before, days);
        AddDays(after, days);
        var isOpen = StaysOn(before) || StaysOn(after);
        days.Sort();

        // Data that is not deleted stays on, so its bar needs space after the last limit.
        var scale = Math.Max(1, days[^1]) * (isOpen ? 1.15 : 1);
        var name = $"Timeline of rule {rule.Name}, {title}";
        var isBoth = rule.Before is not null && rule.After is not null;
        var drawing = new ScaleDrawing(html, name, isBoth ? 2 : 1);
        WriteScale(drawing, days, scale);
        if (rule.Before is { } old)
        {
            WriteRow(drawing, isBoth || !rule.IsCertain ? "Before" : "Removed", old, track, before, scale);
        }

        if (rule.After is { } current)
        {
            WriteRow(drawing, isBoth || !rule.IsCertain ? "After" : "New", current, track, after, scale);
        }

        return drawing.End();
    }

    /// <summary>
    /// Adds the days of the limits to the scale.
    /// </summary>
    /// <param name="limits">The limits, or <c>null</c>.</param>
    /// <param name="days">The days.</param>
    private static void AddDays(LifecycleLimits? limits, List<int> days)
    {
        for (var action = LifecycleAction.Cool; action <= LifecycleAction.Delete; action++)
        {
            if (limits?.Find(action)?.Days is { } day && !days.Contains(day))
            {
                days.Add(day);
            }
        }
    }

    /// <summary>
    /// Tells whether data is never deleted.
    /// </summary>
    /// <param name="limits">The limits, or <c>null</c>.</param>
    /// <returns><c>true</c> if there are limits, but none for the deletion.</returns>
    private static bool StaysOn(LifecycleLimits? limits) => limits is not null && limits.Find(LifecycleAction.Delete) is null;

    /// <summary>
    /// Writes the row of a side: its limits, or the reason why there is nothing to draw.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="name">The name of the side.</param>
    /// <param name="side">The rule on this side.</param>
    /// <param name="track">The kind of data and the event from which the days count.</param>
    /// <param name="limits">The limits to draw, or <c>null</c>.</param>
    /// <param name="scale">The days of the whole width.</param>
    private static void WriteRow(ScaleDrawing drawing, string name, LifecycleSide side, LifecycleTrack track, LifecycleLimits? limits, double scale)
    {
        if (limits is not null)
        {
            drawing.Row(name);
            WriteStays(drawing, limits, scale);
            return;
        }

        var isUnreadable = !side.IsOn || side.Block(track.Data).Gap != Reporting.States.StateGap.None || !side.Limits(track).IsEmpty;
        var reason = isUnreadable ? "not readable" : "no limit";
        drawing.Row(name, side.IsOff ? "rule is off" : reason);
    }

    /// <summary>
    /// Writes the days above the rows. A day without enough space for its label gets only a line.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="days">The days with a limit, in ascending order.</param>
    /// <param name="scale">The days of the whole width.</param>
    private static void WriteScale(ScaleDrawing drawing, List<int> days, double scale)
    {
        drawing.Tick(0, "Day 0");
        var last = 0.0;
        foreach (var at in days)
        {
            var hasSpace = (at / scale) - last >= LabelDistance;
            drawing.Tick(at / scale, hasSpace ? HtmlWriterExtensions.Number(at) : null);
            last = hasSpace ? at / scale : last;
        }
    }

    /// <summary>
    /// Writes the bars of a row.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="scale">The days of the whole width.</param>
    private static void WriteStays(ScaleDrawing drawing, LifecycleLimits limits, double scale)
    {
        foreach (var stay in limits.Stays())
        {
            var tier = LifecycleTerms.Tier(stay.Tier);
            var from = $"{tier}: day {HtmlWriterExtensions.Number(stay.From)}";
            if (stay.To is { } end)
            {
                drawing.Bar(tier.ToLowerInvariant(), stay.From / scale, end / scale, tier, $"{from} to {HtmlWriterExtensions.Number(end)}", hasTitle: false);
            }
            else
            {
                drawing.Bar(tier.ToLowerInvariant(), stay.From / scale, 1, tier + ", not deleted", from + ", not deleted", hasTitle: false);
            }
        }

        if (limits.Find(LifecycleAction.Delete)?.Days is { } deletion)
        {
            drawing.EndMark(deletion / scale, $"❌ Deleted after {LifecycleTerms.Days(deletion)}");
        }
    }
}
