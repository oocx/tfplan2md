using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Shows how long the rules of a storage management policy keep data in each tier, before and after the change.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the rules with the shared drawing and table views (docs/features/171-html-output/).")]
internal sealed class LifecycleTimelineHtmlView : IHtmlResourceView
{
    /// <inheritdoc/>
    public string ResourceType => "azurerm_storage_management_policy";

    /// <inheritdoc/>
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
        => context.Insights.Options.LifecycleTimeline && LifecyclePolicy.Read(change) is { } policy
            ? new HtmlResourceViewParts { WriteBeforeTable = report => Write(report.Writer, policy) }
            : null;

    /// <summary>
    /// Writes the changed rules.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="policy">The policy.</param>
    private static void Write(HtmlWriter html, LifecyclePolicy policy)
    {
        foreach (var rule in policy.Rules)
        {
            WriteTitle(html, policy, rule);
            var isComplete = LifecycleDrawing.Write(html, rule);
            LifecycleTable.Write(html, rule, open: !isComplete);
            WriteRemarks(new RemarksView(html), rule);
        }

        var remarks = new RemarksView(html);
        if (policy.OtherRules > 0)
        {
            remarks.Next().Text(policy.OtherRules == 1 ? "1 other rule has no visible change." : $"{HtmlWriterExtensions.Number(policy.OtherRules)} other rules have no visible change.");
        }

        remarks.Next().Text("Other rules and policies can also move or delete the data. “Start” is the tier in which data is written.");
        remarks.End();
    }

    /// <summary>
    /// Writes the name of a rule, what happens to it and which data it applies to.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="rule">The rule.</param>
    private static void WriteTitle(HtmlWriter html, LifecyclePolicy policy, LifecycleRule rule)
    {
        var isWhole = policy.Resource.Action is TerraformActions.Create or TerraformActions.Delete;
        html.Start("p").Start("strong").Text((rule, isWhole || !rule.IsCertain) switch
        {
            ({ Before: null }, false) => ActionLabels.Icon(TerraformActions.Create) + "\u00A0New rule ",
            ({ After: null }, false) => ActionLabels.Icon(TerraformActions.Delete) + "\u00A0Removed rule ",
            _ => "Rule ",
        });
        if (rule is { Before.Name: { } old, After.Name: { } current } && old != current)
        {
            html.Start("del").Code(old).End().Text(" → ").Start("ins").Code(current).End();
        }
        else
        {
            html.Code(rule.Name);
        }

        html.End().Text(" applies to ");
        WriteFilters(html, rule);
        html.End();
    }

    /// <summary>
    /// Writes which data a rule applies to, with the filters that are only on one side marked.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="rule">The rule.</param>
    private static void WriteFilters(HtmlWriter html, LifecycleRule rule)
    {
        var before = rule.Before is null ? [] : Filters(rule.Before, rule.After);
        var after = rule.After is null ? [] : Filters(rule.After, rule.Before);

        // A mark could reveal something about a sensitive filter.
        var isMarked = before.Count > 0 && after.Count > 0 && !before.Concat(after).Any(filter => filter.Contains(SensitiveValueTokens.Placeholder, StringComparison.Ordinal));
        var first = true;
        foreach (var filter in isMarked || after.Count == 0 ? before : after)
        {
            Write(filter, isMarked && !after.Contains(filter) ? "del" : null);
        }

        foreach (var filter in isMarked ? after.Except(before) : [])
        {
            Write(filter, "ins");
        }

        void Write(string filter, string? edit)
        {
            html.Text(first ? string.Empty : ", ");
            if (edit is null)
            {
                html.Text(filter);
            }
            else
            {
                html.Element(edit, filter);
            }

            first = false;
        }
    }

    /// <summary>
    /// Describes the filters on one side.
    /// </summary>
    /// <param name="side">The side.</param>
    /// <param name="other">The other side, or <c>null</c>. A filter that only the other side has is named as open to all.</param>
    /// <returns>The words.</returns>
    private static List<string> Filters(LifecycleSide side, LifecycleSide? other)
    {
        var filters = side.Filters;
        if (filters.IsEmpty || filters.Gap != StateGap.None)
        {
            return [filters.Shown("all data")];
        }

        const string unclear = "(not understood)";
        return
        [
            .. Values("blob_types", "all blob types", item => item.Shown(unclear)),
            .. Values("prefix_match", "all prefixes", item => "prefix " + item.Shown(unclear)),
            .. Values("match_blob_index_tag", "any tags", tag => tag.Gap == StateGap.None ? $"tag {tag["name"].Shown(unclear)} {tag["operation"].Text ?? "=="} {tag["value"].Shown(unclear)}" : "tag " + tag.Shown(unclear)),
        ];

        List<string> Values(string name, string all, Converter<StateNode, string> describe)
        {
            var values = filters[name].Filled().ConvertAll(describe);
            if (values.Count == 0 && other?.Filters[name].Filled().Count > 0)
            {
                values.Add(all);
            }

            return values;
        }
    }

    /// <summary>
    /// Says what the drawing leaves out.
    /// </summary>
    /// <param name="remarks">Writes the list.</param>
    /// <param name="rule">The rule.</param>
    private static void WriteRemarks(RemarksView remarks, LifecycleRule rule)
    {
        if (rule.After is { IsOff: true })
        {
            remarks.Next().Text("This rule is off and does nothing.");
        }

        var gaps = Gaps(rule.Before) | Gaps(rule.After);
        if (gaps != StateGap.None)
        {
            remarks.Next().Text($"Parts that are {RemarksView.Reasons(gaps)} are not drawn and were not compared.");
        }

        if (!rule.IsCertain)
        {
            remarks.Next().Text("The name of a rule cannot be read, so the rules were not compared.");
        }

        var waits = false;
        for (var data = LifecycleData.Current; data <= LifecycleData.Versions; data++)
        {
            waits = waits || rule.Before?.LastTierChange(data) is not null || rule.After?.LastTierChange(data) is not null;
            if (rule is { Before: { IsOff: false } before, After: { IsOff: false } after } && MovesClock(before, after, data))
            {
                remarks.Next().Text($"The days for {LifecycleTerms.Data(data)} count from another event than before, so they cannot be compared.");
            }
        }

        if (waits)
        {
            remarks.Next().Text("Data moves to the archive tier only when its last move is long enough ago, so this can be later than drawn.");
        }

        remarks.End();
    }

    /// <summary>
    /// Returns why parts of a rule cannot be read. For a rule that is off, they do not matter.
    /// </summary>
    /// <param name="side">The rule on one side, or <c>null</c>.</param>
    /// <returns>The reasons.</returns>
    private static StateGap Gaps(LifecycleSide? side)
        => side is null or { IsOff: true } ? StateGap.None : side.Enabled.Gap | side.TierGaps(LifecycleData.Current) | side.TierGaps(LifecycleData.Snapshots) | side.TierGaps(LifecycleData.Versions);

    /// <summary>
    /// Tells whether a rule has limits on both sides, but counts the days from different events.
    /// </summary>
    /// <param name="before">The rule before the change.</param>
    /// <param name="after">The rule after the change.</param>
    /// <param name="data">The kind of data.</param>
    /// <returns><c>true</c> if the days cannot be compared.</returns>
    private static bool MovesClock(LifecycleSide before, LifecycleSide after, LifecycleData data)
    {
        var (hasOld, hasCurrent, isDifferent) = (false, false, false);
        foreach (var track in LifecycleTrack.All)
        {
            if (track.Data == data)
            {
                var (old, current) = (!before.Limits(track).IsEmpty, !after.Limits(track).IsEmpty);
                hasOld |= old;
                hasCurrent |= current;
                isDifferent |= old != current;
            }
        }

        return hasOld && hasCurrent && isDifferent;
    }
}
