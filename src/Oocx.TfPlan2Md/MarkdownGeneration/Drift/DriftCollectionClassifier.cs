using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting.Drift;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// The result of classifying parent-collection drift.
/// </summary>
/// <param name="Remaining">The drift resources without the consumed collection rows.</param>
/// <param name="Attention">Entries for elements that need attention, ordered by parent type, address, collection.</param>
/// <param name="Matched">Groups of elements that managed children account for, ordered by parent type, collection.</param>
internal sealed record DriftClassification(
    IReadOnlyList<DriftResource> Remaining,
    IReadOnlyList<CollectionAttentionDriftModel> Attention,
    IReadOnlyList<MatchedCollectionDriftModel> Matched);

/// <summary>
/// Classifies drift on parent collections that trail their managed child resources (#683). For every drifted parent of
/// a relationship with <see cref="ParentChildRelationship.DriftMatching"/>, each changed element is classified as
/// matching a managed child, not managed in this state, or differing from its managed child. When at least one element
/// of a parent's collection is classified, every remaining row under that collection is consumed, so an element is
/// never shown twice. The parent's other attributes and the children's own drift are never touched.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "Classification composes the relationship registry, the prior state index and the drift models by design; the count is driven by LINQ and model types.")]
internal static class DriftCollectionClassifier
{
    /// <summary>
    /// Classifies the drift.
    /// </summary>
    /// <param name="resources">The drift resources left after ignore rules.</param>
    /// <param name="registry">The parent-child relationships.</param>
    /// <param name="index">Creates the prior state index; called only when a parent can be classified.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <returns>The classification.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1506:Avoid excessive class coupling",
        Justification = "Classification composes the relationship registry, the prior state index and the drift models by design.")]
    internal static DriftClassification Classify(
        IReadOnlyList<DriftResource> resources,
        IParentChildRelationshipRegistry registry,
        Lazy<PriorStateIndex> index,
        bool showSensitive)
    {
        var attention = new List<CollectionAttentionDriftModel>();
        var matched = new List<(string ParentType, string Collection, string ChildType, string Address, IReadOnlyList<ClassifiedDriftElement> Elements)>();
        var remaining = new List<DriftResource>(resources.Count);
        foreach (var original in resources)
        {
            var resource = original;
            foreach (var relationship in registry.GetRelationshipsForParent(resource.Type)
                .Where(relationship => relationship.DriftMatching is not null && relationship.InlineAttributeName is not null))
            {
                var context = DriftCollectionContext.Create(resource, relationship, index.Value, showSensitive);
                var elements = context.Matching.Kind == DriftCollectionKind.Objects
                    ? ObjectCollectionClassifier.Classify(context)
                    : MemberCollectionClassifier.Classify(context);
                if (elements.Count == 0)
                {
                    continue;
                }

                var ordered = elements.OrderBy(element => element.Name, StringComparer.Ordinal).ToList();
                var needAttention = ordered.Where(element => element.Class != DriftElementClass.Matches).ToList();
                if (needAttention.Count > 0)
                {
                    attention.Add(new CollectionAttentionDriftModel(
                        resource.Type, resource.Address, context.Collection, relationship.ChildResourceType, context.Matching.Kind, needAttention));
                }

                var matches = ordered.Where(element => element.Class == DriftElementClass.Matches).ToList();
                if (matches.Count > 0)
                {
                    matched.Add((resource.Type, context.Collection, relationship.ChildResourceType, resource.Address, matches));
                }

                resource = resource with { Rows = resource.Rows.Where(row => !context.IsUnderCollection(row)).ToList() };
            }

            remaining.Add(resource);
        }

        return new DriftClassification(
            remaining,
            attention
                .OrderBy(entry => entry.ParentType, StringComparer.Ordinal)
                .ThenBy(entry => entry.ParentAddress, StringComparer.Ordinal)
                .ThenBy(entry => entry.Collection, StringComparer.Ordinal)
                .ToList(),
            matched
                .GroupBy(entry => (entry.ParentType, entry.Collection, entry.ChildType))
                .OrderBy(group => group.Key.ParentType, StringComparer.Ordinal)
                .ThenBy(group => group.Key.Collection, StringComparer.Ordinal)
                .Select(group => new MatchedCollectionDriftModel(
                    group.Key.ParentType,
                    group.Key.Collection,
                    group.Key.ChildType,
                    group.OrderBy(entry => entry.Address, StringComparer.Ordinal)
                        .Select(entry => new MatchedDriftParent(entry.Address, entry.Elements))
                        .ToList()))
                .ToList());
    }
}
