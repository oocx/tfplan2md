using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.Shared.ConditionalAccess;

/// <summary>
/// A line of the flow.
/// </summary>
/// <param name="Label">What the value is; empty if its name says it.</param>
/// <param name="Words">The text of a fixed value, or <c>null</c> to show <paramref name="Value"/> as the report does elsewhere.</param>
/// <param name="Value">The value in the plan.</param>
/// <param name="Path">The attribute path, by which the report finds the name of an ID.</param>
/// <param name="Gap">Why the value cannot be read.</param>
/// <param name="IsElement">Whether it is an element of a list, and not a whole setting that cannot be read.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 8).
/// </remarks>
internal sealed record PolicyItem(string Label, string? Words, string Value, string Path, StateGap Gap = StateGap.None, bool IsElement = true)
{
    /// <summary>Gets the address of the resource that will give the value, or <c>null</c> if the plan does not prove one.</summary>
    internal string? Source { get; init; }

    /// <summary>Gets what the change does with it.</summary>
    internal PolicyMark Mark { get; init; }

    /// <summary>
    /// Tells whether two items say the same. The path differs when a list has another order.
    /// </summary>
    /// <param name="other">The other item.</param>
    /// <returns><c>true</c> if they do.</returns>
    internal bool SaysTheSameAs(PolicyItem other) => (Label, Words, Value, Gap) == (other.Label, other.Words, other.Value, other.Gap);
}

/// <summary>
/// Says on which side of the change an item is.
/// </summary>
internal enum PolicyMark
{
    /// <summary>The item is not marked: it stays, or the policy is new or destroyed as a whole.</summary>
    None,

    /// <summary>The item is new.</summary>
    Added,

    /// <summary>The item is removed.</summary>
    Removed,

    /// <summary>The item is in the state before the change, and it cannot be told whether it stays.</summary>
    Earlier,
}

/// <summary>
/// The items of a setting on both sides of a change.
/// </summary>
/// <param name="before">The items before the change.</param>
/// <param name="after">The items after the change.</param>
/// <param name="hasBothSides">Whether the policy exists on both sides.</param>
internal sealed class PolicyItems(List<PolicyItem> before, List<PolicyItem> after, bool hasBothSides)
{
    /// <summary>Gets the items before the change.</summary>
    internal List<PolicyItem> Before { get; } = before;

    /// <summary>Gets the items after the change.</summary>
    internal List<PolicyItem> After { get; } = after;

    /// <summary>Gets a value indicating whether the policy exists on both sides.</summary>
    internal bool HasBothSides { get; } = hasBothSides;

    /// <summary>
    /// Gets a value indicating whether the policy exists on both sides and every value can be read, so that the values can
    /// be compared.
    /// </summary>
    internal bool AreComparable => HasBothSides && !Has(Before, onlyHidden: false) && !Has(After, onlyHidden: false);

    /// <summary>
    /// Returns the values that are only there after the change. A new element that is known only after apply is one of
    /// them, because no known element has gone in exchange for a name.
    /// </summary>
    /// <returns>The values; empty if they cannot be compared.</returns>
    internal List<PolicyItem> Added()
        => HasBothSides && !Has(Before, onlyHidden: true) && !Has(After, onlyHidden: true) ? After.FindAll(item => item.IsElement && !Before.Exists(item.SaysTheSameAs)) : [];

    /// <summary>
    /// Returns the values that are only there before the change.
    /// </summary>
    /// <returns>The values; empty if they cannot be compared.</returns>
    internal List<PolicyItem> Removed() => AreComparable ? Before.FindAll(item => !After.Exists(item.SaysTheSameAs)) : [];

    /// <summary>
    /// Returns every value once, with what the change does with it.
    /// </summary>
    /// <returns>The values before the change, then the new ones.</returns>
    internal List<PolicyItem> Marked()
    {
        var added = Added();
        var gone = AreComparable ? PolicyMark.Removed : PolicyMark.Earlier;
        var rest = new List<PolicyItem>(After);
        var marked = new List<PolicyItem>();
        foreach (var item in Before)
        {
            var same = rest.FindIndex(item.SaysTheSameAs);
            if (same >= 0)
            {
                marked.Add(rest[same]);
                rest.RemoveAt(same);
            }
            else
            {
                marked.Add(HasBothSides ? item with { Mark = gone } : item);
            }
        }

        rest.ForEach(item => marked.Add(added.Exists(other => ReferenceEquals(other, item)) ? item with { Mark = PolicyMark.Added } : item));
        return marked;
    }

    /// <summary>
    /// Tells whether there is a value that cannot be read.
    /// </summary>
    /// <param name="items">The values.</param>
    /// <param name="onlyHidden">Whether a value that is known only after apply does not count.</param>
    /// <returns><c>true</c> if there is one.</returns>
    private static bool Has(List<PolicyItem> items, bool onlyHidden)
        => items.Exists(item => item.Gap != StateGap.None && !(onlyHidden && item.Gap == StateGap.Unknown));
}
