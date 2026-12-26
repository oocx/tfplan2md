using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace JsonEmbedGenerator;

/// <summary>
/// Combines the HTML report's CSS files into one stylesheet in the fixed layer order and computes its CSP hash. Kept
/// free of Roslyn types so tests can call it directly (they link this file and <see cref="CssMinifier"/>).
/// </summary>
/// <remarks>
/// The stylesheet starts with the <c>@layer</c> order statement, followed by <c>css/&lt;layer&gt;.css</c> for each
/// layer, with every file in <c>css/components/</c> (by ordinal file name) for the components layer.
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2, Cascade layers and Source and build).
/// </remarks>
internal static class StylesheetBundler
{
    /// <summary>
    /// The cascade layers in order. Each has a file of its name, except <c>components</c>, which is a folder of one
    /// file per component.
    /// </summary>
    internal static readonly string[] Layers = ["reset", "tokens", "base", "layout", "components", "state", "utilities", "print"];

    /// <summary>
    /// The facet filters whose values come from the plan (modules, providers, resource types), as an id prefix and a
    /// number of slots. The CSP allows only this build-time stylesheet, so it cannot name plan values; the report gives
    /// each value a slot number instead, and the last slot takes every value beyond the others.
    /// </summary>
    internal static readonly (string Prefix, int Slots)[] FacetSlots = [("fm", 48), ("fp", 16), ("ft", 64)];

    /// <summary>The text that would end the <c>&lt;style&gt;</c> element the stylesheet is embedded in.</summary>
    private const string StyleEndTag = "</style";

    /// <summary>The start of a component file.</summary>
    private const string ComponentStart = "@layer components{";

    /// <summary>
    /// Why a CSS file cannot be embedded.
    /// </summary>
    internal enum Problem
    {
        /// <summary>The file can be embedded.</summary>
        None,

        /// <summary>The path is neither <c>css/&lt;layer&gt;.css</c> nor in <c>css/components/</c>.</summary>
        UnknownLayer,

        /// <summary>The text contains <c>&lt;/style</c>.</summary>
        StyleEndTag,
    }

    /// <summary>
    /// Checks whether a CSS file can be embedded.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="text">The file content.</param>
    /// <returns>The problem, or <see cref="Problem.None"/>.</returns>
    internal static Problem Check(string path, string text)
    {
        if (LayerOf(path) < 0)
        {
            return Problem.UnknownLayer;
        }

        return ContainsStyleEndTag(text) ? Problem.StyleEndTag : Problem.None;
    }

    /// <summary>
    /// Checks whether text would end the embedding <c>&lt;style&gt;</c> element. The generator checks each file and,
    /// as a second guard, the exact combined text it embeds.
    /// </summary>
    /// <param name="text">CSS text.</param>
    /// <returns><c>true</c> when the text contains <c>&lt;/style</c> in any case.</returns>
#pragma warning disable CA2249 // netstandard2.0 (the generator's target) has no string.Contains(string, StringComparison); the tests compile this file for net11.
    internal static bool ContainsStyleEndTag(string text) => text.IndexOf(StyleEndTag, StringComparison.OrdinalIgnoreCase) >= 0;
#pragma warning restore CA2249

    /// <summary>
    /// Combines checked CSS files: the layer order statement first, then each file minified, in layer order.
    /// </summary>
    /// <param name="files">Files for which <see cref="Check"/> returned <see cref="Problem.None"/>.</param>
    /// <returns>The stylesheet.</returns>
    internal static string Combine(IEnumerable<(string Path, string Text)> files)
    {
        var css = new StringBuilder("@layer " + string.Join(",", Layers) + ";");
        var stateLayer = Array.IndexOf(Layers, "state");
        var facetsWritten = false;
        var endsWithBlock = false;
        foreach (var file in files.OrderBy(static f => LayerOf(f.Path)).ThenBy(static f => Path.GetFileName(f.Path), StringComparer.Ordinal))
        {
            if (!facetsWritten && LayerOf(file.Path) > stateLayer)
            {
                css.Append(FacetRules());
                facetsWritten = true;
            }

            // Each of the many component files names its layer. One block for all of them is shorter.
            var text = CssMinifier.Minify(file.Text);
            var isBlock = IsComponentBlock(text);
            if (isBlock && endsWithBlock)
            {
                css.Length--;
                text = text.Substring(ComponentStart.Length);
            }

            css.Append(text);
            endsWithBlock = isBlock;
        }

        if (!facetsWritten)
        {
            css.Append(FacetRules());
        }

        return css.ToString();
    }

    /// <summary>
    /// Checks whether minified CSS is one block of the components layer and nothing else. A brace in a string can only
    /// make the answer <c>false</c>, because the braces of the block itself then do not add up at its end.
    /// </summary>
    /// <param name="css">The minified CSS.</param>
    /// <returns><c>true</c> when the block of the layer ends with the text.</returns>
    private static bool IsComponentBlock(string css)
    {
        var depth = 0;
        for (var i = 0; i < css.Length; i++)
        {
            depth += css[i] == '{' ? 1 : 0;
            depth -= css[i] == '}' ? 1 : 0;
            if (depth == 0 && css[i] == '}')
            {
                return i == css.Length - 1 && css.StartsWith(ComponentStart, StringComparison.Ordinal);
            }
        }

        return false;
    }

    /// <summary>
    /// Generates the facet filter rules, in the state layer. An unchecked checkbox such as <c>#fm-3</c> marks every
    /// element with <c>data-fm="3"</c> as filtered (<c>--filtered: 1</c>): module sections with their navigator and tally
    /// entries (<c>fm</c>), and the resources of a provider or type (<c>fp</c>, <c>ft</c>). state.css hides what is
    /// filtered, but keeps the merged children of a resource that match, and the change map dims it. Screen only, so a
    /// printed report is always complete.
    /// </summary>
    /// <returns>One minified <c>@layer state</c> block.</returns>
    internal static string FacetRules()
    {
        var css = new StringBuilder("@layer state{@media screen{body{");
        foreach (var (prefix, slots) in FacetSlots)
        {
            for (var slot = 0; slot < slots; slot++)
            {
                var number = slot.ToString(System.Globalization.CultureInfo.InvariantCulture);
                css.Append(slot == 0 ? string.Empty : ",")
                    .Append("&:has(#").Append(prefix).Append('-').Append(number).Append(":not(:checked)) [data-")
                    .Append(prefix).Append("=\"").Append(number).Append("\"]");
            }

            css.Append("{--filtered:1}");
        }

        return css.Append("}}}").ToString();
    }

    /// <summary>
    /// Computes the CSP hash source value of a stylesheet: base64 of the SHA-256 of its UTF-8 bytes.
    /// </summary>
    /// <param name="css">The exact content of the <c>&lt;style&gt;</c> element.</param>
    /// <returns>The base64 hash, without the <c>sha256-</c> prefix.</returns>
    internal static string Hash(string css)
    {
#pragma warning disable CA1850 // netstandard2.0 (the generator's target) has no static SHA256.HashData; the tests compile this file for net11.
        using var sha256 = SHA256.Create();
        return Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(css)));
#pragma warning restore CA1850
    }

    /// <summary>
    /// Finds the layer of a CSS file from its path.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns>The index into <see cref="Layers"/>, or -1 when the path fits no layer.</returns>
    internal static int LayerOf(string path)
    {
        var directory = Path.GetFileName(Path.GetDirectoryName(path) ?? string.Empty);
        if (string.Equals(directory, "components", StringComparison.Ordinal))
        {
            return Array.IndexOf(Layers, "components");
        }

        var name = Path.GetFileNameWithoutExtension(path);
        return string.Equals(directory, "css", StringComparison.Ordinal) && !string.Equals(name, "components", StringComparison.Ordinal)
            ? Array.IndexOf(Layers, name)
            : -1;
    }
}
