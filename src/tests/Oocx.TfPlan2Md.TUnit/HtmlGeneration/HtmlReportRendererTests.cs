using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the minimal self-contained document of §3.7 step 1: doctype, charset, CSP meta tag with the stylesheet hash,
/// one embedded stylesheet, no external references, and an encoded title.
/// Related feature: docs/features/171-html-output/specification.md (R4); architecture.md (§3.4, §3.6).
/// </summary>
public partial class HtmlReportRendererTests
{
    [Test]
    public void Render_WritesACompleteDocumentFrame()
    {
        var html = new HtmlReportRenderer().Render(reportTitle: null);

        html.Should().StartWith("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\"")
            .And.EndWith("</main></body></html>")
            .And.Contain("<title>Terraform Plan Report</title>")
            .And.Contain("<h1>Terraform Plan Report</h1>");
    }

    [Test]
    public void Render_CspAllowsExactlyTheEmbeddedStylesheet()
    {
        var html = new HtmlReportRenderer().Render(reportTitle: null);

        var csp = CspRegex().Match(html);
        csp.Success.Should().BeTrue();
        var styles = StyleRegex().Matches(html);
        styles.Should().ContainSingle();
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(styles[0].Groups[1].Value)));
        csp.Groups[1].Value.Should().Be($"default-src 'none'; img-src data:; style-src 'sha256-{hash}'; script-src 'none'; base-uri 'none'; form-action 'none'");
    }

    [Test]
    public void Render_HasNoExternalReferencesOrScripts()
    {
        var html = new HtmlReportRenderer().Render(reportTitle: null);

        html.Should().NotContainAny(["http:", "https:", "<link", "<script", " src=", " style=", "url("]);
        EventAttributeRegex().IsMatch(html).Should().BeFalse();
    }

    [Test]
    public void Render_HostileTitle_IsEncoded()
    {
        var html = new HtmlReportRenderer().Render("</title><script>alert(1)</script>");

        html.Should().Contain("<title>&lt;/title&gt;&lt;script&gt;alert(1)&lt;/script&gt;</title>")
            .And.NotContain("<script");
    }

    [GeneratedRegex("<meta http-equiv=\"Content-Security-Policy\" content=\"([^\"]*)\">", RegexOptions.None, 1000)]
    private static partial Regex CspRegex();

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline, 1000)]
    private static partial Regex StyleRegex();

    [GeneratedRegex(@"\son[a-z]+=", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex EventAttributeRegex();
}
