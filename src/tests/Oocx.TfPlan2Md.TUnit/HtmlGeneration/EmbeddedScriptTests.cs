using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using JsonEmbedGenerator;
using Oocx.TfPlan2Md.HtmlGeneration.Assets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the embedded report script and its build step: the CSP hash matches the content, and the script keeps the
/// rules of §3.4 (no storage, cookies, origin, network or HTML parsing, text through textContent only).
/// Related feature: docs/features/171-html-output/architecture.md (§3.4 Security, §3.5.1).
/// </summary>
public class EmbeddedScriptTests
{
    [Test]
    public void Sha256_MatchesTheScript_AndTheCspAllowsIt()
    {
        var expected = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(EmbeddedScript.Js)));

        EmbeddedScript.Sha256.Should().Be(expected);
        ReportAssets.ContentSecurityPolicy.Should().Contain($"script-src 'sha256-{expected}'");
    }

    [Test]
    public void Js_UsesNoStorageNetworkOrHtmlParsing()
    {
        EmbeddedScript.Js.Should().NotContainAny(
        [
            "localStorage", "sessionStorage", "indexedDB", "cookie", "origin", "fetch(", "XMLHttpRequest", "WebSocket",
            "EventSource", "sendBeacon", "import(", "eval(", "Function(", "innerHTML", "outerHTML", "insertAdjacentHTML",
            "document.write", "setAttribute(\"on", "javascript:", "http:", "https:",
        ]);
    }

    [Test]
    public void Js_IsMinifiedWithoutCommentLines()
    {
        EmbeddedScript.Js.Split('\n').Should().NotContain(line => line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal) || line != line.Trim());
        EmbeddedScript.Js.Should().StartWith("(function () {");
    }

    [Test]
    [Arguments("a();\n</SCRIPT>", "ScriptEndTag")]
    [Arguments("a(\"<!--\");", "ScriptEndTag")]
    [Arguments("a(); /* b */", "BlockComment")]
    [Arguments("a(); // b", "None")]
    public void Check_RefusesWhatCouldEndTheScriptElementOrSurviveMinification(string script, string expected)
    {
        ScriptBundler.Check(script).ToString().Should().Be(expected);
    }

    [Test]
    public void Minify_DropsCommentAndEmptyLines_AndTrimsTheRest()
    {
        ScriptBundler.Minify("// header\r\n  var a = 1; // kept\n\n    // indented comment\n  b(\"// in a string\");\n")
            .Should().Be("var a = 1; // kept\nb(\"// in a string\");");
    }
}
