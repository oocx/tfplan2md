using System;
using System.Text.RegularExpressions;
using System.Threading;

namespace Oocx.TfPlan2Md.Reporting.Masking;

/// <summary>
/// Opaque placeholders that stand in for sensitive values inside a masked state (<see cref="SensitiveStateMasker"/>) and
/// render as <c>(sensitive)</c>.
/// </summary>
/// <remarks>
/// Provider views, row extractors and summary builders read state to match, compare and format values. A masked state
/// replaces every sensitive value with a token, so these views keep their tables, summaries and parent-child rows and
/// show the value as <c>(sensitive)</c> in place. Equal raw values of one resource share a token and different raw
/// values get different tokens, so matching by name and change detection behave as on the raw state, while a token
/// carries no information about the value itself. <see cref="Resolve"/> turns tokens into the placeholder; the
/// markdown writer resolves every token in the finished report, and the diff helpers resolve them before a character
/// diff could split one.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D, Maintainer decision 4).
/// </remarks>
internal static partial class SensitiveValueTokens
{
    /// <summary>The placeholder a token renders as, the same text the attribute tables use.</summary>
    internal const string Placeholder = "(sensitive)";

    /// <summary>The first characters of the label of a sensitive value that is known only after apply.</summary>
    internal const string UnknownPrefix = "🔒(";

    /// <summary>First character of a token (Unicode private use area: markdown helpers keep it; HTML encoders and compact JSON writers escape it, which <see cref="TokenRegex"/> matches).</summary>
    private const char TokenStart = '';

    /// <summary>Last character of a token.</summary>
    private const char TokenEnd = '';

    /// <summary>
    /// Matches a token: raw, HTML-encoded by an encoder that escapes non-ASCII characters, or JSON-escaped by a compact
    /// JSON writer (<c>\uE000</c>), with the backslash possibly doubled by markdown escaping (code review round 4).
    /// </summary>
    [GeneratedRegex(@"(?:\uE000|&#xE000;|&#57344;|\\{1,2}uE000)[0-9]+(?:\uE001|&#xE001;|&#57345;|\\{1,2}uE001)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
    private static partial Regex TokenRegex();

    /// <summary>The last token number handed out, unique per process so tokens of different resources never collide.</summary>
    private static long _lastId;

    /// <summary>
    /// Creates a new token.
    /// </summary>
    /// <returns>A token that differs from every token created before.</returns>
    internal static string Create() => $"{TokenStart}{Interlocked.Increment(ref _lastId)}{TokenEnd}";

    /// <summary>
    /// Checks whether a state string is a token, so a view that reads a typed value (a boolean or a number) can show the
    /// masked placeholder instead of "no value" (Maintainer decision 5).
    /// </summary>
    /// <param name="value">A string value read from a masked state.</param>
    /// <returns><c>true</c> when <paramref name="value"/> is a token.</returns>
    internal static bool IsToken(string? value)
        => value is { Length: > 2 } && value[0] == TokenStart && value[^1] == TokenEnd;

    /// <summary>
    /// Returns whether a text stands for a hidden value.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns><c>true</c> for a token or the placeholder.</returns>
    internal static bool IsHidden(string value)
        => IsToken(value) || string.Equals(value, Placeholder, StringComparison.Ordinal);

    /// <summary>
    /// Returns the label of a value that is known only after apply, without the lock of a sensitive one.
    /// </summary>
    /// <param name="text">The text of a value after the change.</param>
    /// <returns><c>(known after apply)</c> or <c>(known after apply: …)</c>; <c>null</c> for any other text.</returns>
    internal static string? KnownAfterApplyLabel(string? text)
    {
        var label = text?.StartsWith(UnknownPrefix, StringComparison.Ordinal) == true ? text[(UnknownPrefix.Length - 1)..] : text;
        return label?.StartsWith("(known after apply", StringComparison.Ordinal) == true ? label : null;
    }

    /// <summary>
    /// Replaces every token in <paramref name="text"/> with <see cref="Placeholder"/>.
    /// </summary>
    /// <param name="text">Text that may contain tokens.</param>
    /// <returns>The text with tokens resolved; <c>null</c> stays <c>null</c>.</returns>
    internal static string? Resolve(string? text)
        => text is null
            || (text.IndexOf(TokenStart) < 0
                && text.IndexOf("&#", StringComparison.Ordinal) < 0
                && text.IndexOf("uE000", StringComparison.OrdinalIgnoreCase) < 0)
            ? text
            : TokenRegex().Replace(text, static _ => Placeholder);
}
