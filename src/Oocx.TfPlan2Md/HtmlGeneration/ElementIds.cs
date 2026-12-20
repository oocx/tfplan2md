using System.Text;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Creates the element ids of one report: readable, derived from addresses, and unique.
/// </summary>
/// <remarks>
/// An id is a prefix and the key with every character other than ASCII letters, digits, <c>_</c> and <c>-</c>
/// replaced by <c>-</c>, so it is safe in an <c>href</c> fragment and in a CSS selector. Two keys that map to the same
/// id get <c>-2</c>, <c>-3</c>, … in render order, so ids stay stable for the same plan.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4: generated IDs from resource addresses).
/// </remarks>
internal sealed class ElementIds
{
    /// <summary>The ids handed out so far.</summary>
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    /// <summary>
    /// Creates a new unique id.
    /// </summary>
    /// <param name="prefix">A short prefix that says what the element is, such as <c>r</c> for a resource.</param>
    /// <param name="key">The key, such as a resource address.</param>
    /// <returns>The id.</returns>
    internal string Create(string prefix, string key)
    {
        var id = prefix + "-" + Slug(key);
        if (_used.Add(id))
        {
            return id;
        }

        for (var suffix = 2; ; suffix++)
        {
            var candidate = id + "-" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (_used.Add(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>
    /// Reserves a fixed id, so no created id can take it.
    /// </summary>
    /// <param name="id">The fixed id.</param>
    internal void Reserve(string id) => _used.Add(id);

    /// <summary>
    /// Replaces every character that is not safe in an id with <c>-</c>.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The slug, never empty.</returns>
    internal static string Slug(string key)
    {
        var slug = new StringBuilder(key.Length);
        foreach (var character in key)
        {
            slug.Append(char.IsAsciiLetterOrDigit(character) || character is '_' or '-' ? character : '-');
        }

        return slug.Length == 0 ? "-" : slug.ToString();
    }
}
