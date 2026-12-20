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
                if (!identities.Exists(known => DisplayIdentity.SameRow(known, identity)))
                {
                    identities.Add(identity);
                }
            }
        }

        return identities;
    }

    /// <summary>
    /// Reads formatter markup back into parts, with each identity marker replaced by a collision rule.
    /// </summary>
    /// <param name="markup">The markup.</param>
    /// <param name="markers">The identity markers of the run, or <c>null</c>.</param>
    /// <param name="colliding">The colliding names of the scope.</param>
    /// <returns>The display value, or <c>null</c> when the markup cannot be read back.</returns>
    internal static DisplayValue? Read(string markup, IdentityMarkerTable? markers, HashSet<string> colliding)
    {
        if (markers is null)
        {
            return MarkupDisplayParser.Parse(markup, null);
        }

        var identities = Identities(markup, markers);
        var resolved = IdentityCollisions.Resolve(markup, markers, colliding);
        return MarkupDisplayParser.Parse(resolved, null) is { } display ? display with { Identities = identities } : null;
    }
}
