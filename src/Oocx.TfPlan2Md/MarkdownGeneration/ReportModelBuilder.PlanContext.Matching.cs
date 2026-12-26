using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Precision matching helpers that correlate expression references with upstream <c>relevant_attributes</c>
/// by attribute traversal rather than upstream resource address alone.
/// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 8).
/// </summary>
internal partial class ReportModelBuilder
{
    /// <summary>
    /// Represents a configuration reference split into its upstream resource key, attribute traversal, and candidate models.
    /// </summary>
    /// <param name="UpstreamResource">Matched upstream resource address key.</param>
    /// <param name="AttributeTraversal">Attribute traversal suffix following the resource address, or empty for a whole-resource reference.</param>
    /// <param name="Candidates">All <see cref="RelevantAttributeModel"/> entries sharing <paramref name="UpstreamResource"/>.</param>
    private sealed record ParsedReferenceMatch(
        string UpstreamResource,
        string AttributeTraversal,
        List<RelevantAttributeModel> Candidates);

    /// <summary>
    /// Resolves a list of configuration references for one expression to only the compatible
    /// <see cref="RelevantAttributeModel"/> entries, suppressing redundant whole-resource references when a more
    /// specific attribute reference for the same resource is present in the same reference list.
    /// </summary>
    /// <param name="references">Raw configuration references on a single attribute expression.</param>
    /// <param name="byUpstream">Lookup keyed by upstream resource address.</param>
    /// <returns>Matched relevant attribute models in deterministic reference order.</returns>
    private static IEnumerable<RelevantAttributeModel> ResolveRelevantAttributesForReferences(
        IReadOnlyList<string> references,
        Dictionary<string, List<RelevantAttributeModel>> byUpstream)
    {
        if (references.Count == 0 || byUpstream.Count == 0)
        {
            yield break;
        }

        var parsedMatches = new List<ParsedReferenceMatch>(references.Count);
        var resourcesWithSpecificTraversal = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var reference in references)
        {
            if (TrySplitReference(reference, byUpstream, out var match))
            {
                parsedMatches.Add(match);
                if (match.AttributeTraversal.Length > 0)
                {
                    resourcesWithSpecificTraversal.Add(match.UpstreamResource);
                }
            }
        }

        foreach (var match in parsedMatches)
        {
            if (match.AttributeTraversal.Length == 0)
            {
                // Terraform frequently pairs attribute refs with a bare resource ref (["res.id", "res"]).
                // Suppress the companion bare ref when a specific traversal exists, and leave ambiguous
                // standalone whole-resource refs with multiple candidate attributes in the fallback section.
                if (!resourcesWithSpecificTraversal.Contains(match.UpstreamResource)
                    && match.Candidates.Count == 1)
                {
                    yield return match.Candidates[0];
                }

                continue;
            }

            foreach (var candidate in match.Candidates.Where(c => IsCompatibleAttributePath(match.AttributeTraversal, c.AttributePath)))
            {
                yield return candidate;
            }
        }
    }

    /// <summary>
    /// Splits a configuration reference into the longest matching upstream resource key in <paramref name="byUpstream"/>
    /// and the remaining attribute traversal suffix without splitting inside bracketed instance or map keys.
    /// </summary>
    /// <param name="reference">The raw configuration reference.</param>
    /// <param name="byUpstream">Upstream lookup keyed by resource address.</param>
    /// <param name="match">The parsed resource/traversal match when found.</param>
    /// <returns><c>true</c> if the reference resolves to a known upstream resource in <paramref name="byUpstream"/>.</returns>
    private static bool TrySplitReference(
        string reference,
        Dictionary<string, List<RelevantAttributeModel>> byUpstream,
        out ParsedReferenceMatch match)
    {
        match = null!;
        if (string.IsNullOrWhiteSpace(reference))
        {
            return false;
        }

        var dotPositions = CollectTopLevelDotPositions(reference);
        for (var i = dotPositions.Count; i >= 0; i--)
        {
            var splitIndex = i == dotPositions.Count ? reference.Length : dotPositions[i];
            var candidate = reference[..splitIndex];
            var traversal = splitIndex < reference.Length ? reference[(splitIndex + 1)..] : string.Empty;

            if (TryLookupUpstream(candidate, byUpstream, out var upstreamKey, out var candidates))
            {
                match = new ParsedReferenceMatch(upstreamKey, traversal, candidates);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Attempts to resolve a candidate resource address, falling back to stripping a trailing instance index
    /// (<c>[...]</c>) only when no exact indexed address exists in <paramref name="byUpstream"/>.
    /// </summary>
    /// <param name="candidate">Candidate upstream resource prefix.</param>
    /// <param name="byUpstream">Lookup keyed by upstream resource address.</param>
    /// <param name="upstreamKey">Resolved upstream key when found.</param>
    /// <param name="candidates">Relevant attribute entries for <paramref name="upstreamKey"/>.</param>
    /// <returns><c>true</c> when a match is found; otherwise <c>false</c>.</returns>
    private static bool TryLookupUpstream(
        string candidate,
        Dictionary<string, List<RelevantAttributeModel>> byUpstream,
        out string upstreamKey,
        out List<RelevantAttributeModel> candidates)
    {
        if (byUpstream.TryGetValue(candidate, out candidates!))
        {
            upstreamKey = candidate;
            return true;
        }

        if (candidate.EndsWith(']') && TryFindTrailingBracketStart(candidate, out var bracketIndex))
        {
            var baseAddress = candidate[..bracketIndex];
            if (byUpstream.TryGetValue(baseAddress, out candidates!))
            {
                upstreamKey = baseAddress;
                return true;
            }
        }

        upstreamKey = string.Empty;
        candidates = [];
        return false;
    }

    /// <summary>
    /// Determines whether an attribute traversal from a configuration reference is compatible with a
    /// <see cref="RelevantAttributeModel.AttributePath"/> entry (whole-object, exact match, ancestor, or descendant).
    /// </summary>
    /// <param name="traversal">The attribute traversal parsed from the configuration reference.</param>
    /// <param name="relevantAttributePath">The relevant attribute path from the plan.</param>
    /// <returns><c>true</c> when the paths describe the same or hierarchically overlapping attribute.</returns>
    private static bool IsCompatibleAttributePath(string traversal, string relevantAttributePath)
    {
        if (string.IsNullOrEmpty(relevantAttributePath))
        {
            return true;
        }

        return string.Equals(traversal, relevantAttributePath, StringComparison.OrdinalIgnoreCase)
            || IsProperPathPrefix(traversal, relevantAttributePath)
            || IsProperPathPrefix(relevantAttributePath, traversal);
    }

    /// <summary>
    /// Determines whether <paramref name="prefix"/> is a strict path-segment prefix of <paramref name="fullPath"/>
    /// delimited by <c>.</c> or <c>[</c>.
    /// </summary>
    /// <param name="prefix">Candidate parent path.</param>
    /// <param name="fullPath">Candidate descendant path.</param>
    /// <returns><c>true</c> when <paramref name="fullPath"/> is nested under <paramref name="prefix"/>.</returns>
    private static bool IsProperPathPrefix(string prefix, string fullPath)
    {
        if (fullPath.Length <= prefix.Length
            || !fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var boundary = fullPath[prefix.Length];
        return boundary is '.' or '[';
    }

    /// <summary>
    /// Collects indices of <c>.</c> characters in <paramref name="reference"/> that lie outside bracketed keys or indices.
    /// </summary>
    /// <param name="reference">The raw reference string.</param>
    /// <returns>Ascending list of top-level dot positions.</returns>
    private static List<int> CollectTopLevelDotPositions(string reference)
    {
        var positions = new List<int>();
        var depth = 0;
        var inQuotes = false;

        for (var i = 0; i < reference.Length; i++)
        {
            var c = reference[i];
            if (inQuotes)
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    break;
                case '[':
                    depth++;
                    break;
                case ']' when depth > 0:
                    depth--;
                    break;
                case '.' when depth == 0:
                    positions.Add(i);
                    break;
            }
        }

        return positions;
    }

    /// <summary>
    /// Finds the opening bracket matching a trailing <c>]</c> at the end of <paramref name="value"/>.
    /// </summary>
    /// <param name="value">Candidate address ending with <c>]</c>.</param>
    /// <param name="bracketIndex">The index of the matching <c>[</c> when balanced.</param>
    /// <returns><c>true</c> if a balanced trailing bracket suffix was found.</returns>
    private static bool TryFindTrailingBracketStart(string value, out int bracketIndex)
    {
        bracketIndex = -1;
        var depth = 0;
        var inQuotes = false;

        for (var i = value.Length - 1; i >= 0; i--)
        {
            var c = value[i];
            if (c == '"' && (i == 0 || value[i - 1] != '\\'))
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (inQuotes)
            {
                continue;
            }

            if (c == ']')
            {
                depth++;
            }
            else if (c == '[')
            {
                depth--;
                if (depth == 0)
                {
                    bracketIndex = i;
                    return true;
                }
            }
        }

        return false;
    }
}
