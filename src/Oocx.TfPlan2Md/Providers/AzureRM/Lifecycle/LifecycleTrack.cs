namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// A kind of data together with the event from which its limits count.
/// </summary>
/// <param name="data">The kind of data.</param>
/// <param name="clock">The event.</param>
/// <param name="attributes">The attributes for the cool, the cold and the archive tier and for the deletion.</param>
/// <remarks>
/// Source of the attribute names, checked on 2026-12-26: the documentation and the schema of
/// <c>azurerm_storage_management_policy</c> in the versions 2.99, 3.x and 4.x of the provider.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9).
/// </remarks>
internal sealed class LifecycleTrack(LifecycleData data, LifecycleClock clock, params string[] attributes)
{
    /// <summary>Gets everything that a rule can have limits for.</summary>
    internal static LifecycleTrack[] All { get; } =
    [
        Current(LifecycleClock.Modification, "modification"),
        Current(LifecycleClock.LastAccess, "last_access_time"),
        Current(LifecycleClock.Creation, "creation"),
        SinceCreation(LifecycleData.Snapshots, "delete_after_days_since_creation_greater_than"),
        SinceCreation(LifecycleData.Versions, "delete_after_days_since_creation"),
    ];

    /// <summary>Gets the kind of data.</summary>
    internal LifecycleData Data { get; } = data;

    /// <summary>Gets the event.</summary>
    internal LifecycleClock Clock { get; } = clock;

    /// <summary>
    /// Returns the attribute with the limit for an action.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The name.</returns>
    internal string Attribute(LifecycleAction action) => attributes[action - LifecycleAction.Cool];

    /// <summary>
    /// Creates a track for current data.
    /// </summary>
    /// <param name="clock">The event.</param>
    /// <param name="since">The event in the names.</param>
    /// <returns>The track.</returns>
    private static LifecycleTrack Current(LifecycleClock clock, string since) => new(
        LifecycleData.Current,
        clock,
        $"tier_to_cool_after_days_since_{since}_greater_than",
        $"tier_to_cold_after_days_since_{since}_greater_than",
        $"tier_to_archive_after_days_since_{since}_greater_than",
        $"delete_after_days_since_{since}_greater_than");

    /// <summary>
    /// Creates a track for snapshots or earlier versions, which always count from their creation.
    /// </summary>
    /// <param name="data">The kind of data.</param>
    /// <param name="deletion">The attribute for the deletion.</param>
    /// <returns>The track.</returns>
    private static LifecycleTrack SinceCreation(LifecycleData data, string deletion) => new(
        data,
        LifecycleClock.Creation,
        "change_tier_to_cool_after_days_since_creation",
        "tier_to_cold_after_days_since_creation_greater_than",
        "change_tier_to_archive_after_days_since_creation",
        deletion);
}
