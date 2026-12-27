using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// A rule of a storage management policy on one side of a change.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </remarks>
internal sealed class LifecycleSide
{
    /// <summary>The rule.</summary>
    private readonly StateNode _rule;

    /// <summary>The limits, in the order of <see cref="LifecycleTrack.All"/>.</summary>
    private readonly LifecycleLimits[] _limits;

    /// <summary>
    /// Initializes a new instance of the <see cref="LifecycleSide"/> class.
    /// </summary>
    /// <param name="rule">The rule.</param>
    internal LifecycleSide(StateNode rule)
    {
        _rule = rule;
        _limits = Array.ConvertAll(LifecycleTrack.All, Read);
    }

    /// <summary>Gets the name, or <c>null</c> if it cannot be read.</summary>
    internal string? Name => _rule["name"].Text;

    /// <summary>Gets the switch.</summary>
    internal StateNode Enabled => _rule["enabled"];

    /// <summary>Gets a value indicating whether the rule is certainly on.</summary>
    internal bool IsOn => Enabled.Text == "true";

    /// <summary>Gets a value indicating whether the rule is certainly off, so that it does nothing.</summary>
    internal bool IsOff => Enabled.Text == "false";

    /// <summary>Gets the filters.</summary>
    internal StateNode Filters => _rule["filters"];

    /// <summary>Gets the switch that moves data back to the hot tier when it is read.</summary>
    internal StateNode AutoTierToHot => Block(LifecycleData.Current)["auto_tier_to_hot_from_cool_enabled"];

    /// <summary>
    /// Returns the block of a kind of data.
    /// </summary>
    /// <param name="data">The kind.</param>
    /// <returns>The block.</returns>
    internal StateNode Block(LifecycleData data) => _rule["actions"][data switch
    {
        LifecycleData.Snapshots => "snapshot",
        LifecycleData.Versions => "version",
        _ => "base_blob",
    }];

    /// <summary>
    /// Returns the limits of a kind of data that count from an event.
    /// </summary>
    /// <param name="track">The kind of data and the event.</param>
    /// <returns>The limits.</returns>
    internal LifecycleLimits Limits(LifecycleTrack track) => _limits[Array.IndexOf(LifecycleTrack.All, track)];

    /// <summary>
    /// Returns the days since the last move that data needs before it goes to the archive tier.
    /// </summary>
    /// <param name="data">The kind of data.</param>
    /// <returns>The limit, or <c>null</c> if it is not set.</returns>
    internal LifecycleLimit? LastTierChange(LifecycleData data)
        => Block(data) is { Gap: StateGap.None } block ? LifecycleLimit.Read(LifecycleAction.Archive, block["tier_to_archive_after_days_since_last_tier_change_greater_than"], isZeroClear: true) : null;

    /// <summary>
    /// Returns why limits of a kind of data cannot be read, whatever event they count from.
    /// </summary>
    /// <param name="data">The kind.</param>
    /// <returns>The reasons.</returns>
    internal StateGap Gaps(LifecycleData data)
    {
        var gaps = Block(data).Gap;
        foreach (var track in LifecycleTrack.All)
        {
            gaps |= track.Data == data ? Limits(track).Gaps : StateGap.None;
        }

        return gaps;
    }

    /// <summary>
    /// Returns why the tiers of a kind of data cannot be read. The days since the last move only matter for tiers.
    /// </summary>
    /// <param name="data">The kind.</param>
    /// <returns>The reasons, with those of <see cref="Gaps"/>.</returns>
    internal StateGap TierGaps(LifecycleData data) => Gaps(data) | (LastTierChange(data)?.Gap ?? StateGap.None);

    /// <summary>
    /// Tells whether the rule deletes a kind of data, whatever event the days count from.
    /// </summary>
    /// <param name="data">The kind.</param>
    /// <returns><c>true</c> if it has such a limit.</returns>
    internal bool Deletes(LifecycleData data)
        => Array.Exists(LifecycleTrack.All, track => track.Data == data && Limits(track).Find(LifecycleAction.Delete) is not null);

    /// <summary>
    /// Reads the limits of a kind of data that count from an event.
    /// </summary>
    /// <param name="track">The kind of data and the event.</param>
    /// <returns>The limits; empty if the block cannot be read.</returns>
    private LifecycleLimits Read(LifecycleTrack track)
    {
        var limits = new LifecycleLimits();
        var block = Block(track.Data);
        if (block.Gap == StateGap.None && !block.IsEmpty)
        {
            // The cold tier came with the version of the provider that writes -1 for every limit that is not set.
            var isZeroClear = block.Names().Any(name => name.StartsWith("tier_to_cold_", StringComparison.Ordinal));
            for (var action = LifecycleAction.Cool; action <= LifecycleAction.Delete; action++)
            {
                limits.Add(LifecycleLimit.Read(action, block[track.Attribute(action)], isZeroClear));
            }
        }

        return limits;
    }
}
