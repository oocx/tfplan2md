using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using static Oocx.TfPlan2Md.MarkdownGeneration.Rendering.DriftSectionRenderer;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Rendering;

/// <summary>
/// Renders classified parent-collection drift: 🚩 entries for elements that need attention and 🔁 groups for elements
/// that managed child resources account for. The wording never asserts intent or a cause, because a child may
/// legitimately live in another root module.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 7).
/// </summary>
internal static class ClassifiedDriftRenderer
{
    /// <summary>
    /// The summary verdict of an entry that mixes elements that are not managed with elements that differ.
    /// </summary>
    private const string NeedReview = "need review";

    /// <summary>
    /// Renders one 🚩 entry: the parent's elements that are not managed in this state or differ from their child.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="entry">The attention entry.</param>
    internal static void RenderAttention(MarkdownWriter writer, CollectionAttentionDriftModel entry)
    {
        var count = entry.Elements.Count;
        var noun = entry.Kind == DriftCollectionKind.Members
            ? " " + Plural(count, "entry", "entries")
            : Plural(count, string.Empty, " elements");
        var child = FormatDriftCode(entry.ChildType);
        var verdict = Verdict(entry, child);
        var summary = $"🚩\u00A0{EncodeDriftText(entry.ParentType)} {FormatDriftCode(entry.ParentAddress)} — " +
            $"{count} {FormatDriftCode(entry.Collection)}{noun} {verdict}: {FormatDriftCodeList(entry.Elements.Select(element => element.Name))}";

        var mixed = string.Equals(verdict, NeedReview, StringComparison.Ordinal);
        writer.DetailsOpen(summary);
        writer.BlankLine();
        foreach (var element in entry.Elements)
        {
            writer.Paragraph($"- {Marker(element.Change)}\u00A0{FormatDriftCode(element.Path)}{AttentionSuffix(element, child, mixed)}");
            foreach (var attribute in element.Attributes)
            {
                // An empty value would otherwise leave a trailing space (markdownlint MD009).
                writer.Paragraph($"  - {FormatDriftCode(attribute.RelativeName)}: {AttributeValues(element.Change, attribute)}{ManagedAnnotation(attribute)}".TrimEnd());
            }
        }

        writer.BlankLine();
        writer.DetailsClose();
    }

    /// <summary>
    /// Renders one 🔁 group: every parent of one type and collection with the elements managed children account for.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="group">The matched group.</param>
    internal static void RenderMatched(MarkdownWriter writer, MatchedCollectionDriftModel group)
    {
        var count = group.Parents.Count;
        var child = FormatDriftCode(group.ChildType);
        writer.DetailsOpen($"🔁\u00A0{count} {EncodeDriftText(group.ParentType)} {Plural(count, "resource", "resources")} — " +
            $"{FormatDriftCode(group.Collection)} drift matches managed {child} resources");
        writer.BlankLine();
        foreach (var parent in group.Parents)
        {
            var elements = parent.Elements.Select(element => element.ChildAddress is null
                ? $"{Marker(element.Change)}\u00A0{FormatDriftCode(element.Name)} (no {child} manages it any more)"
                : $"{Marker(element.Change)}\u00A0{FormatDriftCode(element.Name)} ({FormatDriftCode(element.ChildAddress)})");
            writer.Paragraph($"- {FormatDriftCode(parent.Address)}: {string.Join(", ", elements)}");
        }

        writer.BlankLine();
        writer.DetailsClose();
    }

    /// <summary>
    /// Returns the summary verdict: every element not managed, every element differing, or a mix that needs review.
    /// </summary>
    private static string Verdict(CollectionAttentionDriftModel entry, string child)
    {
        if (entry.Elements.All(element => element.Class == DriftElementClass.NotManaged))
        {
            return $"not managed by any {child} in this state";
        }

        return entry.Elements.All(element => element.Class == DriftElementClass.Differs)
            ? Plural(entry.Elements.Count, $"differs from its managed {child}", $"differ from their managed {child} resources")
            : NeedReview;
    }

    /// <summary>
    /// Returns the element change marker, as the named-element groups of Feature 158 use them.
    /// </summary>
    private static string Marker(DriftElementChange change) => change switch
    {
        DriftElementChange.Added => ActionIcons.Add,
        DriftElementChange.Removed => ActionIcons.Delete,
        _ => ActionIcons.Update
    };

    /// <summary>
    /// Returns the text after an element in a 🚩 entry that says why it needs attention, where the summary does not.
    /// </summary>
    private static string AttentionSuffix(ClassifiedDriftElement element, string child, bool mixed) => (element.Class, element.Change) switch
    {
        (DriftElementClass.Differs, DriftElementChange.Removed) => $" — removed, but still managed by {FormatDriftCode(element.ChildAddress)}",
        (DriftElementClass.Differs, _) => $" — differs from managed {FormatDriftCode(element.ChildAddress)}",
        (DriftElementClass.NotManaged, DriftElementChange.Removed) => $" — removed; not managed by any {child} in this state",
        (DriftElementClass.NotManaged, _) when mixed => $" — not managed by any {child} in this state",
        _ => string.Empty
    };

    /// <summary>
    /// Formats an attribute's values: the after value of an added element, the before value of a removed element, and
    /// Before → After of a changed element.
    /// </summary>
    private static string AttributeValues(DriftElementChange change, DriftAttributeLine attribute) => change switch
    {
        DriftElementChange.Added => FormatDriftCode(attribute.After),
        DriftElementChange.Removed => FormatDriftCode(attribute.Before),
        _ => $"{FormatDriftCode(attribute.Before)} → {FormatDriftCode(attribute.After)}"
    };

    /// <summary>
    /// Returns the managed resource's value, or that it lacks the attribute or a value, for an attribute the child does
    /// not account for.
    /// </summary>
    private static string ManagedAnnotation(DriftAttributeLine attribute) => attribute switch
    {
        { ManagedLacksAttribute: true } => $" (managed resource has no {FormatDriftCode(attribute.RelativeName)})",
        { Differs: true, ManagedValue: null or "" } => " (managed resource has no value)",
        { Differs: true } => $" (managed resource has {FormatDriftCode(attribute.ManagedValue)})",
        _ => string.Empty
    };
}
