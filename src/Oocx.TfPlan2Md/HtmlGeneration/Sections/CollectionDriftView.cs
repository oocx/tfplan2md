using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the drifted primitive collections of a resource, element by element.
/// </summary>
/// <remarks>
/// Related feature: docs/features/148 (collection drift).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Connects the collection drift model with the shared collection and value views.")]
internal static class CollectionDriftView
{
    /// <summary>
    /// Writes the drifted primitive collections of one resource.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="entry">The entry.</param>
    internal static void Write(HtmlReportContext context, CollectionDriftModel entry)
    {
        var html = context.Writer;
        var values = new DriftValues(context, entry.ResourceType, entry.Paths.SelectMany(ShownElements));
        DriftSection.StartEntry(html, "collection").Text("🌀\u00A0").Code(entry.ResourceType).Text(" ").Code(entry.Address);
        values.WriteResourceName(entry.Address);
        html.Text($" — {DriftListView.Count(entry.Paths.Count)} changed {DriftSection.Plural(entry.Paths.Count, "collection", "collections")}").End();
        html.Start("dl");
        foreach (var path in entry.Paths)
        {
            html.Start("dt").Code(path.Path).End();
            html.Start("dd");
            WriteCollection(context, values, path);
            html.End();
        }

        html.End();
        values.End();
        html.End();
    }

    /// <summary>
    /// Writes both sides of a drifted collection. When one side is masked, both are hidden, as in the markdown report.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="values">The entry's values.</param>
    /// <param name="path">The collection.</param>
    private static void WriteCollection(HtmlReportContext context, DriftValues values, CollectionDriftPath path)
    {
        var html = context.Writer;
        if (IsMasked(path.Collection))
        {
            ValueView.WriteScalar(html, CollectionElementText.SensitivePlaceholder, isSensitive: true);
            return;
        }

        var attribute = new AttributeChangeModel { Name = path.Path, Collection = path.Collection };
        html.Text("Before: ");
        ValueView.WriteCollection(html, attribute, beforeSide: true, withMarkers: true, (_, text) => values.Format(path.Path, text), context.Popovers, ports: null);
        html.Text("After: ");
        ValueView.WriteCollection(html, attribute, beforeSide: false, withMarkers: true, (_, text) => values.Format(path.Path, text), context.Popovers, ports: null);
    }

    /// <summary>
    /// Lists the visible elements of a drifted collection.
    /// </summary>
    /// <param name="path">The collection.</param>
    /// <returns>The path and text of each element that is not masked.</returns>
    private static IEnumerable<(string Path, string? Value)> ShownElements(CollectionDriftPath path)
        => IsMasked(path.Collection)
            ? []
            : path.Collection.Before.Concat(path.Collection.After)
                .Where(element => !element.IsMasked)
                .Select(element => (path.Path, (string?)CollectionElementText.Of(element, path.Collection.HasMixedKinds)));

    /// <summary>
    /// Returns whether a side of a collection is masked.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <returns><c>true</c> when nothing of it may be shown.</returns>
    private static bool IsMasked(CollectionChangeModel collection)
        => collection.BeforeState == CollectionState.Masked || collection.AfterState == CollectionState.Masked;
}
