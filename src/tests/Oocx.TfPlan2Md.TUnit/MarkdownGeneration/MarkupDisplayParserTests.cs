using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting.Values;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Tests reading markdown formatter output back into display parts for the HTML report.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, structured values).
/// </summary>
public class MarkupDisplayParserTests
{
    [Test]
    public void CodeSpansAndText_BecomeParts()
        => Parts("`📁 rg-demo` in subscription `🔑 Production`").Should().Equal(
            new DisplayPart(DisplayPartKind.Code, "📁 rg-demo"),
            new DisplayPart(DisplayPartKind.Text, " in subscription "),
            new DisplayPart(DisplayPartKind.Code, "🔑 Production"));

    [Test]
    public void EscapesInsideCodeSpans_AreUndone()
        => Parts(@"`a\|b \`c\` d\\e &amp; f<br/>g`").Should().Equal(new DisplayPart(DisplayPartKind.Code, "a|b `c` d\\e & f\ng"));

    [Test]
    public void HtmlCodeElements_AreDecoded()
        => Parts("<code>👤 Jane &amp; Co</code> → <b><code>&#96;x&#96;</code></b>").Should().Equal(
            new DisplayPart(DisplayPartKind.Code, "👤 Jane & Co"),
            new DisplayPart(DisplayPartKind.Text, " → "),
            new DisplayPart(DisplayPartKind.Code, "`x`"));

    [Test]
    public void LiteralBreakTagInsideCodeSpan_StaysText()
        => Parts("`<br>`").Should().Equal(new DisplayPart(DisplayPartKind.Code, "<br>"));

    [Test]
    [Arguments("*Imported*")]
    [Arguments("`unclosed")]
    [Arguments("<a href=\"x\">link</a>")]
    [Arguments("<code>nested <b>tag</b></code>")]
    public void UnknownMarkup_IsNotRead(string markup) => MarkupDisplayParser.Parse(markup, markers: null).Should().BeNull();

    [Test]
    [Arguments("plain", true)]
    [Arguments("10.0.0.0/16", true)]
    [Arguments("*", true)]
    [Arguments("<br>", false)]
    [Arguments("a|b", false)]
    [Arguments("a&b", false)]
    [Arguments("line\nbreak", false)]
    public void CanReadBack_RejectsMarkupCharacters(string value, bool expected) => MarkupDisplayParser.CanReadBack(value).Should().Be(expected);

    private static IReadOnlyList<DisplayPart> Parts(string markup) => MarkupDisplayParser.Parse(markup, markers: null)!.Parts;
}
