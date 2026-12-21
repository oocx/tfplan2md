namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Reads the value of an attribute that is known only after apply: <c>(known after apply)</c>, or
/// <c>(known after apply: azurerm_ip_group.new_a)</c> with the resource the configuration references.
/// </summary>
/// <remarks>
/// HTML shows such a value as a compact chip, <c>⏳ known after apply</c> or <c>⏳ new_a</c>, whose popover holds the
/// whole reference; markdown keeps the plan text.
/// Related feature: docs/features/106 (known after apply), docs/features/171-html-output/decisions.md (Handoff
/// 2026-12-21, second round of preview feedback, item 3).
/// </remarks>
internal static class KnownAfterApplyChip
{
    /// <summary>The icon of a value that is known only after apply, as the resource notes use it.</summary>
    internal const string Icon = "⏳";

    /// <summary>The text of a value without a reference.</summary>
    internal const string Text = "known after apply";

    /// <summary>The prefix of every value that is known only after apply.</summary>
    internal const string Prefix = "(known after apply";

    /// <summary>The prefix of a value with a reference.</summary>
    private const string ReferencePrefix = "(known after apply: ";

    /// <summary>
    /// Returns whether a value is known only after apply.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> for <c>(known after apply)</c> and <c>(known after apply: …)</c>.</returns>
    internal static bool Is(string? value) => value?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    /// <summary>
    /// Returns the reference of a value that is known only after apply.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The reference, such as <c>azurerm_ip_group.new_a</c>, or <c>null</c> when the value has none.</returns>
    internal static string? Reference(string value)
        => value.StartsWith(ReferencePrefix, StringComparison.Ordinal) && value.EndsWith(')') && value.Length > ReferencePrefix.Length + 1
            ? value[ReferencePrefix.Length..^1]
            : null;

    /// <summary>
    /// Returns the short name of a reference: the reference without its resource type, data source, module path or
    /// <c>var.</c>, <c>local.</c> and <c>each.value.</c> prefix (<c>azurerm_ip_group.new_a</c> becomes <c>new_a</c>).
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The short name; the reference itself when it has a single segment.</returns>
    internal static string ShortName(string reference)
    {
        var segments = Segments(reference);
        var start = 0;
        while (segments.Count - start > 2 && string.Equals(segments[start], "module", StringComparison.Ordinal))
        {
            start += 2;
        }

        if (segments.Count - start > 2 && segments[start] is "data" or "each")
        {
            start++;
        }

        if (segments.Count - start > 1)
        {
            start++;
        }

        return string.Join('.', segments.Skip(start));
    }

    /// <summary>
    /// Splits a reference at the dots outside index brackets and quotes.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The segments.</returns>
    private static List<string> Segments(string reference)
    {
        var segments = new List<string>();
        var depth = 0;
        var quoted = false;
        var start = 0;
        for (var index = 0; index < reference.Length; index++)
        {
            var character = reference[index];
            if (character == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && character == '[')
            {
                depth++;
            }
            else if (!quoted && character == ']')
            {
                depth--;
            }
            else if (!quoted && depth == 0 && character == '.')
            {
                segments.Add(reference[start..index]);
                start = index + 1;
            }
        }

        segments.Add(reference[start..]);
        return segments;
    }
}
