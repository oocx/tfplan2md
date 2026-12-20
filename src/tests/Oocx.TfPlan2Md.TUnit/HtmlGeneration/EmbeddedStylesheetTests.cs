using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration.Assets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the stylesheet the build combines from <c>HtmlGeneration/Assets/css/</c>: the fixed layer order comes first,
/// every rule sits inside a layer, and the CSP hash matches the content.
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2 Cascade layers, Source and build; §3.6).
/// </summary>
public class EmbeddedStylesheetTests
{
    /// <summary>The layer order statement of architecture §3.5.2, minified.</summary>
    private const string LayerOrder = "@layer reset,tokens,base,layout,components,state,utilities,print;";

    [Test]
    public void Css_StartsWithTheLayerOrderStatement()
    {
        EmbeddedStylesheet.Css.Should().StartWith(LayerOrder);
    }

    [Test]
    public void Css_EveryRuleSitsInsideALayerBlock_InLayerOrder()
    {
        var layers = LayerOrder["@layer ".Length..^1].Split(',');
        var blocks = TopLevelBlocks(EmbeddedStylesheet.Css[LayerOrder.Length..]);

        blocks.Should().NotBeEmpty();
        blocks.Should().AllSatisfy(prelude => prelude.Should().StartWith("@layer ", because: "unlayered CSS beats every layer"));
        var order = blocks.ConvertAll(prelude => Array.IndexOf(layers, prelude["@layer ".Length..]));
        order.Should().NotContain(-1, because: "every block names a layer of the order statement");
        order.Should().BeInAscendingOrder(because: "the build appends the files in layer order");
    }

    [Test]
    public void TopLevelBlocks_BracesAndSemicolonsInStrings_AreSkipped()
    {
        TopLevelBlocks("@layer base{a::after{content:\"} ; {\"}}@layer state{b::after{content:'\\';'}}")
            .Should().Equal("@layer base", "@layer state");
    }

    [Test]
    public void Css_HasNoCommentsOrLineBreaks()
    {
        EmbeddedStylesheet.Css.Should().NotContain("/*").And.NotContain("\n");
    }

    [Test]
    public void Css_HasNoExternalReferences()
    {
        EmbeddedStylesheet.Css.Should().NotContainAny(["url(", "@import", "http:", "https:", "</style"]);
    }

    [Test]
    public void Sha256_MatchesTheCss()
    {
        var expected = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(EmbeddedStylesheet.Css)));

        EmbeddedStylesheet.Sha256.Should().Be(expected);
        ReportAssets.ContentSecurityPolicy.Should().Contain($"style-src 'sha256-{expected}'");
    }

    /// <summary>
    /// Splits CSS into its top-level blocks and returns each block's prelude (the text before its <c>{</c>). Fails on
    /// a top-level statement that is not a block, because only the order statement may be one.
    /// </summary>
    /// <param name="css">Minified CSS; braces and semicolons inside strings are skipped.</param>
    /// <returns>The preludes in order.</returns>
    private static List<string> TopLevelBlocks(string css)
    {
        var preludes = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < css.Length; i++)
        {
            switch (css[i])
            {
                case '"' or '\'':
                    i = EndOfString(css, i);
                    break;
                case '{':
                    if (depth++ == 0)
                    {
                        preludes.Add(css[start..i]);
                    }

                    break;
                case '}':
                    if (--depth == 0)
                    {
                        start = i + 1;
                    }

                    break;
                case ';' when depth == 0:
                    throw new InvalidOperationException($"Top-level statement outside a layer: '{css[start..i]}'");
            }
        }

        depth.Should().Be(0, because: "braces are balanced");
        css[start..].Should().BeEmpty(because: "nothing follows the last block");
        return preludes;
    }

    /// <summary>
    /// Finds the closing quote of a CSS string, skipping escaped characters.
    /// </summary>
    /// <param name="css">The CSS text.</param>
    /// <param name="start">The index of the opening quote.</param>
    /// <returns>The index of the closing quote, or the last index when the string is unterminated.</returns>
    private static int EndOfString(string css, int start)
    {
        var i = start + 1;
        while (i < css.Length && css[i] != css[start])
        {
            i += css[i] == '\\' ? 2 : 1;
        }

        return Math.Min(i, css.Length - 1);
    }
}
