using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Collects every standalone GUID of a report model that resolution considered but could not name.
/// </summary>
/// <remarks>
/// Walks the summary identity, attribute rows, secondary rows, collection elements and child table rows of every
/// resource and every drift entry, independent of rendering and of <c>--no-resolve-guids</c> (design Decision 6). Masked values are
/// placeholders and never reach the resolver; ambiguous values and a resource's own <c>id</c>, <c>object_id</c> and
/// <c>client_id</c> are left out.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Decision 6).
/// </remarks>
/// <param name="resolver">The resolver with the plan index loaded.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Walks every row and drift model kind of the report by design (Decision 6).")]
internal sealed class UnresolvedGuidCollector(GenericIdentityResolver resolver)
{
    /// <summary>Attributes that hold a resource's own identifier.</summary>
    private static readonly HashSet<string> OwnIdAttributes = new(StringComparer.Ordinal) { "id", "object_id", "client_id" };

    /// <summary>Occurrences by lower-case identifier.</summary>
    private readonly SortedDictionary<string, SortedSet<string>> _found = new(StringComparer.Ordinal);

    /// <summary>
    /// Collects the unresolved identifiers of a report model.
    /// </summary>
    /// <param name="model">The report model.</param>
    /// <returns>The report.</returns>
    internal UnresolvedGuidReport Collect(ReportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        foreach (var change in model.ModuleChanges.SelectMany(module => module.Changes))
        {
            VisitResource(change);
        }

        VisitDrift(model);
        return new UnresolvedGuidReport(_found
            .Select(entry => new UnresolvedGuidEntry(entry.Key, entry.Value.ToList()))
            .ToList());
    }

    /// <summary>Visits the rows of one resource.</summary>
    private void VisitResource(ResourceChangeModel change)
    {
        if (change.SummaryIdentityPath is { } summaryPath)
        {
            Visit(change.SummaryIdentityValue, summaryPath, change.Address, change.Type);
        }

        foreach (var attribute in change.AttributeChanges.Concat(change.SecondaryAttributeChanges))
        {
            if (attribute.Collection is { } collection)
            {
                foreach (var element in collection.Before.Concat(collection.After).Where(element => !element.IsMasked))
                {
                    Visit(element.Value, attribute.Name, change.Address, change.Type);
                }

                continue;
            }

            Visit(attribute.Before, attribute.Name, change.Address, change.Type);
            Visit(attribute.After, attribute.Name, change.Address, change.Type);
        }

        foreach (var row in change.ChildResourceGroups.SelectMany(group => group.Rows))
        {
            foreach (var (column, value) in row.Values)
            {
                Visit(value, column, row.OriginalResourceAddress ?? change.Address, null);
            }
        }
    }

    /// <summary>Visits every drift entry.</summary>
    private void VisitDrift(ReportModel model)
    {
        foreach (var group in model.Drift)
        {
            foreach (var address in group.Addresses)
            {
                Visit(group.Before, group.AttributePath, address, group.ResourceType);
                Visit(group.After, group.AttributePath, address, group.ResourceType);
            }
        }

        foreach (var entry in model.CollectionDrift)
        {
            foreach (var path in entry.Paths)
            {
                foreach (var element in path.Collection.Before.Concat(path.Collection.After).Where(element => !element.IsMasked))
                {
                    Visit(element.Value, path.Path, entry.Address, entry.ResourceType);
                }
            }
        }

        foreach (var entry in model.AttentionDrift)
        {
            foreach (var element in entry.Elements)
            {
                Visit(element.Name, entry.Collection, entry.ParentAddress, entry.ParentType);
                foreach (var attribute in element.Attributes)
                {
                    var path = $"{entry.Collection}.{attribute.RelativeName}";
                    Visit(attribute.Before, path, entry.ParentAddress, entry.ParentType);
                    Visit(attribute.After, path, entry.ParentAddress, entry.ParentType);
                }
            }
        }

        foreach (var group in model.MatchedDrift)
        {
            foreach (var parent in group.Parents)
            {
                foreach (var element in parent.Elements)
                {
                    Visit(element.Name, group.Collection, parent.Address, group.ParentType);
                }
            }
        }

        foreach (var group in model.ReadBackDrift)
        {
            foreach (var entry in group.Entries)
            {
                Visit(entry.After, group.AttributePath, entry.Address, group.ResourceType);
            }
        }
    }

    /// <summary>Records one value when it is a standalone GUID that resolution considers but cannot name.</summary>
    private void Visit(string? value, string path, string address, string? resourceType)
    {
        var trimmed = value?.Trim();
        if (trimmed is null || SensitiveValueTokens.IsToken(trimmed) || !GenericIdentityResolver.IsGuid(trimmed) || IsOwnId(path))
        {
            return;
        }

        if (resolver.Resolve(new IdentityQuery(trimmed, path, resourceType)).Status != IdentityResolutionStatus.Unresolved)
        {
            return;
        }

        var id = trimmed.ToLowerInvariant();
        if (!_found.TryGetValue(id, out var paths))
        {
            paths = new SortedSet<string>(StringComparer.Ordinal);
            _found[id] = paths;
        }

        paths.Add($"{address}: {path}");
    }

    /// <summary>Checks whether a path is a resource's own identifier attribute.</summary>
    private static bool IsOwnId(string path) => OwnIdAttributes.Contains(path);
}
