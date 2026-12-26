using System.Globalization;
using System.Text;

namespace Oocx.TfPlan2Md.Reporting.Diff;

/// <summary>
/// Compares two lines word by word, so a renderer can highlight the words that changed between a removed line and the
/// added line it is paired with.
/// </summary>
/// <remarks>
/// Lines are split into words, runs of white space and single other characters, by text element, so a surrogate pair
/// or a character with combining marks is never split. One longest common subsequence (<see cref="LineDiff"/>) gives
/// both sides; its matrix is capped at <see cref="MaxMatrixCells"/>, so a long line costs at most that much.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 word-level highlight).
/// </remarks>
internal static class WordDiff
{
    /// <summary>
    /// The largest token matrix compared (about 256 by 256 tokens, 256 KB); larger pairs are marked whole.
    /// </summary>
    internal const long MaxMatrixCells = 65_536;

    /// <summary>
    /// Compares a removed line with the added line it is paired with.
    /// </summary>
    /// <param name="removed">The removed line.</param>
    /// <param name="added">The added line.</param>
    /// <returns>
    /// Each line's tokens and, for each token, whether the other line shares it; <c>null</c> when the lines are too
    /// long to compare or share no word, so a highlight would only repeat the line marker.
    /// </returns>
    internal static WordComparison? Compare(string removed, string added)
    {
        var removedTokens = Tokenize(removed);
        var addedTokens = Tokenize(added);
        if ((long)(removedTokens.Length + 1) * (addedTokens.Length + 1) > MaxMatrixCells)
        {
            return null;
        }

        var pairs = LineDiff.ComputeLcsPairs(removedTokens, addedTokens);
        if (!pairs.Exists(pair => !string.IsNullOrWhiteSpace(removedTokens[pair.BeforeIndex])))
        {
            return null;
        }

        var removedShared = new bool[removedTokens.Length];
        var addedShared = new bool[addedTokens.Length];
        foreach (var pair in pairs)
        {
            removedShared[pair.BeforeIndex] = true;
            addedShared[pair.AfterIndex] = true;
        }

        return new WordComparison(new TokenLine(removedTokens, removedShared), new TokenLine(addedTokens, addedShared));
    }

    /// <summary>
    /// Splits a line into words (letters, digits and underscores, with their combining marks), runs of white space,
    /// and single other text elements.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The tokens; together they are the line.</returns>
    internal static string[] Tokenize(string line)
    {
        var tokens = new List<string>();
        var index = 0;
        while (index < line.Length)
        {
            var kind = Kind(line, index);
            var end = index + StringInfo.GetNextTextElementLength(line, index);
            if (kind != TokenKind.Other)
            {
                while (end < line.Length && Kind(line, end) == kind)
                {
                    end += StringInfo.GetNextTextElementLength(line, end);
                }
            }

            tokens.Add(line[index..end]);
            index = end;
        }

        return [.. tokens];
    }

    /// <summary>
    /// Classifies the text element that starts at <paramref name="index"/> by its first scalar value.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="index">The start of the text element.</param>
    /// <returns>The kind of token the element belongs to.</returns>
    private static TokenKind Kind(string line, int index)
    {
        if (!Rune.TryGetRuneAt(line, index, out var rune))
        {
            return TokenKind.Other;
        }

        if (Rune.IsLetterOrDigit(rune) || rune.Value == '_')
        {
            return TokenKind.Word;
        }

        return Rune.IsWhiteSpace(rune) ? TokenKind.Space : TokenKind.Other;
    }

    /// <summary>The kinds of token.</summary>
    private enum TokenKind
    {
        /// <summary>Any other text element, one token each.</summary>
        Other,

        /// <summary>Letters, digits and underscores.</summary>
        Word,

        /// <summary>White space.</summary>
        Space,
    }
}

/// <summary>
/// The result of <see cref="WordDiff.Compare"/>: the tokens of both lines and which of them the other line shares.
/// </summary>
/// <param name="Removed">The removed line.</param>
/// <param name="Added">The added line.</param>
internal sealed record WordComparison(TokenLine Removed, TokenLine Added);

/// <summary>
/// A line split into tokens, with whether the paired line shares each token.
/// </summary>
/// <param name="Tokens">The tokens; together they are the line.</param>
/// <param name="Shared">For each token, whether the paired line shares it.</param>
internal sealed record TokenLine(string[] Tokens, bool[] Shared);
