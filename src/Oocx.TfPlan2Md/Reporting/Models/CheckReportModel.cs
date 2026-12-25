namespace Oocx.TfPlan2Md.Reporting.Models;

/// <summary>
/// The check results of a plan in which at least one check failed or could not be evaluated.
/// </summary>
/// <param name="Rows">The failed and the not evaluated instances, in plan order.</param>
/// <param name="Unknown">The number of results known only after apply.</param>
/// <param name="Passed">The number of results that passed.</param>
/// <remarks>Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).</remarks>
internal sealed record CheckReportModel(IReadOnlyList<CheckRow> Rows, int Unknown, int Passed)
{
    /// <summary>The heading of the section.</summary>
    internal const string Heading = "🧪\u00A0Checks";

    /// <summary>Gets the number of failed instances.</summary>
    internal int Failed => Rows.Count(row => !row.IsError);

    /// <summary>Gets the number of instances whose condition could not be evaluated.</summary>
    internal int NotEvaluated => Rows.Count(row => row.IsError);

    /// <summary>
    /// Gets the line with the number of each result. Results that do not occur are left out.
    /// </summary>
    internal string Counts => string.Join(" · ", new[]
    {
        (Count: Failed, Text: "❌\u00A0{0} failed"),
        (Count: NotEvaluated, Text: "⚠️\u00A0{0} not evaluated"),
        (Count: Unknown, Text: "⏳\u00A0{0} known after apply"),
        (Count: Passed, Text: "✅\u00A0{0} passed"),
    }
    .Where(entry => entry.Count > 0)
    .Select(entry => entry.Text.Replace("{0}", entry.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)));
}

/// <summary>
/// An instance whose conditions failed or could not be evaluated.
/// </summary>
/// <param name="Address">The address of the instance.</param>
/// <param name="IsError">Whether a condition could not be evaluated.</param>
/// <param name="Messages">What to tell the reader: the messages from the configuration, or a hint. Never empty.</param>
internal sealed record CheckRow(string Address, bool IsError, IReadOnlyList<string> Messages)
{
    /// <summary>Gets the result as text.</summary>
    internal string Result => IsError ? "⚠️\u00A0Not evaluated" : "❌\u00A0Failed";
}
