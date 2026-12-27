using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// Classifies added and removed members of a member collection (group members, team members and administrators)
/// against the members the parent's child resources list. One child can list several members.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "The count is driven by LINQ, JSON and collection diff model types used in one small comparison.")]
internal static class MemberCollectionClassifier
{
    /// <summary>
    /// Classifies the added and removed members of the collection row.
    /// </summary>
    /// <param name="context">The parent, collection and children.</param>
    /// <returns>The classified members; empty when the collection is masked, unresolved or only reordered.</returns>
    internal static IReadOnlyList<ClassifiedDriftElement> Classify(DriftCollectionContext context)
    {
        var collection = context.Resource.Rows
            .FirstOrDefault(row => row.Collection is not null && string.Equals(row.Name, context.Collection, StringComparison.Ordinal))?
            .Collection;
        if (collection is null || !IsClassifiable(collection))
        {
            return [];
        }

        var quoteAmbiguous = collection.HasMixedKinds;
        var added = collection.After
            .Where(element => element.Status == CollectionElementStatus.Added)
            .Select(element => Classify(context, element, DriftElementChange.Added, quoteAmbiguous));
        var removed = collection.Before
            .Where(element => element.Status == CollectionElementStatus.Removed)
            .Select(element => Classify(context, element, DriftElementChange.Removed, quoteAmbiguous));
        return added.Concat(removed).ToList();
    }

    /// <summary>
    /// Determines whether every element of the collection is known and visible; masked or unresolved collections
    /// render as today.
    /// </summary>
    private static bool IsClassifiable(CollectionChangeModel collection)
        => !collection.IsUnresolved
            && collection.BeforeState is not (CollectionState.Masked or CollectionState.Unknown)
            && collection.AfterState is not (CollectionState.Masked or CollectionState.Unknown)
            && !collection.Before.Concat(collection.After).Any(element => element.IsMasked);

    /// <summary>
    /// Classifies one member: an added member matches when a child lists it; a removed member matches when the parent
    /// has children and none lists it any more.
    /// </summary>
    private static ClassifiedDriftElement Classify(DriftCollectionContext context, CollectionElementModel member, DriftElementChange change, bool quoteAmbiguous)
    {
        var child = member.Value is null
            ? null
            : context.Children.FirstOrDefault(candidate => Lists(candidate.Values, context.Matching.ChildMemberAttribute!, member.Value));
        var elementClass = (change, child) switch
        {
            (DriftElementChange.Added, not null) => DriftElementClass.Matches,
            (DriftElementChange.Added, null) => DriftElementClass.NotManaged,
            (_, not null) => DriftElementClass.Differs,
            _ => context.HasChildren ? DriftElementClass.Matches : DriftElementClass.NotManaged
        };
        var label = context.HidesValueOf(child, context.Matching.ChildMemberAttribute!)
            ? CollectionValues.SensitivePlaceholder
            : CollectionValues.ElementDisplayText(member, quoteAmbiguous);
        return new ClassifiedDriftElement(change, elementClass, label, label, child?.Address, []);
    }

    /// <summary>
    /// Determines whether one listed value is the member.
    /// </summary>
    private static bool IsMember(JsonElement listed, string member)
        => listed.ValueKind == JsonValueKind.String && string.Equals(listed.GetString(), member, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines whether a child's member attribute (a string or an array of strings) lists the member. Object IDs and
    /// descriptors are case-insensitive identifiers.
    /// </summary>
    private static bool Lists(JsonElement values, string attribute, string member)
    {
        if (DriftJson.Property(values, attribute) is not { } listed)
        {
            return false;
        }

        return listed.ValueKind == JsonValueKind.Array
            ? listed.EnumerateArray().Any(item => IsMember(item, member))
            : IsMember(listed, member);
    }
}
