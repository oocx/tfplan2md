using System.Globalization;
using System.Text;

namespace Oocx.TfPlan2Md.HtmlGeneration.Explanations;

/// <summary>
/// Draws the runs of a schedule in a week: one row per day from Monday, 24 hours from left to right.
/// </summary>
/// <remarks>
/// The drawing repeats the text next to it, so screen readers skip it. Its styles are in
/// <c>Assets/css/components/week.css</c>.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal static class WeekView
{
    /// <summary>Where a day starts; the space before it holds the day's name.</summary>
    private const int Left = 34;

    /// <summary>The width of an hour.</summary>
    private const int Hour = 10;

    /// <summary>The height of a row.</summary>
    private const int Row = 14;

    /// <summary>Runs closer together than this many minutes are drawn as one bar: they would touch anyway.</summary>
    private const int Merge = 20;

    /// <summary>The first letters of the days, from Monday.</summary>
    private static readonly string[] Days = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    /// <summary>
    /// Writes the drawing.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="schedule">The schedule, which has no days of the month.</param>
    internal static void Write(HtmlWriter html, CronSchedule schedule)
    {
        html.Start("svg", "week").Attribute("viewbox", "0 0 280 116").Attribute("aria-hidden", "true");
        var tracks = new StringBuilder();
        var runs = new StringBuilder();
        for (var day = 0; day < Days.Length; day++)
        {
            var top = day * Row;
            Text(html, 0, top + 10, Days[day]);
            tracks.Append(CultureInfo.InvariantCulture, $"M{Left} {top + 2}h{24 * Hour}v10h-{24 * Hour}z");
            if (Array.IndexOf(schedule.Weekdays, (day + 1) % 7) >= 0)
            {
                AppendRuns(runs, schedule.Minutes, top + 2);
            }
        }

        html.Start("path", "track").Attribute("d", tracks.ToString()).End();
        html.Start("path", "run").Attribute("d", runs.ToString()).End();
        for (var hour = 0; hour <= 24; hour += 6)
        {
            // The first label starts at the left edge, the last one ends at the right edge, the others are centred.
            Text(html, Left + (hour * Hour) - (hour / 2), 112, hour.ToString("00", CultureInfo.InvariantCulture));
        }

        html.End();
    }

    /// <summary>
    /// Appends the runs of a day as bars.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="minutes">The start times.</param>
    /// <param name="top">The top of the bars.</param>
    private static void AppendRuns(StringBuilder path, int[] minutes, int top)
    {
        for (var index = 0; index < minutes.Length; index++)
        {
            var first = minutes[index];
            while (index + 1 < minutes.Length && minutes[index + 1] - minutes[index] <= Merge)
            {
                index++;
            }

            var start = Left + (first * Hour / 60);
            var width = Math.Min(Left + (minutes[index] * Hour / 60) + 3, Left + (24 * Hour)) - start;
            path.Append(CultureInfo.InvariantCulture, $"M{start} {top}h{width}v10h-{width}z");
        }
    }

    /// <summary>
    /// Writes a label.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="left">The left edge.</param>
    /// <param name="baseline">The baseline.</param>
    /// <param name="text">The label.</param>
    private static void Text(HtmlWriter html, int left, int baseline, string text)
        => html.Start("text").Attribute("x", left.ToString(CultureInfo.InvariantCulture)).Attribute("y", baseline.ToString(CultureInfo.InvariantCulture)).Text(text).End();
}
