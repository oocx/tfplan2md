using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Services;

/// <summary>
/// Reads the identifiers behind the identity markers in formatter output (feature 147, ADR-014).
/// </summary>
/// <remarks>Related feature: docs/features/171-html-output/architecture.md (§3.4, identities).</remarks>
internal static class IdentityMarkerReader
{
    /// <summary>
    /// Returns the legend rows of every marker in <paramref name="markup"/>, each once, in order.
    /// </summary>
    /// <param name="markup">The formatter output.</param>
    /// <param name="markers">The identity markers of the run, or <c>null</c> when names are not resolved.</param>
    /// <returns>The identities.</returns>
    internal static List<DisplayIdentity> Identities(string markup, IdentityMarkerTable? markers)
    {
        var identities = new List<DisplayIdentity>();
        if (markers is null)
        {
            return identities;
        }

        foreach (var (_, index) in IdentityMarkers.Find(markup))
        {
            if (!markers.TryGet(index, out var entry))
            {
                continue;
            }

            foreach (var row in entry.Rows)
            {
                var identity = new DisplayIdentity(row.Name, row.Id, row.Source);
                if (!identities.Contains(identity))
                {
                    identities.Add(identity);
                }
            }
        }

        return identities;
    }
}
