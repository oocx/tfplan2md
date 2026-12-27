using System;
using System.Security.Cryptography;
using System.Text;

namespace JsonEmbedGenerator;

/// <summary>
/// Prepares the HTML report's script for embedding and computes its CSP hash. Kept free of Roslyn types so tests can
/// call it directly (they link this file).
/// </summary>
/// <remarks>
/// The minification is deliberately small, because a JavaScript minifier would be a tooling dependency (R10): it drops
/// lines that hold only a <c>//</c> comment, trims each line and drops empty lines. Line breaks stay, so automatic
/// semicolon insertion and line comments after code behave as in the source. The script must not use block comments.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4 Security, §3.5.2 Source and build).
/// </remarks>
internal static class ScriptBundler
{
    /// <summary>
    /// Why a script file cannot be embedded.
    /// </summary>
    internal enum Problem
    {
        /// <summary>The file can be embedded.</summary>
        None,

        /// <summary>The text contains <c>&lt;/script</c> or <c>&lt;!--</c>, which would end or confuse the script element.</summary>
        ScriptEndTag,

        /// <summary>The text contains a block comment, which the minification does not handle.</summary>
        BlockComment,
    }

    /// <summary>
    /// Checks whether a script can be embedded.
    /// </summary>
    /// <param name="text">The script source.</param>
    /// <returns>The problem, or <see cref="Problem.None"/>.</returns>
    internal static Problem Check(string text)
    {
#pragma warning disable CA2249 // netstandard2.0 (the generator's target) has no string.Contains(string, StringComparison).
        if (text.IndexOf("</script", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("<!--", StringComparison.Ordinal) >= 0)
        {
            return Problem.ScriptEndTag;
        }

        return text.IndexOf("/*", StringComparison.Ordinal) >= 0 ? Problem.BlockComment : Problem.None;
#pragma warning restore CA2249
    }

    /// <summary>
    /// Minifies a checked script: comment-only and empty lines are dropped and every line is trimmed.
    /// </summary>
    /// <param name="text">A script for which <see cref="Check"/> returned <see cref="Problem.None"/>.</param>
    /// <returns>The script to embed.</returns>
    internal static string Minify(string text)
    {
        var output = new StringBuilder(text.Length);
        foreach (var rawLine in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            output.Append(output.Length == 0 ? string.Empty : "\n").Append(line);
        }

        return output.ToString();
    }

    /// <summary>
    /// Computes the CSP hash source value of a script: base64 of the SHA-256 of its UTF-8 bytes.
    /// </summary>
    /// <param name="script">The exact content of the <c>&lt;script&gt;</c> element.</param>
    /// <returns>The base64 hash, without the <c>sha256-</c> prefix.</returns>
    internal static string Hash(string script)
    {
#pragma warning disable CA1850 // netstandard2.0 (the generator's target) has no static SHA256.HashData.
        using var sha256 = SHA256.Create();
        return Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(script)));
#pragma warning restore CA1850
    }
}
