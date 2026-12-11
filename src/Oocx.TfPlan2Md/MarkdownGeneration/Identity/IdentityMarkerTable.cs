using System.Collections.Generic;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// What a marker stands for.
/// </summary>
/// <param name="Rows">The legend rows the occurrence contributes (one, or every candidate of an ambiguous value).</param>
/// <param name="SuffixId">The identifier appended as <c> (id)</c> on a same-name collision, or <c>null</c> when the
/// occurrence never gets a suffix (summary lines, ambiguous values).</param>
/// <param name="CollisionName">The name compared for same-name collisions, or <c>null</c> for ambiguous values.</param>
internal sealed record IdentityMarkerEntry(IReadOnlyList<IdentityLegendRow> Rows, string? SuffixId, string? CollisionName)
{
    /// <summary>
    /// Builds an interning key that is equal for equal entries.
    /// </summary>
    /// <returns>The key.</returns>
    internal string Key()
    {
        var parts = new List<string> { SuffixId ?? "\u0000", CollisionName ?? "\u0000" };
        parts.AddRange(Flatten());
        return string.Join('\u001F', parts);
    }

    /// <summary>Flattens the rows for the key.</summary>
    private IEnumerable<string> Flatten()
    {
        foreach (var row in Rows)
        {
            yield return row.Name;
            yield return row.Id;
            yield return row.Source;
        }
    }
}

/// <summary>
/// The run-scoped table of identity markers. Entries are interned, so the same identity in the same presentation
/// always gets the same marker and equal values give equal strings.
/// </summary>
/// <remarks>
/// Related decision: docs/adr-014-identity-resolution-and-legend-markers.md.
/// </remarks>
internal sealed class IdentityMarkerTable
{
    /// <summary>The entries by index.</summary>
    private readonly List<IdentityMarkerEntry> _entries = [];

    /// <summary>Entry indexes by key.</summary>
    private readonly Dictionary<string, int> _indexes = new(System.StringComparer.Ordinal);

    /// <summary>Guards the table; formatting is single-threaded today, the lock keeps it safe if that changes.</summary>
    private readonly System.Threading.Lock _lock = new();

    /// <summary>
    /// Returns the marker of an entry, adding the entry when it is new.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The marker.</returns>
    internal string Intern(IdentityMarkerEntry entry)
    {
        var key = entry.Key();
        lock (_lock)
        {
            if (!_indexes.TryGetValue(key, out var index))
            {
                index = _entries.Count;
                _entries.Add(entry);
                _indexes[key] = index;
            }

            return IdentityMarkers.Create(index);
        }
    }

    /// <summary>
    /// Gets an entry by index.
    /// </summary>
    /// <param name="index">The index from a marker.</param>
    /// <param name="entry">The entry.</param>
    /// <returns><c>true</c> when the index belongs to this table.</returns>
    internal bool TryGet(int index, out IdentityMarkerEntry entry)
    {
        lock (_lock)
        {
            if (index >= 0 && index < _entries.Count)
            {
                entry = _entries[index];
                return true;
            }
        }

        entry = null!;
        return false;
    }
}
