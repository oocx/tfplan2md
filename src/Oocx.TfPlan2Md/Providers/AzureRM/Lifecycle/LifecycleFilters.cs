using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Lifecycle;

/// <summary>
/// Compares which data a rule applies to before and after a change.
/// </summary>
/// <remarks>
/// Data must match all filters: one of the blob types, one of the prefixes and every index tag condition. A filter that is not
/// set matches everything, and prefixes are case-sensitive.
/// Sources, checked on 2026-12-26: https://learn.microsoft.com/azure/storage/blobs/lifecycle-management-policy-structure, and for
/// the conditions https://learn.microsoft.com/azure/storage/blobs/storage-manage-find-blobs.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 9, review notes).
/// </remarks>
internal static class LifecycleFilters
{
    /// <summary>
    /// Tells whether a rule certainly applies to data after the change that it did not apply to before.
    /// </summary>
    /// <param name="before">The filters before the change.</param>
    /// <param name="after">The filters after the change.</param>
    /// <returns><c>true</c> if it does; <c>false</c> also if a part of the filters cannot be read or is not understood.</returns>
    internal static bool AddData(StateNode before, StateNode after)
    {
        if (!IsClear(before) || !IsClear(after))
        {
            return false;
        }

        var types = (Before: Values(before["blob_types"]), After: Values(after["blob_types"]));
        var prefixes = (Before: Values(before["prefix_match"]), After: Values(after["prefix_match"]));
        var tags = (Before: Tags(before), After: Tags(after));
        if (types.Before is null || types.After is null || prefixes.Before is null || prefixes.After is null || tags.Before is null || tags.After is null)
        {
            return false;
        }

        return Adds(types.Before, types.After, isPrefix: false)
            || Adds(prefixes.Before, prefixes.After, isPrefix: true)
            || tags.Before.Exists(condition => !tags.After.Contains(condition));
    }

    /// <summary>
    /// Tells whether the filters can be read and have the usual form.
    /// </summary>
    /// <param name="filters">The filters.</param>
    /// <returns><c>true</c> if they do.</returns>
    private static bool IsClear(StateNode filters)
        => filters.IsReadable() && filters.Text is null && filters.Items() is [] or [{ Text: null }];

    /// <summary>
    /// Tells whether a list of alternatives matches something that the old list did not match. An empty list matches everything.
    /// </summary>
    /// <param name="before">The old list.</param>
    /// <param name="after">The new list.</param>
    /// <param name="isPrefix">Whether a value matches everything that starts with it.</param>
    /// <returns><c>true</c> if it does.</returns>
    private static bool Adds(List<string> before, List<string> after, bool isPrefix)
        => before.Count > 0
            && (after.Count == 0 || after.Exists(added => !before.Exists(old => isPrefix ? added.StartsWith(old, StringComparison.Ordinal) : added == old)));

    /// <summary>
    /// Reads a list of alternatives.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <returns>The values; empty if they match everything, <c>null</c> if one is not understood.</returns>
    private static List<string>? Values(StateNode list)
    {
        var items = list.Items();
        if (items.Any(item => item.IsEmpty))
        {
            return [];
        }

        return items.All(item => item.Text is not null) ? [.. items.Select(item => item.Text!)] : null;
    }

    /// <summary>
    /// Reads the index tag conditions.
    /// </summary>
    /// <param name="filters">The filters.</param>
    /// <returns>One text for each condition, or <c>null</c> if one is not understood.</returns>
    private static List<string>? Tags(StateNode filters)
    {
        var tags = filters["match_blob_index_tag"].Filled();
        return tags.TrueForAll(tag => tag["name"].Text is not null && tag["value"].Text is not null)
            ? tags.ConvertAll(tag => $"{tag["name"].Text}\n{tag["operation"].Text ?? "=="}\n{tag["value"].Text}")
            : null;
    }
}
