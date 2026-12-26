using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.RenderTargets.Bitbucket;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Terraform117.Terraform117TestSupport;

namespace Oocx.TfPlan2Md.Tests.Terraform117;

/// <summary>
/// Verifies the Checks section in both formats.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 2).
/// </summary>
public class CheckResultTests
{
    /// <summary>Verifies each kind of condition in the root module and in a child module, with a plan of Terraform 1.17.</summary>
    /// <param name="address">The address of the checked object.</param>
    /// <param name="message">The message in markdown.</param>
    /// <param name="htmlId">The id of the card the address links to, or <c>null</c>.</param>
    [Test]
    [Arguments("module.web.check.health", "Child check failed.", null)]
    [Arguments("module.web.output.zone", "Child output condition failed.", null)]
    [Arguments("module.web.terraform_data.post", "Child postcondition failed.", "r-module-web-terraform_data-post")]
    [Arguments("module.web.terraform_data.pre", "Child precondition failed.", "r-module-web-terraform_data-pre")]
    [Arguments("module.web.var.zone", "Zone 9 does not exist.", null)]
    [Arguments("output.days", "Root output condition failed.", null)]
    [Arguments("terraform_data.post[\"blue\"]", "Root postcondition failed for blue.", "r-terraform_data-post--blue--")]
    [Arguments("terraform_data.pre", "Root precondition failed.", "r-terraform_data-pre")]
    [Arguments("var.days", "Days must be more than 30.", null)]
    public void EachKindOfCondition_IsListed(string address, string message, string? htmlId)
    {
        var (markdown, html) = RenderFile("failed-conditions");

        markdown.Should().Contain($"| `{address}` | ❌ Failed | {message} |");
        var isInReport = htmlId is not null && html.Contains($"id=\"{htmlId}\"", StringComparison.Ordinal);
        var shown = isInReport ? $"<a href=\"#{htmlId}\" interestfor=\"rp-[01]\"><code>{Regex.Escape(address)}</code></a>" : $"<code>{Regex.Escape(address)}</code>";
        html.Should().MatchRegex($"<tr><th scope=\"row\">{shown}</th><td>❌ Failed</td><td>{Regex.Escape(message)}</td></tr>");
        html.Should().Contain("<li>🧪 <a href=\"#checks-heading\">10 checks failed</a></li>");
    }

    /// <summary>Verifies all results, a message for several conditions, and text with markup, with a plan of Terraform 1.17.</summary>
    [Test]
    public void AllResults_AreCountedAndFailuresListed()
    {
        var (markdown, html) = RenderFile("checks");

        const string counts = "❌ 3 failed · ⚠️ 1 not evaluated · ⏳ 1 known after apply · ✅ 7 passed";
        markdown.Should().Contain($"\n## 🧪 Checks\n\n{counts}\n\n| Check | Result | Message |\n| ----- | ------ | ------- |\n")
            .And.Contain("| `check.certificate` | ❌ Failed | Renew it this week.<br/>The certificate of shop.example.com expires in 5 days. |")
            .And.Contain("| `check.not_evaluated` | ⚠️ Not evaluated | No message. The pipeline log may explain it. |")
            .And.Contain("| `check.secret` | ❌ Failed | No message. The pipeline log may explain it. |")
            .And.Contain("The module \\*\\*should\\*\\* use &lt;b&gt;TLS 1.3&lt;/b&gt; &#124; not \\`1.2\\`.");
        html.Should().Contain($"<h2 id=\"checks-heading\">🧪 Checks</h2><p>{counts}</p>")
            .And.Contain("<td>Renew it this week.<br>The certificate of shop.example.com expires in 5 days.</td>")
            .And.Contain("<td>⚠️ Not evaluated</td><td>No message. The pipeline log may explain it.</td>")
            .And.Contain("The module **should** use &lt;b&gt;TLS 1.3&lt;/b&gt; | not `1.2`.");
        (markdown + html).Should().NotContain("SENTINEL");
    }

    /// <summary>Verifies that the section stands between the summary and the resources, in both templates.</summary>
    [Test]
    public void Section_FollowsTheSummary()
    {
        var (markdown, html) = RenderFile("checks");
        var (summary, _) = RenderFile("checks", "--template", "summary");

        Headings(markdown, "\n## ").Take(3).Should().Equal("Summary", "🧪 Checks", "Resource Changes");
        Headings(summary, "\n## ").Should().StartWith(["Summary", "🧪 Checks"]);
        html.IndexOf("id=\"summary-heading\"", StringComparison.Ordinal).Should().BeLessThan(html.IndexOf("id=\"checks-heading\"", StringComparison.Ordinal));
        html.IndexOf("id=\"checks-heading\"", StringComparison.Ordinal).Should().BeLessThan(html.IndexOf("<article", StringComparison.Ordinal));
    }

    /// <summary>Verifies that a plan without failures looks as if it had no checks.</summary>
    /// <param name="checks">The value of <c>checks</c>.</param>
    [Test]
    [Arguments("null")]
    [Arguments("[]")]
    [Arguments("[null]")]
    [Arguments("""[{"address":{"to_display":"check.a"},"status":"pass","instances":[{"address":{"to_display":"check.a"},"status":"pass"}]}]""")]
    [Arguments("""[{"address":{"to_display":"check.a"},"status":"unknown","instances":[{"address":{"to_display":"check.a"},"status":"unknown"}]}]""")]
    [Arguments("""[{"address":{"to_display":"check.a"},"status":"a_new_status"}]""")]
    [Arguments("""[{"address":null,"status":null,"instances":null}]""")]
    public void NothingFailed_HasNoSection(string checks)
    {
        var (markdown, html) = RenderJson(PlanWithChecks(checks));

        markdown.Should().NotContain("🧪");
        html.Should().NotContain("🧪").And.NotContain("checks-heading\"");
    }

    /// <summary>Verifies results that <c>terraform_data</c> cannot produce, or that a future plan may contain.</summary>
    /// <param name="check">One entry of <c>checks</c>.</param>
    /// <param name="row">The expected row in markdown.</param>
    [Test]
    [Arguments("""{"address":{"to_display":"check.a"},"status":"fail"}""", "| `check.a` | ❌ Failed | No message. The pipeline log may explain it. |")]
    [Arguments("""{"address":{"to_display":"check.a"},"status":"error","instances":[]}""", "| `check.a` | ⚠️ Not evaluated | No message. The pipeline log may explain it. |")]
    [Arguments("""{"address":{"to_display":"check.a"},"status":"fail","instances":[{"status":"fail","problems":[{"message":""}]}]}""", "| `check.a` | ❌ Failed | No message. The pipeline log may explain it. |")]
    [Arguments("""{"address":{"to_display":"check.a"},"status":"fail","instances":[{"address":{"to_display":"check.a[0]"},"status":"fail","problems":[{"message":"One"},{"message":null}]}]}""", "| `check.a[0]` | ❌ Failed | One<br/>No message. The pipeline log may explain it. |")]
    [Arguments("""{"address":{"to_display":"check.a"},"status":"error","instances":[{"address":{"to_display":"check.a[0]"},"status":"error","problems":[{"message":"One"}]}]}""", "| `check.a[0]` | ⚠️ Not evaluated | One<br/>Another condition could not be evaluated. The pipeline log may explain it. |")]
    [Arguments("""{"address":{"to_display":"check.a"},"status":"fail","instances":[{"address":{"to_display":"check.a[0]"},"status":"pass"}]}""", "| `check.a` | ❌ Failed | No message. The pipeline log may explain it. |")]
    [Arguments("""{"status":"fail"}""", "| `(unknown address)` | ❌ Failed | No message. The pipeline log may explain it. |")]
    [Arguments("""{"address":{"to_display":"check.a"},"status":"fail","instances":[{"status":"fail","problems":[{"message":"# One\r\n- two\n<script>x</script>"}]}]}""", "| `check.a` | ❌ Failed | # One<br/>- two<br/>&lt;script&gt;x&lt;/script&gt; |")]
    public void UnusualResult_IsListed(string check, string row)
    {
        var (markdown, html) = RenderJson(PlanWithChecks($"[{check}]"));

        markdown.Should().Contain(row);
        html.Should().Contain("checks-heading").And.NotContain("<script>x");
    }

    /// <summary>Verifies that an address with a pipe stays in its cell on every platform.</summary>
    /// <param name="target">The render target.</param>
    /// <param name="cell">The expected cell.</param>
    [Test]
    [Arguments("github", "<code>terraform&#95;data.app&#91;&#34;a&#124;b&#34;&#93;</code>")]
    [Arguments("azuredevops", "<code>terraform&#95;data.app&#91;&#34;a&#124;b&#34;&#93;</code>")]
    [Arguments("bitbucket", "`terraform_data.app[\"a\\|b\"]`")]
    public void AddressWithPipe_StaysInItsCell(string target, string cell)
    {
        var (markdown, _) = RenderJson(
            PlanWithChecks("""[{"address":{"to_display":"terraform_data.app[\"a|b\"]"},"status":"fail"}]"""),
            "--render-target",
            target);

        if (target == "bitbucket")
        {
            markdown = BitbucketMarkdownPostProcessor.Process(markdown);
        }

        markdown.Should().Contain($"| {cell} | ❌ Failed | No message. The pipeline log may explain it. |");
    }

    /// <summary>Verifies the verdict: failures link to the section, and results without an evaluation are named on their own.</summary>
    /// <param name="status">The result.</param>
    /// <param name="text">The text of the link.</param>
    [Test]
    [Arguments("fail", "1 check failed")]
    [Arguments("error", "1 check was not evaluated")]
    public void Verdict_LinksToTheSection(string status, string text)
    {
        var (_, html) = RenderJson(PlanWithChecks($$"""[{"address":{"to_display":"check.a"},"status":"{{status}}"}]"""));

        html.Should().Contain($"<li>🧪 <a href=\"#checks-heading\">{text}</a></li>");
    }

    /// <summary>Verifies that a wrong type is reported like in the other parts of a plan.</summary>
    /// <param name="checks">The value of <c>checks</c>.</param>
    [Test]
    [Arguments("\"text\"")]
    [Arguments("""[{"status":1}]""")]
    [Arguments("""[{"instances":{}}]""")]
    [Arguments("""[{"instances":[{"problems":[{"message":{}}]}]}]""")]
    public void WrongType_IsReported(string checks)
    {
        var parse = () => new TerraformPlanParser().Parse(PlanWithChecks(checks));

        parse.Should().Throw<TerraformPlanParseException>();
    }

    /// <summary>Verifies that check results alone do not make a JSON document a plan, because a state file has them too.</summary>
    [Test]
    public void StateWithChecks_IsNotAPlan()
    {
        var parse = () => new TerraformPlanParser().Parse("""{"format_version":"1.0","terraform_version":"1.17.3","values":{},"checks":[]}""");

        parse.Should().Throw<TerraformPlanParseException>();
    }

    /// <summary>Creates a plan with check results and one new resource.</summary>
    /// <param name="checks">The value of <c>checks</c>.</param>
    /// <returns>The plan JSON.</returns>
    private static string PlanWithChecks(string checks) => PlanWith("""["create"]""", morePlan: $", \"checks\": {checks}");

    /// <summary>Returns the headings of a markdown report.</summary>
    /// <param name="markdown">The report.</param>
    /// <param name="marker">The start of a heading line.</param>
    /// <returns>The texts.</returns>
    private static IEnumerable<string> Headings(string markdown, string marker)
        => markdown.Split(marker).Skip(1).Select(part => part.Split('\n')[0]);
}
