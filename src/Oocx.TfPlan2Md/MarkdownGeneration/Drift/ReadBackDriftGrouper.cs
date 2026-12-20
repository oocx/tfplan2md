using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// Groups scalar drift rows whose attribute went from <c>null</c> to a known value by resource type and attribute path,
/// and removes them from the remaining rows so they are not grouped again by value.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 6).
/// </summary>
internal static class ReadBackDriftGrouper
{
    /// <summary>
    /// Builds the read-back groups.
    /// </summary>
    /// <param name="resources">The drift resources left after ignore rules and classification.</param>
    /// <returns>The resources without read-back rows, and the groups ordered by type, then attribute path.</returns>
    internal static (IReadOnlyList<DriftResource> Remaining, IReadOnlyList<ReadBackDriftGroupModel> Groups) Group(IReadOnlyList<DriftResource> resources)
    {
        static bool IsReadBack(AttributeChangeModel row) => row.IsNullToValue && row.Collection is null;

        var groups = resources
            .SelectMany(resource => resource.Rows.Where(IsReadBack).Select(row => (resource.Type, row.Name, Entry: new ReadBackDriftEntry(resource.Address, row.After))))
            .GroupBy(candidate => (candidate.Type, candidate.Name))
            .OrderBy(group => group.Key.Type, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Name, AttributePathComparer.Instance)
            .Select(group => new ReadBackDriftGroupModel(
                group.Key.Type,
                group.Key.Name,
                group.Select(candidate => candidate.Entry).OrderBy(entry => entry.Address, StringComparer.Ordinal).ToList()))
            .ToList();

        var remaining = resources
            .Select(resource => resource.Rows.Any(IsReadBack) ? resource with { Rows = resource.Rows.Where(row => !IsReadBack(row)).ToList() } : resource)
            .ToList();
        return (remaining, groups);
    }
}
