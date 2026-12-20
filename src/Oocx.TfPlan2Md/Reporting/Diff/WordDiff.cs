namespace Oocx.TfPlan2Md.Reporting.Diff;

/// <summary>
/// Compares two lines word by word, so a renderer can highlight the words that changed between a removed line and the
/// added line it is paired with.
/// </summary>
/// <remarks>
/// Lines are split into words (letters, digits and underscores), runs of white space and single other characters, and
/// compared with the longest common subsequence of <see cref="LineDiff"/>.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 word-level highlight).
/// </remarks>
internal static class WordDiff
{
    /// <summary>The longest line, in characters, whose changed words are compared; longer lines are marked whole.</summary>
    internal const int MaxLineLength = 2000;

    /// <summary>
    /// Finds which tokens of a line its partner shares, by the longest common subsequence of their words.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="partner">The paired line.</param>
    /// <returns>
    /// The line's tokens and, for each, whether the partner shares it; <c>null</c> when the lines are too long to
    /// compare or share no word, so a highlight would only repeat the line marker.
    /// </returns>
    internal static (string[] Tokens, bool[] Shared)? CommonTokens(string line, string partner)
    {
        if (line.Length > MaxLineLength || partner.Length > MaxLineLength)
        {
            return null;
        }

        var tokens = Tokenize(line);
        var partnerTokens = Tokenize(partner);
        var pairs = LineDiff.ComputeLcsPairs(tokens, partnerTokens);
        if (!pairs.Exists(pair => !string.IsNullOrWhiteSpace(tokens[pair.BeforeIndex])))
        {
            return null;
        }

        var shared = new bool[tokens.Length];
        foreach (var pair in pairs)
        {
            shared[pair.BeforeIndex] = true;
        }

        return (tokens, shared);
    }

    /// <summary>
    /// Splits a line into words (letters, digits and underscores), runs of white space, and single other characters.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The tokens; together they are the line.</returns>
    internal static string[] Tokenize(string line)
    {
        var tokens = new List<string>();
        var index = 0;
        while (index < line.Length)
        {
            var kind = Kind(line[index]);
            var end = index + 1;
            if (kind != 0)
            {
                while (end < line.Length && Kind(line[end]) == kind)
                {
                    end++;
                }
            }

            tokens.Add(line[index..end]);
            index = end;
        }

        return [.. tokens];
    }

    /// <summary>
    /// Classifies a character for <see cref="Tokenize"/>.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>1 for word characters, 2 for white space, 0 for anything else (one token each).</returns>
    private static int Kind(char character)
    {
        if (char.IsLetterOrDigit(character) || character == '_')
        {
            return 1;
        }

        return char.IsWhiteSpace(character) ? 2 : 0;
    }
}
