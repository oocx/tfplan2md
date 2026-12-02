using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.NamedLists;

/// <summary>
/// Tests for escaping attribute paths, including name-keyed segments, for Markdown text.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 7).
/// </summary>
public class EscapeAttributePathTests
{
    [Test]
    [Arguments("tags.env")]
    [Arguments("rule[0].priority")]
    [Arguments("matrix[1][0]")]
    [Arguments("a|b`c\\d&e")]
    [Arguments("x<y>*_#")]
    public void EscapeAttributePath_IndexedPath_UnchangedFromPreviousEscaping(string path)
    {
        var previous = MarkdownHelpers.EscapeMarkdown(path).Replace("][", "]\\[", StringComparison.Ordinal);

        MarkdownHelpers.EscapeAttributePath(path).Should().Be(previous);
    }

    [Test]
    public void EscapeAttributePath_PlainKeySegment_KeepsKeyReadable()
    {
        MarkdownHelpers.EscapeAttributePath("http_listener[\"app-http\"].protocol")
            .Should().Be("http_listener[\"app-http\"].protocol");
    }

    [Test]
    public void EscapeAttributePath_KeySegmentWithMarkdownCharacters_EscapesThem()
    {
        var path = "rule" + TerraformKeyPath.FormatKey("a|b`<b>](x)*_!#~") + ".name";

        var escaped = MarkdownHelpers.EscapeAttributePath(path);

        escaped.Should().Be("rule[\"a\\|b\\`&lt;b&gt;\\]\\(x\\)\\*\\_\\!\\#\\~\"].name");
    }

    [Test]
    public void EscapeAttributePath_KeySegmentWithEscapedQuote_EndsAtClosingQuote()
    {
        var path = "rule" + TerraformKeyPath.FormatKey("a\"]b") + ".x[0][1]";

        var escaped = MarkdownHelpers.EscapeAttributePath(path);

        escaped.Should().Be("rule[\"a\\\\\"\\]b\"].x[0]\\[1]");
    }

    [Test]
    public void EscapeAttributePath_KeyAfterIndex_EscapesOpeningBracket()
    {
        MarkdownHelpers.EscapeAttributePath("m[0][\"x\"]").Should().Be("m[0]\\[\"x\"]");
    }

    [Test]
    public void EncodeKeyedPathText_PathWithoutKey_Unchanged()
        => MarkdownHelpers.EncodeKeyedPathText("a_b[0].c<d>").Should().Be("a_b[0].c<d>");

    [Test]
    public void EncodeKeyedPathText_KeySegment_EncodesMarkupCharacters()
        => MarkdownHelpers.EncodeKeyedPathText("my_list[\"a<b>](x)\"].v_1")
            .Should().Be("my_list&#91;&#34;a&#60;b&#62;&#93;&#40;x&#41;&#34;&#93;.v_1");
}
