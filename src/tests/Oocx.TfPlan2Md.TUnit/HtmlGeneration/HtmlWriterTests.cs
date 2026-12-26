using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting.Masking;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests that <see cref="HtmlWriter"/> encodes by default and refuses markup the report must never contain.
/// Related feature: docs/features/171-html-output/architecture.md (§3.4, <c>HtmlWriter</c> and Security).
/// </summary>
public class HtmlWriterTests
{
    [Test]
    public void Text_HostileInput_IsEncoded()
    {
        var html = new HtmlWriter().Start("p").Text("</p><script>alert('x')</script> & \"q\"").End().Finish();

        html.Should().Be("<p>&lt;/p&gt;&lt;script&gt;alert('x')&lt;/script&gt; &amp; \"q\"</p>");
    }

    [Test]
    public void Attribute_HostileValue_IsEncodedAndStaysInsideTheQuotes()
    {
        var html = new HtmlWriter().Start("p").Attribute("title", "\" onclick=\"x()\" <b>&").End().Finish();

        html.Should().Be("<p title=\"&quot; onclick=&quot;x()&quot; &lt;b&gt;&amp;\"></p>");
    }

    [Test]
    public void Text_SensitiveValueToken_RendersAsPlaceholder()
    {
        var token = SensitiveValueTokens.Create();

        var html = new HtmlWriter().Start("p").Attribute("title", token).Text($"value {token}").End().Finish();

        html.Should().Be("<p title=\"(sensitive)\">value (sensitive)</p>");
    }

    [Test]
    public void Text_CharactersHtmlDoesNotAllow_BecomeReplacementCharacters()
    {
        var html = new HtmlWriter().Start("p").Text("a\0b\u0001c\u007Fd\u0085e\uFFFEf\uD800g\uDC00h\t\n\r😀 \u2028\U0001FFFEi\U0010FFFF").End().Finish();

        html.Should().Be("<p>a\uFFFDb\uFFFDc\uFFFDd\uFFFDe\uFFFDf\uFFFDg\uFFFDh\t\n\r😀 \u2028\uFFFDi\uFFFD</p>");
    }

    [Test]
    public void Write_NestedAndVoidElements_ProducesMatchingTags()
    {
        var html = new HtmlWriter()
            .Doctype()
            .Start("details").Attribute("open").Attribute("data-action", "delete")
            .Start("summary").Text("s").End()
            .Void("br")
            .Start("a").Attribute("href", "#module-root").Text("link").End()
            .End()
            .Finish();

        html.Should().Be("<!DOCTYPE html><details open data-action=\"delete\"><summary>s</summary><br><a href=\"#module-root\">link</a></details>");
    }

    [Test]
    [Arguments("script")]
    [Arguments("style")]
    [Arguments("link")]
    [Arguments("base")]
    [Arguments("iframe")]
    [Arguments("object")]
    [Arguments("embed")]
    [Arguments("noscript")]
    [Arguments("Div")]
    [Arguments("p onclick")]
    [Arguments("p>")]
    [Arguments("")]
    public void Start_RefusedOrInvalidElement_Throws(string name)
    {
        var start = () => new HtmlWriter().Start(name);

        start.Should().Throw<ArgumentException>();
    }

    [Test]
    [Arguments("onclick", "x()")]
    [Arguments("onload", "x()")]
    [Arguments("style", "color:red")]
    [Arguments("src", "https://example.com/a.png")]
    [Arguments("srcset", "a.png 1x")]
    [Arguments("srcdoc", "<p>")]
    [Arguments("action", "https://example.com")]
    [Arguments("formaction", "https://example.com")]
    [Arguments("href", "https://example.com")]
    [Arguments("href", "javascript:alert(1)")]
    [Arguments("href", "")]
    [Arguments("data-x\"", "v")]
    [Arguments("Title", "v")]
    public void Attribute_RefusedOrInvalid_Throws(string name, string value)
    {
        var attribute = () => new HtmlWriter().Start("a").Attribute(name, value);

        attribute.Should().Throw<ArgumentException>();
    }

    [Test]
    public void Attribute_BooleanHref_Throws()
    {
        var attribute = () => new HtmlWriter().Start("a").Attribute("href");

        attribute.Should().Throw<ArgumentException>();
    }

    [Test]
    public void Attribute_AfterContent_Throws()
    {
        var attribute = () => new HtmlWriter().Start("p").Text("t").Attribute("title", "v");

        attribute.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void StartAndVoid_WrongKindOfElement_Throws()
    {
        var startVoid = () => new HtmlWriter().Start("meta");
        var voidWithContent = () => new HtmlWriter().Void("p");

        startVoid.Should().Throw<ArgumentException>();
        voidWithContent.Should().Throw<ArgumentException>();
    }

    [Test]
    public void StartDocumentationLink_MicrosoftDocumentation_OpensANewTabWithoutAReferrer()
    {
        var html = new HtmlWriter().StartDocumentationLink("https://learn.microsoft.com/rest/api/x?a=1&b=\"2").Text("docs").End().Finish();

        html.Should().Be("<a href=\"https://learn.microsoft.com/rest/api/x?a=1&amp;b=&quot;2\" target=\"_blank\" rel=\"noopener noreferrer\">docs</a>");
    }

    [Test]
    [Arguments("http://learn.microsoft.com/rest")]
    [Arguments("https://learn.microsoft.com.example.org/")]
    [Arguments("https://example.org/https://learn.microsoft.com/")]
    [Arguments("javascript:alert(1)")]
    [Arguments("")]
    public void StartDocumentationLink_AnyOtherAddress_Throws(string url)
    {
        var link = () => new HtmlWriter().StartDocumentationLink(url);

        link.Should().Throw<ArgumentException>();
    }

    [Test]
    public void Doctype_NotFirst_Throws()
    {
        var doctype = () => new HtmlWriter().Start("p").Doctype();

        doctype.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void EndAndFinish_UnbalancedElements_Throw()
    {
        var end = () => new HtmlWriter().End();
        var finish = () => new HtmlWriter().Start("main").Start("p").Finish();

        end.Should().Throw<InvalidOperationException>();
        finish.Should().Throw<InvalidOperationException>().WithMessage("*main, p*");
    }
}
