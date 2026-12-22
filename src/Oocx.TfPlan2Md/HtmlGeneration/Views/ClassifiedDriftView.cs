using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration.Sections;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes parent-collection drift classified against managed child resources: entries that need attention, and groups
/// that managed children account for. Worded like the markdown report.
/// </summary>
/// <remarks>
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §1).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes both kinds of classified drift with the shared drift models and value views.")]
internal static class ClassifiedDriftView
{
    /// <summary>
    /// Writes an attention entry: drifted elements not managed in this state, or differing from their managed child.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="entry">The entry.</param>
    internal static void WriteAttention(HtmlReportContext context, CollectionAttentionDriftModel entry)
    {
        var html = context.Writer;
        var values = new DriftValues(context, entry.ParentType, entry.Elements.SelectMany(element => ShownValues(entry.Collection, element)));
        var count = entry.Elements.Count;
        var noun = entry.Kind == DriftCollectionKind.Members ? DriftSection.Plural(count, " entry", " entries") : DriftSection.Plural(count, string.Empty, " elements");
        var verdict = Verdict(entry);
        DriftSection.StartEntry(html, "attention").Text("🚩\u00A0").Code(entry.ParentType).Text(" ").Code(entry.ParentAddress);
        values.WriteResourceName(entry.ParentAddress);
        html.Text($" — {count.ToString(CultureInfo.InvariantCulture)} ").Code(entry.Collection).Text($"{noun} {verdict}").End();
        html.Start("ul");
        foreach (var element in entry.Elements)
        {
            html.Start("li").Text(Marker(element.Change) + "\u00A0");
            values.Write(entry.Collection, element.Path);
            html.Text(AttentionSuffix(element, entry.ChildType, verdict == NeedReview));
            if (element.Attributes.Count > 0)
            {
                html.Start("ul");
                foreach (var attribute in element.Attributes)
                {
                    WriteAttribute(html, element.Change, attribute, value => values.Write(AttributePath(entry.Collection, attribute), value));
                }

                html.End();
            }

            html.End();
        }

        html.End();
        values.End();
        html.End();
    }

    /// <summary>
    /// Lists the values an attention entry shows for an element: its own name and its drifted attributes.
    /// </summary>
    /// <param name="collection">The drifted collection.</param>
    /// <param name="element">The element.</param>
    /// <returns>The attribute paths and values.</returns>
    private static IEnumerable<(string Path, string? Value)> ShownValues(string collection, ClassifiedDriftElement element)
        => element.Attributes
            .SelectMany(attribute => new[] { (AttributePath(collection, attribute), element.Change == DriftElementChange.Added ? null : attribute.Before), (AttributePath(collection, attribute), element.Change == DriftElementChange.Removed ? null : attribute.After) })
            .Prepend((collection, element.Path));

    /// <summary>
    /// Returns the path of an element's attribute, which selects how its identifiers resolve.
    /// </summary>
    /// <param name="collection">The drifted collection.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The path.</returns>
    private static string AttributePath(string collection, DriftAttributeLine attribute) => collection + "." + attribute.RelativeName;

    /// <summary>
    /// Writes a group of parent-collection drift that managed child resources account for.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The group.</param>
    internal static void WriteMatched(HtmlReportContext context, MatchedCollectionDriftModel group)
    {
        var html = context.Writer;
        var values = new DriftValues(context, group.ParentType, group.Parents.SelectMany(parent => parent.Elements).Select(element => (group.Collection, (string?)element.Name)));
        var count = group.Parents.Count;
        DriftSection.StartEntry(html, "matched").Text($"🔁\u00A0{count.ToString(CultureInfo.InvariantCulture)} ").Code(group.ParentType)
            .Text(DriftSection.Plural(count, " resource — ", " resources — ")).Code(group.Collection).Text(" drift matches managed ").Code(group.ChildType)
            .Text(" resources").End();
        html.Start("ul");
        foreach (var parent in group.Parents)
        {
            html.Start("li").Code(parent.Address).Text(": ");
            for (var index = 0; index < parent.Elements.Count; index++)
            {
                var element = parent.Elements[index];
                html.Text((index == 0 ? string.Empty : ", ") + Marker(element.Change) + "\u00A0");
                values.Write(group.Collection, element.Name);
                if (element.ChildAddress is null)
                {
                    html.Text(" (no ").Code(group.ChildType).Text(" manages it any more)");
                }
                else
                {
                    html.Text(" (").Code(element.ChildAddress).Text(")");
                }
            }

            html.End();
        }

        html.End();
        values.End();
        html.End();
    }

    /// <summary>The verdict of an attention entry whose elements are of mixed classes.</summary>
    private const string NeedReview = "need review";

    /// <summary>
    /// Writes one drifted attribute of an element, with the managed child's value where it differs.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">How the element changed.</param>
    /// <param name="attribute">The attribute line.</param>
    /// <param name="writeValue">Writes a value of the attribute.</param>
    private static void WriteAttribute(HtmlWriter html, DriftElementChange change, DriftAttributeLine attribute, Action<string?> writeValue)
    {
        html.Start("li").Code(attribute.RelativeName).Text(": ");
        if (change == DriftElementChange.Added)
        {
            writeValue(attribute.After);
        }
        else if (change == DriftElementChange.Removed)
        {
            writeValue(attribute.Before);
        }
        else
        {
            writeValue(attribute.Before);
            html.Text(" → ");
            writeValue(attribute.After);
        }

        if (attribute.ManagedLacksAttribute)
        {
            html.Text(" (managed resource has no ").Code(attribute.RelativeName).Text(")");
        }
        else if (attribute.Differs && string.IsNullOrEmpty(attribute.ManagedValue))
        {
            html.Text(" (managed resource has no value)");
        }
        else if (attribute.Differs)
        {
            html.Text(" (managed resource has ").Code(attribute.ManagedValue!).Text(")");
        }

        html.End();
    }

    /// <summary>
    /// Returns the verdict of an attention entry.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The verdict text.</returns>
    private static string Verdict(CollectionAttentionDriftModel entry)
    {
        if (entry.Elements.All(element => element.Class == DriftElementClass.NotManaged))
        {
            return $"not managed by any {entry.ChildType} in this state";
        }

        return entry.Elements.All(element => element.Class == DriftElementClass.Differs)
            ? DriftSection.Plural(entry.Elements.Count, $"differs from its managed {entry.ChildType}", $"differ from their managed {entry.ChildType} resources")
            : NeedReview;
    }

    /// <summary>
    /// Returns the marker of an element change.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <returns>The marker.</returns>
    private static string Marker(DriftElementChange change) => change switch
    {
        DriftElementChange.Added => ActionIcons.Add,
        DriftElementChange.Removed => ActionIcons.Delete,
        _ => ActionIcons.Update,
    };

    /// <summary>
    /// Returns the explanation after an attention element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="childType">The child resource type.</param>
    /// <param name="mixed">Whether the entry mixes classes.</param>
    /// <returns>The text, possibly empty.</returns>
    private static string AttentionSuffix(ClassifiedDriftElement element, string childType, bool mixed) => (element.Class, element.Change) switch
    {
        (DriftElementClass.Differs, DriftElementChange.Removed) => $" — removed, but still managed by {element.ChildAddress}",
        (DriftElementClass.Differs, _) => $" — differs from managed {element.ChildAddress}",
        (DriftElementClass.NotManaged, DriftElementChange.Removed) => $" — removed; not managed by any {childType} in this state",
        (DriftElementClass.NotManaged, _) when mixed => $" — not managed by any {childType} in this state",
        _ => string.Empty,
    };
}
