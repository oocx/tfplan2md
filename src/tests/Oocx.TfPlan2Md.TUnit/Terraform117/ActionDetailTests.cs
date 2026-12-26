using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Terraform117.Terraform117TestSupport;

namespace Oocx.TfPlan2Md.Tests.Terraform117;

/// <summary>
/// Verifies the details that Terraform 1.16 added to actions, in both formats.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 4).
/// </summary>
public class ActionDetailTests
{
    /// <summary>Verifies the effect of a failing action.</summary>
    /// <param name="name">The name of the action.</param>
    /// <param name="text">The expected text, or <c>null</c> when nothing is shown.</param>
    [Test]
    [Arguments("tainting", "Stop and mark the resource as tainted")]
    [Arguments("short_taint", "Stop and mark the resource as tainted")]
    [Arguments("continuing", "Show a warning and continue")]
    [Arguments("future", "ActionOnFailureRetry")]
    [Arguments("orphan", "Stop and mark the resource as tainted")]
    [Arguments("halting", null)]
    [Arguments("short_halt", null)]
    [Arguments("unset", null)]
    public void OnFailure_IsShownUnlessItStopsTheRun(string name, string? text)
    {
        var (markdown, html) = RenderFile("actions-on-failure");
        var inMarkdown = Part(markdown, $"**action.example_notify.{name}**", "\n---");
        var inHtml = Part(html, $"<code>action.example_notify.{name}</code>", "</table>");

        if (text is null)
        {
            inMarkdown.Should().Contain("| Triggered by |").And.NotContain("If it fails");
            inHtml.Should().Contain("Triggered by").And.NotContain("If it fails");
            return;
        }

        inMarkdown.Should().Contain($"| If it fails | {text} |");
        inHtml.Should().Contain($"<th scope=\"row\">If it fails</th><td>{text}</td>");
    }

    /// <summary>Verifies that an invoked action names the resource it was called for, if the plan does.</summary>
    [Test]
    public void InvokedAction_NamesTheCallingResource()
    {
        var (markdown, html) = RenderFile("actions-invoke-calling-resource");

        Part(markdown, "**action.example_notify.called**", "\n---").Should().Contain("| Called for | `example_app.quiet` |");
        Part(markdown, "**action.example_notify.alone**", "\n---").Should().NotContain("Called for");
        Part(html, "<code>action.example_notify.called</code>", "</table>").Should()
            .MatchRegex("<th scope=\"row\">Called for</th><td><button [^>]*interestfor=\"rp-0\"[^>]*><code>example_app\\.quiet</code></button></td>", because: "the resource has a preview but no card");
        Part(html, "<code>action.example_notify.alone</code>", "</table>").Should().NotContain("Called for");
    }

    /// <summary>Verifies that the address links to the resource when the report contains it.</summary>
    [Test]
    public void CallingResourceInTheReport_IsLinked()
    {
        var (_, html) = RenderJson(PlanWith("""["update"]""", morePlan: """
            , "action_invocations": [{"address":"action.a.b","type":"a","name":"b","provider_name":"p","invoke_action_trigger":{"calling_resource_address":"terraform_data.app"}}]
            """));

        html.Should().Contain("<th scope=\"row\">Called for</th><td><a href=\"#r-terraform_data-app\" interestfor=\"rp-0\"><code>terraform_data.app</code></a></td>");
    }

    /// <summary>Returns the part of a report from a text to the next end mark.</summary>
    /// <param name="report">The report.</param>
    /// <param name="start">The text.</param>
    /// <param name="end">The end mark.</param>
    /// <returns>The part.</returns>
    private static string Part(string report, string start, string end)
    {
        var index = report.IndexOf(start, StringComparison.Ordinal);
        index.Should().BeGreaterThan(-1, because: $"the report contains {start}");
        return report[index..report.IndexOf(end, index, StringComparison.Ordinal)];
    }
}
