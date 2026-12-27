namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Decides how a value shown as <c>&lt;code&gt;</c> may wrap. The stylesheet keeps a value without <c>data-wrap</c> on
/// one line, so an IP address, CIDR, port, enum value or name never breaks inside itself.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2), decisions.md (Handoff 2026-12-21, preview
/// feedback 3).
/// </remarks>
internal static class CodeWrap
{
    /// <summary>The longest word that never breaks inside itself: an IPv6 CIDR or a resource name fits.</summary>
    internal const int LongWord = 48;

    /// <summary>The longest value with words that stays on one line.</summary>
    internal const int ShortText = 24;

    /// <summary>
    /// Returns the <c>data-wrap</c> value of a code value.
    /// </summary>
    /// <param name="text">The value.</param>
    /// <returns><c>long</c> when a word is longer than <see cref="LongWord"/> (it may break anywhere, preferring the
    /// usual break points); <c>words</c> for a longer value with words (it breaks between them); <c>null</c> to keep the
    /// value on one line.</returns>
    internal static string? Of(string text)
    {
        var longest = 0;
        var current = 0;
        var words = false;
        foreach (var character in text)
        {
            // A no-break space joins an icon to its value, so it does not start a word.
            if (char.IsWhiteSpace(character) && character != '\u00A0')
            {
                words = true;
                current = 0;
                continue;
            }

            current++;
            longest = Math.Max(longest, current);
        }

        if (longest > LongWord)
        {
            return "long";
        }

        return words && text.Length > ShortText ? "words" : null;
    }
}
