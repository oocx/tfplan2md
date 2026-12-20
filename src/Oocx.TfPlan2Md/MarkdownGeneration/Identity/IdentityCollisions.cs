using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Decides same-name collisions in one output scope: when two markers of a scope resolve different IDs to the same
/// name, each of them shows its ID after the name (feature 147).
/// </summary>
/// <remarks>
/// Shared by the markdown legend (<see cref="IdentityLegendFinalizer"/>) and the HTML report's value bridge.
/// Related decision: docs/adr-014-identity-resolution-and-legend-markers.md.
/// </remarks>
internal static class IdentityCollisions
{
    /// <summary>
    /// Returns the names that more than one ID of the scope resolves to.
    /// </summary>
    /// <param name="entries">The marker entries of the scope.</param>
    /// <returns>The colliding names, compared case-insensitively.</returns>
    internal static HashSet<string> CollidingNames(IEnumerable<IdentityMarkerEntry> entries)
        => entries
            .Where(entry => entry.CollisionName is not null && entry.Rows.Count > 0)
            .GroupBy(entry => entry.CollisionName!, System.StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(entry => entry.Rows[0].Id.ToLowerInvariant()).Distinct(System.StringComparer.Ordinal).Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(System.StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Replaces each marker with <c> (id)</c> when its name collides, and with nothing otherwise.
    /// </summary>
    /// <param name="text">The text with markers.</param>
    /// <param name="table">The marker table the markers belong to.</param>
    /// <param name="colliding">The colliding names of the scope.</param>
    /// <returns>The text without markers.</returns>
    internal static string Resolve(string text, IdentityMarkerTable table, HashSet<string> colliding)
        => IdentityMarkers.Replace(text, index =>
            table.TryGet(index, out var entry)
                && entry.SuffixId is not null
                && entry.CollisionName is not null
                && colliding.Contains(entry.CollisionName)
                ? $" ({entry.SuffixId})"
                : string.Empty);

    /// <summary>
    /// Returns the marker entries in a text, in order of appearance.
    /// </summary>
    /// <param name="text">The text with markers.</param>
    /// <param name="table">The marker table the markers belong to.</param>
    /// <returns>The entries.</returns>
    internal static List<IdentityMarkerEntry> Entries(string text, IdentityMarkerTable table)
    {
        var entries = new List<IdentityMarkerEntry>();
        foreach (var (_, index) in IdentityMarkers.Find(text))
        {
            if (table.TryGet(index, out var entry))
            {
                entries.Add(entry);
            }
        }

        return entries;
    }
}
