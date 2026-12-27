namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// What a rule does with data. The order is from warm to cold; of several actions that apply, Azure takes the last one,
/// because it is the cheapest.
/// </summary>
internal enum LifecycleAction
{
    /// <summary>Nothing yet. The plan may not say in which tier the data starts.</summary>
    Start,

    /// <summary>Move to the cool tier.</summary>
    Cool,

    /// <summary>Move to the cold tier.</summary>
    Cold,

    /// <summary>Move to the archive tier.</summary>
    Archive,

    /// <summary>Delete.</summary>
    Delete,
}

/// <summary>
/// The kinds of data with limits of their own.
/// </summary>
internal enum LifecycleData
{
    /// <summary>The current version of a blob.</summary>
    Current,

    /// <summary>Snapshots.</summary>
    Snapshots,

    /// <summary>Earlier versions.</summary>
    Versions,
}

/// <summary>
/// The events from which a limit counts its days. Days since different events cannot be compared.
/// </summary>
internal enum LifecycleClock
{
    /// <summary>The last change of the data.</summary>
    Modification,

    /// <summary>The last access to the data.</summary>
    LastAccess,

    /// <summary>The creation of the data.</summary>
    Creation,
}

/// <summary>
/// The words for the terms of a lifecycle.
/// </summary>
/// <remarks>
/// Sources, checked on 2026-12-26: https://learn.microsoft.com/azure/storage/blobs/lifecycle-management-policy-structure
/// (order of the actions, meaning of the days) and
/// https://learn.microsoft.com/azure/storage/blobs/access-tiers-overview (minimum days).
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </remarks>
internal static class LifecycleTerms
{
    /// <summary>
    /// Returns the name of a tier.
    /// </summary>
    /// <param name="action">The action that moves data there.</param>
    /// <returns>The name.</returns>
    internal static string Tier(LifecycleAction action) => action switch
    {
        LifecycleAction.Cool => "Cool",
        LifecycleAction.Cold => "Cold",
        LifecycleAction.Archive => "Archive",
        _ => "Start",
    };

    /// <summary>
    /// Returns what an action does with data.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The words.</returns>
    internal static string Does(LifecycleAction action) => action == LifecycleAction.Delete ? "delete" : Tier(action).ToLowerInvariant() + " tier";

    /// <summary>
    /// Returns the days that data has to stay in a tier to avoid a fee.
    /// </summary>
    /// <param name="action">The action that moves data there.</param>
    /// <returns>The days; 0 for a tier without a minimum.</returns>
    internal static int MinimumDays(LifecycleAction action) => action switch
    {
        LifecycleAction.Cool => 30,
        LifecycleAction.Cold => 90,
        LifecycleAction.Archive => 180,
        _ => 0,
    };

    /// <summary>
    /// Returns the name of a kind of data.
    /// </summary>
    /// <param name="data">The kind.</param>
    /// <returns>The name.</returns>
    internal static string Data(LifecycleData data) => data switch
    {
        LifecycleData.Snapshots => "snapshots",
        LifecycleData.Versions => "earlier versions",
        _ => "current data",
    };

    /// <summary>
    /// Returns the event from which the days count.
    /// </summary>
    /// <param name="clock">The event.</param>
    /// <returns>The words.</returns>
    internal static string Clock(LifecycleClock clock) => clock switch
    {
        LifecycleClock.LastAccess => "last access",
        LifecycleClock.Creation => "creation",
        _ => "last change",
    };

    /// <summary>
    /// Returns the event with the article that a sentence needs.
    /// </summary>
    /// <param name="clock">The event.</param>
    /// <returns>The words.</returns>
    internal static string Event(LifecycleClock clock) => clock == LifecycleClock.Creation ? Clock(clock) : "the " + Clock(clock);

    /// <summary>
    /// Returns a number of days.
    /// </summary>
    /// <param name="days">The number.</param>
    /// <returns>The words.</returns>
    internal static string Days(int days) => days == 1 ? "1 day" : HtmlGeneration.HtmlWriterExtensions.Number(days) + " days";
}
