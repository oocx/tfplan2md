using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.NamedLists;

/// <summary>
/// Tests for per-item diff lines in list cells (F9, F15).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
public class FormatItemListDiffTests
{
    [Test]
    public void FormatItemListDiff_SimpleDiff_PrefixesEveryItem()
    {
        var cell = MarkdownHelpers.FormatItemListDiff(["🆔 ipg-old-a", "🆔 ipg-old-b"], ["a|b"], LargeValueFormat.SimpleDiff);

        cell.Should().Be("- `🆔 ipg-old-a`<br>- `🆔 ipg-old-b`<br>+ `a\\|b`");
    }

    [Test]
    public void FormatItemListDiff_InlineDiff_StylesEveryItem()
    {
        var cell = MarkdownHelpers.FormatItemListDiff(["old"], ["<new>", "x"], LargeValueFormat.InlineDiff);

        cell.Should().StartWith("<code style=\"display:block; white-space:normal; padding:0; margin:0;\">");
        cell.Split("<br>").Should().HaveCount(3);
        cell.Should().Contain("#d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;\">- old</span>");
        cell.Should().Contain("#28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;\">+ &lt;new&gt;</span>");
        cell.Should().NotContain("\n");
    }

    [Test]
    public void FormatItemListDiff_InlineDiff_MultilineAndPipe_EncodesBreakAndPipe()
    {
        var cell = MarkdownHelpers.FormatItemListDiff(["line1\nline2|old"], ["a\r\nb\rc|new"], LargeValueFormat.InlineDiff);

        cell.Should().NotContain("\n").And.NotContain("\r");
        cell.Should().Contain("- line1<br>line2&#124;old</span>");
        cell.Should().Contain("+ a<br>b<br>c&#124;new</span>");
    }

    [Test]
    public void FormatItemListDiff_SimpleDiff_Multiline_ConvertsToBr()
    {
        var cell = MarkdownHelpers.FormatItemListDiff(["line1\nline2"], ["a\r\nb"], LargeValueFormat.SimpleDiff);

        cell.Should().NotContain("\n").And.NotContain("\r");
        cell.Should().Be("- `line1<br/>line2`<br>+ `a<br/>b`");
    }

    [Test]
    public void FormatItemListDiff_BothEmpty_ReturnsEmpty()
        => MarkdownHelpers.FormatItemListDiff([], [], LargeValueFormat.InlineDiff).Should().BeEmpty();
}
