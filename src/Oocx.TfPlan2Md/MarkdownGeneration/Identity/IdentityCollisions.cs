using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Reads the identity markers of one output scope and replaces them: when two markers of a scope resolve different IDs
/// to the same name, each of them shows its ID after the name (feature 147).
/// </summary>
/// <remarks>
/// <see cref="DisplayIdentityReference.CollidingNames"/> decides the collisions for every report format.
/// Related decision: docs/adr-014-identity-resolution-and-legend-markers.md.
/// </remarks>
internal static class IdentityCollisions
{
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
                && entry.Name is not null
                && colliding.Contains(entry.Name)
                ? $" ({entry.SuffixId})"
                : string.Empty);

    /// <summary>
    /// Returns the marker entries in a text, in order of appearance.
    /// </summary>
    /// <param name="text">The text with markers.</param>
    /// <param name="table">The marker table the markers belong to.</param>
    /// <returns>The entries.</returns>
    internal static List<DisplayIdentityReference> Entries(string text, IdentityMarkerTable table)
    {
        var entries = new List<DisplayIdentityReference>();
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
