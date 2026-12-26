using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Drift;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// Classifies the changed elements of a named object collection (NSG rules, routes, subnets) against the managed child
/// resources with the same <c>name</c>. Only collections matched by element name (Feature 158) qualify; others render
/// as today.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "The count is driven by LINQ, JSON and drift model types used in one element comparison.")]
internal static class ObjectCollectionClassifier
{
    /// <summary>
    /// The attribute that identifies an element and its managing child.
    /// </summary>
    private const string NameAttribute = "name";

    /// <summary>
    /// Classifies every element of the collection that has at least one remaining drift row.
    /// </summary>
    /// <param name="context">The parent, collection and children.</param>
    /// <returns>The classified elements; empty when the collection does not qualify or nothing changed by element.</returns>
    internal static IReadOnlyList<ClassifiedDriftElement> Classify(DriftCollectionContext context)
    {
        var result = new List<ClassifiedDriftElement>();
        var elements = context.Resource.Model.NamedElements
            .Where(element => element.ParentPath is null && string.Equals(element.ListPath, context.Collection, StringComparison.Ordinal));
        foreach (var element in elements)
        {
            // An element participates only when a remaining (not ignored) row belongs to it.
            var rows = context.Resource.Rows
                .Where(row => DriftCollectionContext.IsUnder(row.Name, element.Path) && row.Name.Length > element.Path.Length)
                .ToList();
            if (rows.Count > 0)
            {
                result.Add(ClassifyElement(context, element, rows));
            }
        }

        return result;
    }

    /// <summary>
    /// Classifies one element following the specification's table.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Maintainability",
        "CA1506:Avoid excessive class coupling",
        Justification = "One element comparison touches LINQ, JSON and drift model types.")]
    private static ClassifiedDriftElement ClassifyElement(DriftCollectionContext context, NamedElementModel element, IReadOnlyList<AttributeChangeModel> rows)
    {
        var change = (element.ExistsBefore, element.ExistsAfter) switch
        {
            (false, _) => DriftElementChange.Added,
            (_, false) => DriftElementChange.Removed,
            _ => DriftElementChange.Changed
        };
        var child = context.Children.FirstOrDefault(candidate =>
            string.Equals(DriftJson.StringProperty(candidate.Values, NameAttribute), element.Name, StringComparison.Ordinal));
        var relativeRows = rows.Select(row => (Row: row, Relative: row.Name[(element.Path.Length + 1)..])).ToList();
        var differences = child is null || change == DriftElementChange.Removed
            ? Differences.None
            : Compare(context, element, change, child, relativeRows.Select(row => TopLevel(row.Relative)));

        var elementClass = (change, child) switch
        {
            (DriftElementChange.Removed, not null) => DriftElementClass.Differs,
            (DriftElementChange.Removed, null) => context.HasChildren ? DriftElementClass.Matches : DriftElementClass.NotManaged,
            (_, null) => DriftElementClass.NotManaged,
            _ => differences.Any ? DriftElementClass.Differs : DriftElementClass.Matches
        };

        // The name is already part of the element path, so it is not listed again.
        var attributes = relativeRows
            .Where(row => !string.Equals(row.Relative, NameAttribute, StringComparison.Ordinal))
            .Select(row => BuildLine(context, row.Row, row.Relative, child, differences))
            .ToList();
        return context.HidesValueOf(child, NameAttribute)
            ? new ClassifiedDriftElement(change, elementClass, CollectionValues.SensitivePlaceholder, $"{element.ListPath}[{CollectionValues.SensitivePlaceholder}]", child?.Address, attributes)
            : new ClassifiedDriftElement(change, elementClass, element.Name, element.Path, child?.Address, attributes);
    }

    /// <summary>
    /// Finds the top-level properties the child does not account for. For an added element every property both have is
    /// compared and attributes only the element has are ignored; for a changed element every changed property must
    /// exist on the child with the element's after value.
    /// </summary>
    private static Differences Compare(
        DriftCollectionContext context,
        NamedElementModel element,
        DriftElementChange change,
        PriorStateResource child,
        IEnumerable<string> changedProperties)
    {
        var elementAfter = DriftJson.FindNamedElement(context.Resource.Model.AfterJson as JsonElement?, context.Collection, element.Name);
        var differing = new HashSet<string>(StringComparer.Ordinal);
        var lacking = new HashSet<string>(StringComparer.Ordinal);
        if (change == DriftElementChange.Added)
        {
            foreach (var property in elementAfter?.EnumerateObject().Select(property => property.Name) ?? [])
            {
                var elementValue = DriftJson.Property(elementAfter, property);
                var childValue = DriftJson.Property(child.Values, property);
                // Compare every property both sides have, so swapping an empty and a non-empty pair (for example
                // source_address_prefix and source_address_prefixes) is caught; element-only properties are skipped.
                if (elementValue is not null && childValue is not null && !DriftValueComparer.AreEqual(elementValue, childValue))
                {
                    differing.Add(property);
                }
            }

            return new Differences(differing, lacking);
        }

        foreach (var property in changedProperties.Distinct(StringComparer.Ordinal))
        {
            var childValue = DriftJson.Property(child.Values, property);
            if (childValue is null)
            {
                lacking.Add(property);
            }
            else if (!DriftValueComparer.AreEqual(DriftJson.Property(elementAfter, property), childValue))
            {
                differing.Add(property);
            }
        }

        return new Differences(differing, lacking);
    }

    /// <summary>
    /// Builds the display line of one changed attribute, with the managed value when the child does not account for it.
    /// </summary>
    private static DriftAttributeLine BuildLine(
        DriftCollectionContext context,
        AttributeChangeModel row,
        string relativeName,
        PriorStateResource? child,
        Differences differences)
    {
        var property = TopLevel(relativeName);
        var lacks = differences.Lacking.Contains(property);
        var differs = lacks || differences.Differing.Contains(property);
        var isHidden = context.HidesValueOf(child, property);
        string? managedValue = null;
        if (differs && !lacks && child is not null)
        {
            var masked = isHidden || string.Equals(row.After, CollectionValues.SensitivePlaceholder, StringComparison.Ordinal);
            managedValue = masked ? CollectionValues.SensitivePlaceholder : DriftJson.ValueAt(child.Values, relativeName, property);
        }

        return new DriftAttributeLine(relativeName, Hide(row.Before), Hide(row.After), differs, lacks, managedValue);

        string? Hide(string? value) => isHidden && !string.IsNullOrEmpty(value) && !DiffersFromChild(value) ? CollectionValues.SensitivePlaceholder : value;

        // Another value than the sensitive one of the child is public. Lists and blocks are not compared and stay hidden.
        bool DiffersFromChild(string value) => DriftJson.Property(child!.Values, property) is { ValueKind: JsonValueKind.String or JsonValueKind.Number } childValue
            && !string.Equals(childValue.ToString(), value, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns the first segment of a relative attribute path.
    /// </summary>
    private static string TopLevel(string relativeName)
    {
        var end = relativeName.AsSpan().IndexOfAny('.', '[');
        return end < 0 ? relativeName : relativeName[..end];
    }

    /// <summary>
    /// The top-level properties that differ from, or are missing on, the managed child.
    /// </summary>
    /// <param name="Differing">Properties with a different value on the child.</param>
    /// <param name="Lacking">Properties the child does not have.</param>
    private sealed record Differences(IReadOnlySet<string> Differing, IReadOnlySet<string> Lacking)
    {
        /// <summary>
        /// Gets an instance without differences.
        /// </summary>
        internal static Differences None { get; } = new(new HashSet<string>(), new HashSet<string>());

        /// <summary>
        /// Gets a value indicating whether any property differs or is missing.
        /// </summary>
        internal bool Any => Differing.Count > 0 || Lacking.Count > 0;
    }
}
