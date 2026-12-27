using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Invisible markers that formatters append right after a resolved name, and the legend anchor renderers write where a
/// resource's identifier legend belongs. Finalizing an output scope replaces each marker with nothing or with the
/// <c> (id)</c> suffix of a same-name collision, and the anchor with the legend.
/// </summary>
/// <remarks>
/// Markers use Unicode private use characters like <see cref="Reporting.Masking.SensitiveValueTokens"/>: markdown helpers keep
/// them, HTML encoders that escape non-ASCII characters write them as numeric references, and compact JSON writers as
/// <c></c>; every form is matched.
/// Related decision: docs/adr-014-identity-resolution-and-legend-markers.md.
/// </remarks>
internal static partial class IdentityMarkers
{
    /// <summary>First character of a marker.</summary>
    private const char MarkerStart = '';

    /// <summary>Last character of a marker.</summary>
    private const char MarkerEnd = '';

    /// <summary>The legend anchor.</summary>
    internal const string Anchor = "";

    /// <summary>
    /// Creates the marker for a marker table entry.
    /// </summary>
    /// <param name="index">The entry index.</param>
    /// <returns>The marker.</returns>
    internal static string Create(int index) => $"{MarkerStart}{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}{MarkerEnd}";

    /// <summary>
    /// Checks whether text contains a marker or an anchor in any form.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><c>true</c> when a marker or an anchor is present.</returns>
    internal static bool ContainsAny(string? text)
        => !string.IsNullOrEmpty(text) && (MarkerRegex().IsMatch(text) || AnchorRegex().IsMatch(text));

    /// <summary>
    /// Finds every marker in text, in order.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The marker matches with their entry index.</returns>
    internal static IEnumerable<(Match Match, int Index)> Find(string text)
    {
        foreach (Match match in MarkerRegex().Matches(text))
        {
            yield return (match, int.Parse(match.Groups["index"].Value, System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// Replaces every marker using <paramref name="replacement"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="replacement">Maps an entry index to its replacement text.</param>
    /// <returns>The text without markers.</returns>
    internal static string Replace(string text, System.Func<int, string> replacement)
        => MarkerRegex().Replace(text, match => replacement(int.Parse(match.Groups["index"].Value, System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>
    /// Removes every marker and anchor, as a safety net for text outside a finalized scope and for length checks.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without markers and anchors; <c>null</c> stays <c>null</c>.</returns>
    internal static string? Strip(string? text)
        => string.IsNullOrEmpty(text) || !ContainsAny(text)
            ? text
            : AnchorLineRegex().Replace(MarkerRegex().Replace(text, static _ => string.Empty), static _ => string.Empty);

    /// <summary>
    /// Finds the first legend anchor.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The match.</returns>
    internal static Match FindAnchor(string text) => AnchorLineRegex().Match(text);

    /// <summary>
    /// Removes every legend anchor with its line break.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without anchors.</returns>
    internal static string RemoveAnchors(string text) => AnchorLineRegex().Replace(text, static _ => string.Empty);

    /// <summary>Matches a marker: raw, HTML-encoded or JSON-escaped (backslash possibly doubled by markdown escaping).</summary>
    [GeneratedRegex(@"(?:|&#xE010;|&#57360;|\\{1,2}uE010)(?<index>[0-9]+)(?:|&#xE011;|&#57361;|\\{1,2}uE011)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 2000)]
    private static partial Regex MarkerRegex();

    /// <summary>Matches a legend anchor in any form.</summary>
    [GeneratedRegex(@"(?:|&#xE012;|&#57362;|\\{1,2}uE012)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex AnchorRegex();

    /// <summary>Matches a legend anchor with the line break written after it.</summary>
    [GeneratedRegex(@"(?:|&#xE012;|&#57362;|\\{1,2}uE012)\n?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex AnchorLineRegex();
}
