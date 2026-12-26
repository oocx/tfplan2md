using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// Finds rules that delete data earlier than before or for the first time, and data that leaves a tier before its minimum
/// time.
/// </summary>
/// <remarks>
/// Only days since the same event are compared, and only when every limit that matters can be read.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9, review notes).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the rules with the notes of the report (docs/features/171-html-output/).")]
internal static class LifecycleNotes
{
    /// <summary>
    /// Finds the notes of a plan.
    /// </summary>
    /// <param name="model">The masked review model.</param>
    /// <returns>The notes.</returns>
    internal static IEnumerable<ReviewNote> Find(ReportModel model)
    {
        foreach (var card in model.ModuleChanges.SelectMany(module => module.Changes).SelectMany(ResourceFacetKeys.WithMergedChildren))
        {
            if (card.Deposed is not null || LifecyclePolicy.Read(card) is not { } policy)
            {
                continue;
            }

            foreach (var rule in policy.Rules)
            {
                foreach (var track in rule is { IsCertain: true, After.IsOn: true } ? LifecycleTrack.All : [])
                {
                    if (Deletion(policy, rule, track) is { } deletion)
                    {
                        yield return new ReviewNote(card, [DisplayPart.Plain("Rule "), DisplayPart.Code(rule.Name), DisplayPart.Plain(deletion)]);
                    }

                    foreach (var stay in ShortStays(rule, track))
                    {
                        yield return new ReviewNote(card, [DisplayPart.Plain("Rule "), DisplayPart.Code(rule.Name), DisplayPart.Plain(stay)]);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Notes data that is deleted earlier than before, or for the first time.
    /// </summary>
    /// <param name="policy">The policy.</param>
    /// <param name="rule">The rule, which is on after the change.</param>
    /// <param name="track">The kind of data and the event from which the days count.</param>
    /// <returns>The note, or <c>null</c>.</returns>
    private static string? Deletion(LifecyclePolicy policy, LifecycleRule rule, LifecycleTrack track)
    {
        if (rule.After!.Limits(track).Find(LifecycleAction.Delete)?.Days is not { } days)
        {
            return null;
        }

        var data = LifecycleTerms.Data(track.Data);
        var since = $" after {LifecycleTerms.Event(track.Clock)}";
        if (rule.Before is null)
        {
            // Without existing data nothing is lost: a new storage account is empty.
            return IsNewAccount(policy.Resource) ? null : First(" is new and deletes ");
        }

        if (rule.Before.IsOff)
        {
            return First(" is switched on and deletes ");
        }

        if (!rule.Before.IsOn)
        {
            return null;
        }

        if (rule.Before.Limits(track).Find(LifecycleAction.Delete)?.Days is not { } before)
        {
            // Any limit that cannot be read could be one that deletes data.
            return rule.Before.Deletes(track.Data) || rule.Before.Gaps(track.Data) != StateGap.None ? null : First(" now deletes ");
        }

        return days < before
            ? $" deletes {data} earlier: {LifecycleTerms.Days(days)}{since} instead of {LifecycleTerms.Days(before)}. This affects data that is more than {HtmlWriterExtensions.Number(days)} and up to {LifecycleTerms.Days(before)} old."
            : null;

        string First(string how) => $"{how}{data} {LifecycleTerms.Days(days)}{since}. This affects data that is more than {LifecycleTerms.Days(days)} old.";
    }

    /// <summary>
    /// Notes data that leaves a tier before its minimum time, unless it did so before the change as well.
    /// </summary>
    /// <param name="rule">The rule, which is on after the change.</param>
    /// <param name="track">The kind of data and the event from which the days count.</param>
    /// <returns>The notes.</returns>
    private static IEnumerable<string> ShortStays(LifecycleRule rule, LifecycleTrack track)
    {
        if (rule.Before is { IsOff: false } before && (!before.IsOn || before.TierGaps(track.Data) != StateGap.None))
        {
            yield break;
        }

        for (var tier = LifecycleAction.Cool; tier <= LifecycleAction.Archive; tier++)
        {
            var days = DaysIn(rule.After!, track, tier);
            var minimum = LifecycleTerms.MinimumDays(tier);
            if (days < minimum && (rule.Before is not { IsOn: true } old || DaysIn(old, track, tier) > days))
            {
                yield return $" keeps {LifecycleTerms.Data(track.Data)} in the {LifecycleTerms.Tier(tier).ToLowerInvariant()} tier for only {LifecycleTerms.Days(days)}. Leaving this tier before {LifecycleTerms.Days(minimum)} can cost a fee.";
            }
        }
    }

    /// <summary>
    /// Returns the days that data stays in a tier.
    /// </summary>
    /// <param name="side">The rule on one side.</param>
    /// <param name="track">The kind of data and the event from which the days count.</param>
    /// <param name="tier">The tier.</param>
    /// <returns>The days; a very large number if data does not go there or stays there, or if it is not certain.</returns>
    private static int DaysIn(LifecycleSide side, LifecycleTrack track, LifecycleAction tier)
    {
        var limits = side.Limits(track);
        if (limits.Stays().Find(stay => stay.Tier == tier) is not { To: { } end } stay)
        {
            return int.MaxValue;
        }

        var toArchive = tier < LifecycleAction.Archive && limits.Find(LifecycleAction.Archive)?.Days == end && limits.Find(LifecycleAction.Delete)?.Days != end;

        // Data goes to the archive tier only when its last move is long enough ago.
        return toArchive && side.LastTierChange(track.Data) is { } wait ? Math.Max(end - stay.From, wait.Days ?? int.MaxValue) : end - stay.From;
    }

    /// <summary>
    /// Tells whether the plan also creates the storage account.
    /// </summary>
    /// <param name="policy">The resource.</param>
    /// <returns><c>true</c> if the ID of the account is known only after apply.</returns>
    private static bool IsNewAccount(ResourceChangeModel policy)
        => StateNode.Of(policy, before: true) is null && StateNode.Of(policy, before: false)?["storage_account_id"].Gap == StateGap.Unknown;
}
