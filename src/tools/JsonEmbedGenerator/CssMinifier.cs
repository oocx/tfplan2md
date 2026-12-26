using System.Text;

namespace JsonEmbedGenerator;

/// <summary>
/// Removes comments, insignificant whitespace, the last semicolon of a block and the zero before a decimal point from
/// CSS without parsing it.
/// </summary>
/// <remarks>
/// Deliberately conservative: strings are copied unchanged, a comment counts as whitespace, and whitespace is dropped
/// only next to characters where it never matters (<c>{ } ; , &gt; ~</c>, and after <c>:</c>). Whitespace before
/// <c>:</c> (a descendant combinator before a pseudo-class) and around <c>+</c>/<c>-</c> (<c>calc()</c>) is kept as a
/// single space. Related feature: docs/features/171-html-output/architecture.md (§3.5.2, Source and build).
/// </remarks>
internal static class CssMinifier
{
    /// <summary>
    /// Minifies one CSS source.
    /// </summary>
    /// <param name="css">The CSS text.</param>
    /// <returns>The minified CSS.</returns>
    internal static string Minify(string css)
    {
        var output = new StringBuilder(css.Length);
        var pendingSpace = false;
        var i = 0;
        while (i < css.Length)
        {
            var c = css[i];
            if (c == '/' && i + 1 < css.Length && css[i + 1] == '*')
            {
                var end = css.IndexOf("*/", i + 2, System.StringComparison.Ordinal);
                i = end < 0 ? css.Length : end + 2;
                pendingSpace = true;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                i++;
                continue;
            }

            if (pendingSpace && output.Length > 0 && !DropsSpaceAfter(output[output.Length - 1]) && !DropsSpaceBefore(c))
            {
                output.Append(' ');
            }

            pendingSpace = false;
            if (c is '"' or '\'')
            {
                i = CopyString(css, i, output);
                continue;
            }

            Append(output, css, i);
            i++;
        }

        return output.ToString();
    }

    /// <summary>
    /// Copies a character that is not in a string. A <c>}</c> replaces the semicolon before it, and the zero of
    /// <c>0.5rem</c> is left out, but not that of <c>10.5rem</c>.
    /// </summary>
    /// <param name="output">The output to append to.</param>
    /// <param name="css">The CSS text.</param>
    /// <param name="index">The index of the character.</param>
    private static void Append(StringBuilder output, string css, int index)
    {
        var last = output.Length == 0 ? '{' : output[output.Length - 1];
        if (css[index] == '}' && last == ';')
        {
            output.Length--;
        }

        var isDecimal = index + 2 < css.Length && css[index + 1] == '.' && css[index + 2] is >= '0' and <= '9';
        if (css[index] != '0' || !isDecimal || last is not (' ' or ':' or ',' or '('))
        {
            output.Append(css[index]);
        }
    }

    /// <summary>
    /// Checks whether whitespace before a character can be dropped.
    /// </summary>
    /// <param name="c">The character after the whitespace.</param>
    /// <returns><c>true</c> when the whitespace is insignificant.</returns>
    private static bool DropsSpaceBefore(char c) => c is '{' or '}' or ';' or ',' or '>' or '~';

    /// <summary>
    /// Checks whether whitespace after a character can be dropped.
    /// </summary>
    /// <param name="c">The character before the whitespace.</param>
    /// <returns><c>true</c> when the whitespace is insignificant.</returns>
    private static bool DropsSpaceAfter(char c) => c is '{' or '}' or ';' or ',' or '>' or '~' or ':';

    /// <summary>
    /// Copies a quoted string, escapes included, unchanged.
    /// </summary>
    /// <param name="css">The CSS text.</param>
    /// <param name="start">The index of the opening quote.</param>
    /// <param name="output">The output to append to.</param>
    /// <returns>The index after the closing quote (or the end of the text).</returns>
    private static int CopyString(string css, int start, StringBuilder output)
    {
        var quote = css[start];
        output.Append(quote);
        var i = start + 1;
        while (i < css.Length)
        {
            var c = css[i];
            output.Append(c);
            i++;
            if (c == '\\' && i < css.Length)
            {
                output.Append(css[i]);
                i++;
            }
            else if (c == quote)
            {
                break;
            }
        }

        return i;
    }
}
