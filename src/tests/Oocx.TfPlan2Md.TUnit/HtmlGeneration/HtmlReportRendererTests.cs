using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Assets;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using Oocx.TfPlan2Md.Tests.TestData;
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
        var html = RenderDemo();

        html.Should().StartWith("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\"")
            .And.EndWith("</script></body></html>")
            .And.Contain("<title>Terraform Plan Report</title>")
            .And.Contain("<h1>Terraform Plan Report</h1>");
    }

    [Test]
    public void Render_CspAllowsExactlyTheEmbeddedStylesheetAndScript()
    {
        var html = RenderDemo();

        var csp = CspRegex().Match(html);
        csp.Success.Should().BeTrue();
        var styles = StyleRegex().Matches(html);
        styles.Should().ContainSingle();
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(styles[0].Groups[1].Value)));
        var scripts = ScriptRegex().Matches(html);
        scripts.Should().ContainSingle();
        var scriptHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(scripts[0].Groups[1].Value)));
        csp.Groups[1].Value.Should().Be($"default-src 'none'; img-src data:; style-src 'sha256-{hash}'; script-src 'sha256-{scriptHash}'; base-uri 'none'; form-action 'none'");
    }

    [Test]
    public void Render_HasNoExternalReferencesAndOnlyTheEmbeddedScript()
    {
        var html = RenderDemo();

        html.Should().NotContainAny(["<link", "<iframe", "<img", " src=", " style=", "url("]);
        ScriptRegex().Matches(html).Should().ContainSingle().Which.Groups[1].Value.Should().Be(EmbeddedScript.Js);
        EventAttributeRegex().IsMatch(html).Should().BeFalse();
        ExternalHrefRegex().IsMatch(html).Should().BeFalse(because: "links only point inside the document");
    }

    [Test]
    public void Render_HostileTitle_IsEncoded()
    {
        var html = Render(Path.Combine("TestData", "minimal-plan.json"), "--report-title", "</title><script>alert(1)</script>");

        html.Should().Contain("<title>&lt;/title&gt;&lt;script&gt;alert(1)&lt;/script&gt;</title>")
            .And.NotContain("<script>alert");
        ScriptRegex().Matches(html).Should().ContainSingle(because: "the only script is the embedded one");
    }

    private static string RenderDemo()
        => Render(DemoPaths.DemoPlanPath);

    private static string Render(string planPath, params string[] args)
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(planPath));
        return HtmlTestSupport.Render(plan, mappingPath: null, args).Html;
    }

    [GeneratedRegex("<script>(.*?)</script>", RegexOptions.Singleline, 1000)]
    private static partial Regex ScriptRegex();

    [GeneratedRegex("href=\"(?!#)", RegexOptions.None, 1000)]
    private static partial Regex ExternalHrefRegex();

    [GeneratedRegex("<meta http-equiv=\"Content-Security-Policy\" content=\"([^\"]*)\">", RegexOptions.None, 1000)]
    private static partial Regex CspRegex();

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline, 1000)]
    private static partial Regex StyleRegex();

    [GeneratedRegex(@"\son[a-z]+=", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex EventAttributeRegex();
}
