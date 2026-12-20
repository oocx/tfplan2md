using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Drift;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// Removes drift rows that a user-defined ignore rule matches, before classification, read-back detection and
/// grouping, so ignored drift can never resurface as another kind of entry.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 4).
/// </summary>
internal static class DriftIgnoreFilter
{
    /// <summary>
    /// Applies the rules to the selected drift.
    /// </summary>
    /// <param name="resources">The selected drift resources.</param>
    /// <param name="rules">The rules in effect.</param>
    /// <returns>The resources with their remaining rows, and the note model or <c>null</c> when no rule matched.</returns>
    internal static (IReadOnlyList<DriftResource> Remaining, IgnoredDriftModel? Ignored) Apply(
        IReadOnlyList<DriftResource> resources,
        DriftIgnoreRuleSet rules)
    {
        if (rules.Rules.Count == 0)
        {
            return (resources, null);
        }

        // Every matching rule records the address, not only the first, so each line of the note is truthful.
        var addressesByRule = rules.Rules.ToDictionary(rule => rule, _ => new SortedSet<string>(StringComparer.Ordinal));
        var remaining = new List<DriftResource>(resources.Count);
        foreach (var resource in resources)
        {
            var kept = new List<AttributeChangeModel>(resource.Rows.Count);
            foreach (var row in resource.Rows)
            {
                var ignored = false;
                foreach (var rule in rules.Rules.Where(rule => rule.Matches(resource.Type, row.Name)))
                {
                    addressesByRule[rule].Add(resource.Address);
                    ignored = true;
                }

                if (!ignored)
                {
                    kept.Add(row);
                }
            }

            remaining.Add(kept.Count == resource.Rows.Count ? resource : resource with { Rows = kept });
        }

        var matched = rules.Rules
            .Where(rule => addressesByRule[rule].Count > 0)
            .Select(rule => new IgnoredDriftRuleModel(rule.Text, addressesByRule[rule].ToList()))
            .ToList();
        if (matched.Count == 0)
        {
            return (remaining, null);
        }

        var resourceCount = matched.SelectMany(rule => rule.Addresses).Distinct(StringComparer.Ordinal).Count();
        return (remaining, new IgnoredDriftModel(resourceCount, matched));
    }
}
