using System.Globalization;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// The number of days after which a rule does something.
/// </summary>
/// <param name="action">What it does.</param>
/// <param name="days">The days, or <c>null</c> if the plan does not say it clearly.</param>
/// <param name="gap">Why the days cannot be read.</param>
/// <param name="text">The days as the table shows them.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </remarks>
internal sealed class LifecycleLimit(LifecycleAction action, int? days, StateGap gap, string text)
{
    /// <summary>Gets what it does.</summary>
    internal LifecycleAction Action { get; } = action;

    /// <summary>Gets the days, or <c>null</c> if the plan does not say it clearly.</summary>
    internal int? Days { get; } = days;

    /// <summary>Gets why the days cannot be read.</summary>
    internal StateGap Gap { get; } = gap;

    /// <summary>Gets the days as the table shows them.</summary>
    internal string Text { get; } = text;

    /// <summary>
    /// Reads a limit.
    /// </summary>
    /// <param name="action">What it does.</param>
    /// <param name="node">The attribute.</param>
    /// <param name="isZeroClear">
    /// Whether 0 means zero days. The azurerm provider writes -1 for a limit that is not set, since version 3.20. Before,
    /// some limits had 0 for both, and the plan does not tell which one it is.
    /// </param>
    /// <returns>The limit, or <c>null</c> if it is not set.</returns>
    /// <remarks>
    /// Source, checked on 2026-12-26: the schema of <c>azurerm_storage_management_policy</c> in the versions 2.99, 3.0,
    /// 3.20, 3.40, 3.117 and 4.x of the provider.
    /// </remarks>
    internal static LifecycleLimit? Read(LifecycleAction action, StateNode node, bool isZeroClear)
    {
        if (node.IsEmpty || node.Text == "-1")
        {
            return null;
        }

        if (int.TryParse(node.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return number == 0 && !isZeroClear
                ? new LifecycleLimit(action, null, StateGap.Unexpected, "0 days or not set")
                : new LifecycleLimit(action, number, StateGap.None, LifecycleTerms.Days(number));
        }

        return new LifecycleLimit(action, null, node.Gap == StateGap.None ? StateGap.Unexpected : node.Gap, node.Shown("Not understood"));
    }
}

/// <summary>
/// A time that data stays in a tier.
/// </summary>
/// <param name="tier">The action that moves data there.</param>
/// <param name="from">The first day.</param>
/// <param name="to">The day on which it leaves, or <c>null</c> if it stays.</param>
internal sealed class LifecycleStay(LifecycleAction tier, int from, int? to)
{
    /// <summary>Gets the action that moves data there.</summary>
    internal LifecycleAction Tier { get; } = tier;

    /// <summary>Gets the first day.</summary>
    internal int From { get; } = from;

    /// <summary>Gets the day on which it leaves, or <c>null</c> if it stays.</summary>
    internal int? To { get; } = to;
}

/// <summary>
/// The limits of one kind of data that count from the same event, on one side of a change.
/// </summary>
internal sealed class LifecycleLimits
{
    /// <summary>The limits by action.</summary>
    private readonly LifecycleLimit?[] _limits = new LifecycleLimit?[(int)LifecycleAction.Delete + 1];

    /// <summary>Gets a value indicating whether there is no limit.</summary>
    internal bool IsEmpty { get; private set; } = true;

    /// <summary>Gets why some limits cannot be read. If there is a reason, the stays are not certain.</summary>
    internal StateGap Gaps { get; private set; }

    /// <summary>
    /// Adds a limit.
    /// </summary>
    /// <param name="limit">The limit, or <c>null</c> if it is not set.</param>
    internal void Add(LifecycleLimit? limit)
    {
        if (limit is not null)
        {
            _limits[(int)limit.Action] = limit;
            Gaps |= limit.Gap;
            IsEmpty = false;
        }
    }

    /// <summary>
    /// Finds a limit.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The limit, or <c>null</c> if it is not set.</returns>
    internal LifecycleLimit? Find(LifecycleAction action) => _limits[(int)action];

    /// <summary>
    /// Calculates how long data stays where. When several actions apply, Azure takes the cheapest one, which is the
    /// deletion, then the colder tier. So data never goes back to a warmer tier, and a limit after a colder one has no
    /// effect.
    /// </summary>
    /// <returns>The stays; empty if a limit cannot be read.</returns>
    internal List<LifecycleStay> Stays()
    {
        var stays = new List<LifecycleStay>();
        if (Gaps != StateGap.None)
        {
            return stays;
        }

        int? end = null;
        for (var action = LifecycleAction.Delete; action > LifecycleAction.Start; action--)
        {
            if (Find(action)?.Days is not { } days || days >= end)
            {
                continue;
            }

            if (action != LifecycleAction.Delete)
            {
                stays.Insert(0, new LifecycleStay(action, days, end));
            }

            end = days;
        }

        if (end != 0)
        {
            stays.Insert(0, new LifecycleStay(LifecycleAction.Start, 0, end));
        }

        return stays;
    }

    /// <summary>
    /// Tells whether data reaches a limit before a colder tier or its deletion.
    /// </summary>
    /// <param name="limit">The limit.</param>
    /// <returns><c>false</c> if the limit has no effect.</returns>
    internal bool IsReached(LifecycleLimit limit)
    {
        for (var action = limit.Action + 1; action <= LifecycleAction.Delete; action++)
        {
            if (Gaps == StateGap.None && Find(action)?.Days <= limit.Days)
            {
                return false;
            }
        }

        return true;
    }
}
