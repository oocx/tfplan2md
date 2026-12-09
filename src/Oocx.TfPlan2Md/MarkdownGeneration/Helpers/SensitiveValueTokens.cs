using System;
using System.Text.RegularExpressions;
using System.Threading;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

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
internal static class SensitiveValueTokens
{
    /// <summary>The placeholder a token renders as, the same text the attribute tables use.</summary>
    internal const string Placeholder = "(sensitive)";

    /// <summary>First character of a token (Unicode private use area, never escaped by markdown or HTML helpers).</summary>
    private const char TokenStart = '';

    /// <summary>Last character of a token.</summary>
    private const char TokenEnd = '';

    /// <summary>Matches a token, raw or HTML-encoded by an encoder that escapes non-ASCII characters.</summary>
    private static readonly Regex TokenRegex = new(
        @"(?:|&#xE000;|&#57344;)[0-9]+(?:|&#xE001;|&#57345;)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(2));

    /// <summary>The last token number handed out, unique per process so tokens of different resources never collide.</summary>
    private static long _lastId;

    /// <summary>
    /// Creates a new token.
    /// </summary>
    /// <returns>A token that differs from every token created before.</returns>
    internal static string Create() => $"{TokenStart}{Interlocked.Increment(ref _lastId)}{TokenEnd}";

    /// <summary>
    /// Replaces every token in <paramref name="text"/> with <see cref="Placeholder"/>.
    /// </summary>
    /// <param name="text">Text that may contain tokens.</param>
    /// <returns>The text with tokens resolved; <c>null</c> stays <c>null</c>.</returns>
    internal static string? Resolve(string? text)
        => text is null || (text.IndexOf(TokenStart) < 0 && text.IndexOf("&#", StringComparison.Ordinal) < 0)
            ? text
            : TokenRegex.Replace(text, Placeholder);
}
