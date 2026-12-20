using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Lists the attribute values the HTML report shows for a resource, on the attribute paths they are formatted with.
/// </summary>
/// <remarks>
/// The value formatter decides same-name collisions on them before the resource is written (feature 147).
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, identities).
/// </remarks>
internal static class ShownValues
{
    /// <summary>
    /// Returns the attribute path and value a visible collection element is formatted with.
    /// </summary>
    /// <param name="row">The row with a collection.</param>
    /// <param name="element">The element.</param>
    /// <param name="text">The element text.</param>
    /// <returns>The path and value, or <c>null</c> when the element is shown as it is.</returns>
    internal static KeyValuePair<string, string>? ElementValue(AttributeChangeModel row, CollectionElementModel element, string text)
    {
        if (element.Status == CollectionElementStatus.Unknown)
        {
            return element.Value is { } unknown ? new KeyValuePair<string, string>(row.SourcePath, unknown) : null;
        }

        return string.IsNullOrWhiteSpace(element.Value)
            ? null
            : new KeyValuePair<string, string>($"{row.SourcePath}[{element.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)}]", text);
    }

    /// <summary>
    /// Returns the attribute values the report shows for a resource, before and after, without masked ones.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="isMasked">Whether a row's value is hidden.</param>
    /// <returns>The attribute paths and values.</returns>
    internal static List<KeyValuePair<string, string>> Of(ResourceChangeModel change, Func<AttributeChangeModel, bool> isMasked)
    {
        var shown = new List<KeyValuePair<string, string>>();
        foreach (var row in change.AttributeChanges.Where(row => !isMasked(row)))
        {
            if (row.Collection is { } collection)
            {
                // Elements are formatted one by one, on the paths the collection view uses.
                shown.AddRange(collection.Before.Concat(collection.After)
                    .Where(element => !element.IsMasked)
                    .Select(element => ElementValue(row, element, CollectionElementText.Of(element, collection.HasMixedKinds)))
                    .OfType<KeyValuePair<string, string>>());
                continue;
            }

            foreach (var value in new[] { row.Before, row.After })
            {
                if (!string.IsNullOrWhiteSpace(value) && !HtmlValues.IsPlaceholder(value))
                {
                    shown.Add(new KeyValuePair<string, string>(row.SourcePath, value));
                }
            }
        }

        return shown;
    }
}
