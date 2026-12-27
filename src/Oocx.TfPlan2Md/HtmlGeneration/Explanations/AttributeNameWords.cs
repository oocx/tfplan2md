namespace Oocx.TfPlan2Md.HtmlGeneration.Explanations;

/// <summary>
/// Decides from the words of an attribute's name what its values can mean, such as ports or addresses.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 10).
/// </remarks>
internal static class AttributeNameWords
{
    /// <summary>
    /// Checks whether the last segment of a path contains one of some words, in any case, as in
    /// <c>destination_port_range</c>, <c>from_port</c>, <c>backendPort</c> or <c>WEBSITES_PORT</c>.
    /// </summary>
    /// <param name="path">The attribute path, such as <c>security_rule[0].destination_port_ranges</c>.</param>
    /// <param name="words">The words.</param>
    /// <returns><c>true</c> when the name contains a word.</returns>
    internal static bool Contains(string? path, string[] words)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        var segment = path[(path.AsSpan().LastIndexOf('.') + 1)..];
        var bracket = segment.IndexOf('[', StringComparison.Ordinal);
        if (bracket >= 0)
        {
            segment = segment[..bracket];
        }

        var start = 0;
        for (var index = 0; index <= segment.Length; index++)
        {
            var end = index == segment.Length || !char.IsAsciiLetterOrDigit(segment[index]);
            if (!end && !(index > start && StartsCamelCaseWord(segment, index)))
            {
                continue;
            }

            if (words.Contains(segment[start..index], StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }

            start = end ? index + 1 : index;
        }

        return false;
    }

    /// <summary>
    /// Checks whether a letter starts a word inside a camelCase or PascalCase name: an uppercase letter after a
    /// lowercase letter or digit (<c>target|Port</c>), or the last uppercase letter of an acronym before a lowercase
    /// letter (<c>HTTPS|Port</c>). Uppercase names such as <c>HTTP_PORT</c> are split at their underscores only.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="index">The index of the letter, after the first letter of the current word.</param>
    /// <returns><c>true</c> when a new word starts at <paramref name="index"/>.</returns>
    private static bool StartsCamelCaseWord(string name, int index)
    {
        if (!char.IsAsciiLetterUpper(name[index]))
        {
            return false;
        }

        var previous = name[index - 1];
        return !char.IsAsciiLetterUpper(previous)
            || (index + 1 < name.Length && char.IsAsciiLetterLower(name[index + 1]));
    }
}
