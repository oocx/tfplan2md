using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// Finds rules that delete data earlier than before, for the first time or in more places, and data that leaves a tier before its minimum
/// time.
/// </summary>
/// <remarks>
/// Days since different events are not compared as such: a note names both, unless the old limit is certainly reached first.
/// Nothing is compared when a limit that matters cannot be read.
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

            foreach (var rule in policy.Rules.Where(rule => rule is { IsCertain: true, After.IsOn: true }))
            {
                foreach (var text in Find(policy, rule))
                {
                    yield return new ReviewNote(card, [DisplayPart.Plain("Rule "), DisplayPart.Code(rule.Name), DisplayPart.Plain(text)]);
                }
            }
        }
    }

    /// <summary>
    /// Finds the notes of a rule.
    /// </summary>
    /// <param name="policy">The policy.</param>
    /// <param name="rule">The rule, which is on after the change.</param>
    /// <returns>What follows the name of the rule in each note.</returns>
    private static IEnumerable<string> Find(LifecyclePolicy policy, LifecycleRule rule)
    {
        var isWider = rule.Before is { IsOn: true } before && LifecycleFilters.AddData(before.Filters, rule.After!.Filters);
        var added = new List<string>();
        foreach (var track in LifecycleTrack.All)
        {
            if (Deletion(policy, rule, track) is { } deletion)
            {
                yield return deletion + (isWider ? " The rule also applies to more data than before." : string.Empty);
            }
            else if (isWider && DeletionDays(rule.After!, track) is { } days)
            {
                added.Add($"{LifecycleTerms.Data(track.Data)} {When(days, track)}");
            }

            foreach (var stay in ShortStays(rule, track))
            {
                yield return stay;
            }
        }

        if (added.Count > 0)
        {
            yield return $" now applies to more data than before and deletes it too: {string.Join(", ", added)}.";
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
        if (DeletionDays(rule.After!, track) is not { } days)
        {
            return null;
        }

        var data = LifecycleTerms.Data(track.Data);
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

        if (DeletionDays(rule.Before, track) is { } before)
        {
            return days < before && CanBeFirst(rule.Before, track, days)
                ? $" deletes {data} earlier: {When(days, track)} instead of {LifecycleTerms.Days(before)}. This affects data that is more than {HtmlWriterExtensions.Number(days)} and up to {LifecycleTerms.Days(before)} old."
                : null;
        }

        // Any limit that cannot be read could be one that deletes data.
        if (rule.Before.Gaps(track.Data) != StateGap.None || !CanBeFirst(rule.Before, track, days))
        {
            return null;
        }

        var others = Array.FindAll(LifecycleTrack.All, other => other.Data == track.Data && DeletionDays(rule.Before, other) is not null);
        if (others.Length > 0)
        {
            var known = string.Join(" or ", Array.ConvertAll(others, other => When(DeletionDays(rule.Before, other)!.Value, other)));
            return $" now deletes {data} {When(days, track)}, before only {known}. These days count from different events, so some data can be deleted earlier than before.";
        }

        return rule.Before.Deletes(track.Data) ? null : First(" now deletes ");

        string First(string how) => $"{how}{data} {When(days, track)}. This affects data that is more than {LifecycleTerms.Days(days)} old.";
    }

    /// <summary>
    /// Tells whether a limit can delete data that no limit before the change has deleted yet. Data is never changed or read
    /// before its creation, and a change counts as an access. So more days have passed since the creation than since the last
    /// change, and since that than since the last access.
    /// Source, checked on 2026-12-26: https://learn.microsoft.com/azure/storage/blobs/lifecycle-management-policy-structure
    /// ("If a blob is modified between reads, the last access time is the more recent of the two values.").
    /// </summary>
    /// <param name="before">The rule before the change.</param>
    /// <param name="track">The kind of data and the event from which the limit counts.</param>
    /// <param name="days">The days of the limit.</param>
    /// <returns><c>false</c> if a limit before the change was always reached first.</returns>
    private static bool CanBeFirst(LifecycleSide before, LifecycleTrack track, int days)
        => !Array.Exists(LifecycleTrack.All, other => other.Data == track.Data && Order(other.Clock) > Order(track.Clock) && DeletionDays(before, other) <= days);

    /// <summary>
    /// Returns the place of an event in the life of data.
    /// </summary>
    /// <param name="clock">The event.</param>
    /// <returns>The higher, the longer ago.</returns>
    private static int Order(LifecycleClock clock) => clock switch
    {
        LifecycleClock.LastAccess => 0,
        LifecycleClock.Modification => 1,
        _ => 2,
    };

    /// <summary>
    /// Returns after how many days a rule deletes data.
    /// </summary>
    /// <param name="side">The rule on one side.</param>
    /// <param name="track">The kind of data and the event from which the days count.</param>
    /// <returns>The days, or <c>null</c> if there is no such limit or it cannot be read.</returns>
    private static int? DeletionDays(LifecycleSide side, LifecycleTrack track) => side.Limits(track).Find(LifecycleAction.Delete)?.Days;

    /// <summary>
    /// Describes when a limit is reached.
    /// </summary>
    /// <param name="days">The days.</param>
    /// <param name="track">The event from which they count.</param>
    /// <returns>The words.</returns>
    private static string When(int days, LifecycleTrack track) => $"{LifecycleTerms.Days(days)} after {LifecycleTerms.Event(track.Clock)}";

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
