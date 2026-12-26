using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Lists the limits of a rule before and after the change.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9, rule 5).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the rules with the shared table view (docs/features/171-html-output/).")]
internal static class LifecycleTable
{
    /// <summary>
    /// Writes the table.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="open">Whether the table is open.</param>
    internal static void Write(HtmlWriter html, LifecycleRule rule, bool open)
    {
        var table = new DataTableView(html, "Limits of rule " + rule.Name, open, "Action", "Counted from", "Before", "After");
        if (rule.Before is { IsOn: false } || rule.After is { IsOn: false })
        {
            WriteRow(html, table, "Rule is on", "-", Switch(rule.Before?.Enabled), Switch(rule.After?.Enabled));
        }

        LifecycleTrack? last = null;
        foreach (var track in LifecycleTrack.All)
        {
            if (track.Data != last?.Data)
            {
                WriteBlock(html, table, rule, track.Data);
            }

            WriteLimits(html, table, rule, track);
            last = track;
        }

        if (IsUsed(rule.Before?.AutoTierToHot) || IsUsed(rule.After?.AutoTierToHot))
        {
            WriteRow(html, table, "Current data: back to the hot tier", "last access", Switch(rule.Before?.AutoTierToHot), Switch(rule.After?.AutoTierToHot));
        }

        table.End();
    }

    /// <summary>
    /// Writes what applies to a kind of data as a whole: a block that cannot be read, and the condition for the archive
    /// tier.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="data">The kind of data.</param>
    private static void WriteBlock(HtmlWriter html, DataTableView table, LifecycleRule rule, LifecycleData data)
    {
        WriteRow(html, table, Name(data), "-", Hidden(rule.Before?.Block(data)), Hidden(rule.After?.Block(data)));
        WriteRow(html, table, Name(data) + ": archive tier, at the earliest", "last move", rule.Before?.LastTierChange(data)?.Text, rule.After?.LastTierChange(data)?.Text);
    }

    /// <summary>
    /// Writes the limits of a kind of data that count from an event.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="track">The kind of data and the event.</param>
    private static void WriteLimits(HtmlWriter html, DataTableView table, LifecycleRule rule, LifecycleTrack track)
    {
        for (var action = LifecycleAction.Cool; action <= LifecycleAction.Delete; action++)
        {
            WriteRow(html, table, $"{Name(track.Data)}: {LifecycleTerms.Does(action)}", LifecycleTerms.Clock(track.Clock), Text(rule.Before?.Limits(track), action), Text(rule.After?.Limits(track), action));
        }
    }

    /// <summary>
    /// Returns the name of a kind of data at the start of a cell.
    /// </summary>
    /// <param name="data">The kind.</param>
    /// <returns>The name.</returns>
    private static string Name(LifecycleData data)
    {
        var name = LifecycleTerms.Data(data);
        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    /// <summary>
    /// Tells whether a switch is on, or could be.
    /// </summary>
    /// <param name="node">The switch, or <c>null</c>.</param>
    /// <returns><c>false</c> if it is off or not set.</returns>
    private static bool IsUsed(StateNode? node) => node is { IsEmpty: false, Text: not "false" } or { Gap: not StateGap.None };

    /// <summary>
    /// Writes a row, unless it is empty on both sides.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table.</param>
    /// <param name="action">What the rule does.</param>
    /// <param name="clock">The event from which the days count.</param>
    /// <param name="before">The value before the change, or <c>null</c>.</param>
    /// <param name="after">The value after the change, or <c>null</c>.</param>
    private static void WriteRow(HtmlWriter html, DataTableView table, string action, string clock, string? before, string? after)
    {
        if (before is null && after is null)
        {
            return;
        }

        // A sensitive value gets no mark, because it would say whether the value changes.
        var isMarked = before is not null && after is not null && before != after && before != SensitiveValueTokens.Placeholder && after != SensitiveValueTokens.Placeholder;
        table.Row().Text(action);
        table.Cell().Text(clock);
        WriteSide(html, table, before, isMarked ? "del" : null);
        WriteSide(html, table, after, isMarked ? "ins" : null);
    }

    /// <summary>
    /// Writes the cell of one side. Days are words of the view and not a value of the plan, so they are no code.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="table">The table.</param>
    /// <param name="value">The value, or <c>null</c>.</param>
    /// <param name="edit">The mark, or <c>null</c>.</param>
    private static void WriteSide(HtmlWriter html, DataTableView table, string? value, string? edit)
    {
        table.Cell();
        if (value is null || value == SensitiveValueTokens.Placeholder || KnownAfterApplyChip.Is(value))
        {
            ValueView.WriteScalar(html, value, value == SensitiveValueTokens.Placeholder, edit);
        }
        else if (edit is null)
        {
            html.Text(value);
        }
        else
        {
            html.Element(edit, value);
        }
    }

    /// <summary>
    /// Returns the text of a limit.
    /// </summary>
    /// <param name="limits">The limits of one side, or <c>null</c>.</param>
    /// <param name="action">The action.</param>
    /// <returns>The days, and whether data never gets that far; <c>null</c> if the limit is not set.</returns>
    private static string? Text(LifecycleLimits? limits, LifecycleAction action)
    {
        if (limits?.Find(action) is not { } limit)
        {
            return null;
        }

        return limits.IsReached(limit) ? limit.Text : limit.Text + ", never reached";
    }

    /// <summary>
    /// Returns the text of a block that cannot be read.
    /// </summary>
    /// <param name="block">The block, or <c>null</c>.</param>
    /// <returns>The text, or <c>null</c> if it can be read.</returns>
    private static string? Hidden(StateNode? block) => block is { Gap: not StateGap.None } ? block.Shown(string.Empty) : null;

    /// <summary>
    /// Returns the text of a switch.
    /// </summary>
    /// <param name="node">The switch, or <c>null</c>.</param>
    /// <returns>The text, or <c>null</c> if it is not set.</returns>
    private static string? Switch(StateNode? node) => Hidden(node) ?? node?.Text switch
    {
        "true" => "yes",
        "false" => "no",
        var text => text,
    };
}
