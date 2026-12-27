using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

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
    private readonly List<DisplayIdentityReference> _entries = [];

    /// <summary>Entry indexes by key.</summary>
    private readonly Dictionary<string, int> _indexes = new(System.StringComparer.Ordinal);

    /// <summary>Guards the table; formatting is single-threaded today, the lock keeps it safe if that changes.</summary>
    private readonly System.Threading.Lock _lock = new();

    /// <summary>
    /// Returns the marker of an entry, adding the entry when it is new.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The marker.</returns>
    internal string Intern(DisplayIdentityReference entry)
    {
        var key = Key(entry);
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
    internal bool TryGet(int index, out DisplayIdentityReference entry)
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

    /// <summary>
    /// Builds an interning key that is equal for equal entries.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The key.</returns>
    private static string Key(DisplayIdentityReference entry)
        => string.Join(
            '\u001F',
            new[] { entry.SuffixId ?? "\u0000", entry.Name ?? "\u0000" }.Concat(entry.Rows.SelectMany(static row => new[] { row.Name, row.Id, row.Source })));
}
