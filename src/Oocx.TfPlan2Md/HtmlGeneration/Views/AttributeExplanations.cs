using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Explains the values of one attribute.
/// </summary>
/// <param name="Popovers">The explanations of the report.</param>
/// <param name="ResourceType">The Terraform type of the resource.</param>
/// <param name="Path">The attribute path.</param>
internal sealed record AttributeExplanations(ExplanationPopovers Popovers, string ResourceType, string Path)
{
    /// <summary>
    /// Finds the explanation of a shown value.
    /// </summary>
    /// <param name="value">The value, never a masked one.</param>
    /// <param name="other">The value on the other side, or <c>null</c>.</param>
    /// <param name="beforeSide">Whether <paramref name="value"/> is the value before the change.</param>
    /// <returns>The explanation, or <c>null</c>.</returns>
    internal ValueExplanation? Find(string? value, string? other = null, bool beforeSide = false)
        => Popovers.Find(ResourceType, Path, value, other, beforeSide);

    /// <summary>
    /// Returns what explains the elements of a collection. Only one removed and one added element are clearly the two
    /// sides of one change, so only these are compared.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="beforeSide">Whether the elements belong to the value before the change.</param>
    /// <param name="compare">Whether the table shows both sides.</param>
    /// <returns>Returns the explanation of a visible element, or <c>null</c>.</returns>
    internal Func<CollectionElementModel, ValueExplanation?> ForElements(CollectionChangeModel collection, bool beforeSide, bool compare)
    {
        var other = compare && SingleChanged(collection, beforeSide) is not null ? SingleChanged(collection, !beforeSide) : null;
        return element => Find(
            CollectionElementText.Of(element, collection.HasMixedKinds),
            element.Status is CollectionElementStatus.Removed or CollectionElementStatus.Added ? other : null,
            beforeSide);
    }

    /// <summary>
    /// Returns the only element of a side that the change removes or adds.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="beforeSide">Whether to look at the removed elements.</param>
    /// <returns>The element's text, or <c>null</c> when it is masked or not the only one.</returns>
    private static string? SingleChanged(CollectionChangeModel collection, bool beforeSide)
    {
        var changed = (beforeSide ? collection.Before : collection.After)
            .Where(element => element.Status is CollectionElementStatus.Removed or CollectionElementStatus.Added).Take(2).ToList();
        return changed is [{ IsMasked: false } element] ? CollectionElementText.Of(element, collection.HasMixedKinds) : null;
    }
}
