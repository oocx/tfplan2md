using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the content of the hover popovers: the built-in port table, that a masked port is never explained (R7), and
/// that a large value's preview stays small whatever the size of the value (R8).
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.5.1).
/// </summary>
public partial class HtmlHoverContentTests
{
    [Test]
    [Arguments("port", true)]
    [Arguments("ports", true)]
    [Arguments("from_port", true)]
    [Arguments("security_rule[0].destination_port_range", true)]
    [Arguments("security_rule[\"allow-http\"].destination_port_ranges", true)]
    [Arguments("body.properties.configuration.ingress.targetPort", true)]
    [Arguments("frontendPorts[0]", true)]
    [Arguments("PORT", true)]
    [Arguments("HTTP_PORT", true)]
    [Arguments("app_settings.WEBSITES_PORT", true)]
    [Arguments("HTTPSPort", true)]
    [Arguments("EXPORT_DIR", false)]
    [Arguments("IMPORTS", false)]
    [Arguments("transport", false)]
    [Arguments("support_url", false)]
    [Arguments("report_name", false)]
    [Arguments("portal_url", false)]
    [Arguments("", false)]
    public void IsPortAttribute_MatchesThePortWordOfTheLastSegment(string path, bool expected)
        => WellKnownPorts.IsPortAttribute(path).Should().Be(expected);

    [Test]
    public void Explain_DescribesSinglePortsListsAndRanges()
    {
        WellKnownPorts.Explain("22").Should().Equal(("22", "SSH: encrypted remote shell, also SFTP and SCP"));
        WellKnownPorts.Explain("\"3389\"").Should().Equal(("3389", "RDP: Windows Remote Desktop"));
        WellKnownPorts.Explain("80, 443").Should().Equal(("80", "HTTP: unencrypted web traffic"), ("443", "HTTPS: web traffic over TLS"));
        WellKnownPorts.Explain("1433-1434").Should().Equal(("1433–1434", "Includes 1433 Microsoft SQL Server; 1434 SQL Server Browser service"));
        WellKnownPorts.Explain("5985-5986")![0].Text.Should().Contain("WinRM");
    }

    [Test]
    public void Explain_CountsTheWellKnownPortsOfAWideRangeAfterTheFirstFive()
    {
        var entry = WellKnownPorts.Explain("0-65535")!.Single();

        entry.Ports.Should().Be("0–65535");
        entry.Text.Should().StartWith("Includes 20 FTP data transfer").And.MatchRegex("; and [0-9]+ more well-known ports$");
        entry.Text.Split("; ").Length.Should().Be(WellKnownPorts.MaxListedInRange + 1);
    }

    [Test]
    [Arguments("*")]
    [Arguments("Tcp")]
    [Arguments("12345")]
    [Arguments("22,*")]
    [Arguments("70000")]
    [Arguments("443-80")]
    [Arguments("(known after apply)")]
    [Arguments("(sensitive)")]
    [Arguments("")]
    public void Explain_ReturnsNothingForOtherValues(string value)
        => WellKnownPorts.Explain(value).Should().BeNull();

    /// <summary>A masked port is never explained: the explanation would name the port (R7).</summary>
    [Test]
    public void SensitivePort_IsNeverExplained()
    {
        var html = Render("""
            {
              "address": "example_service.api",
              "mode": "managed",
              "type": "example_service",
              "name": "api",
              "provider_name": "registry.terraform.io/example/example",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": { "admin_port": "3389", "ssh_port": "22" },
                "after_unknown": {},
                "before_sensitive": false,
                "after_sensitive": { "admin_port": true }
              }
            }
            """);

        html.Should().Contain("<th scope=\"row\">admin_port</th><td><code data-kind=\"sensitive\">(sensitive)</code></td>");
        html.Should().Contain("aria-label=\"22, explain port\"");
        html.Should().NotContain("3389").And.NotContain("RDP");
    }

    /// <summary>The preview of a large value holds a few short lines, however large the value is (R8).</summary>
    [Test]
    public void LargeValuePreview_IsBounded()
    {
        var value = string.Join("\\n", Enumerable.Range(0, 2_000).Select(line => $"line {line} " + new string('x', 500)));
        var html = Render($$"""
            {
              "address": "terraform_data.big",
              "mode": "managed",
              "type": "terraform_data",
              "name": "big",
              "provider_name": "terraform.io/builtin/terraform",
              "change": { "actions": ["create"], "before": null, "after": { "input": "{{value}}" }, "after_unknown": {}, "before_sensitive": false, "after_sensitive": {} }
            }
            """);

        var preview = PreviewRegex().Match(html);
        preview.Success.Should().BeTrue(because: "the large value has a hover preview");
        var lines = LineRegex().Matches(preview.Value).Select(match => match.Groups[1].Value).ToList();
        lines.Should().HaveCount(6).And.AllSatisfy(line => line.Should().EndWith("…").And.HaveLength(101));
        preview.Value.Should().Contain("… 1994 lines more; follow the link for the full value.");
        Encoding.UTF8.GetByteCount(preview.Value).Should().BeLessThan(1_500);
    }

    /// <summary>A change previews its first changed lines, with their markers.</summary>
    [Test]
    public void LargeValuePreview_OfAChange_ShowsTheChangedLines()
    {
        var before = string.Join("\\n", Enumerable.Range(0, 20).Select(line => $"line {line}"));
        var after = before.Replace("line 12", "line twelve", StringComparison.Ordinal);
        var preview = PreviewRegex().Match(Render(Update(before, after))).Value;

        preview.Should().Contain("first changed lines, 2 lines changed")
            .And.Contain("<del>- line 12\n</del><ins>+ line twelve\n</ins>")
            .And.NotContain("line 0");
    }

    /// <summary>A two-sided value without changed lines, here JSON that is equal once indented, previews its first lines.</summary>
    [Test]
    public void LargeValuePreview_WithoutChangedLines_ShowsTheFirstLines()
    {
        var keys = string.Join(",", Enumerable.Range(0, 30).Select(key => $"\\\"key{key}\\\":{key}"));
        var spaced = string.Join(", ", Enumerable.Range(0, 30).Select(key => $"\\\"key{key}\\\": {key}"));
        var preview = PreviewRegex().Match(Render(Update("{" + keys + "}", "{" + spaced + "}"))).Value;

        preview.Should().Contain("first lines of 32 lines").And.Contain("<span>{\n</span>");
        LineRegex().Matches(preview).Should().HaveCount(6);
    }

    /// <summary>
    /// Returns an in-place update of a <c>terraform_data</c> input.
    /// </summary>
    /// <param name="before">The input before, escaped for JSON.</param>
    /// <param name="after">The input after, escaped for JSON.</param>
    /// <returns>The resource change JSON.</returns>
    private static string Update(string before, string after) => $$"""
        {
          "address": "terraform_data.big",
          "mode": "managed",
          "type": "terraform_data",
          "name": "big",
          "provider_name": "terraform.io/builtin/terraform",
          "change": { "actions": ["update"], "before": { "input": "{{before}}" }, "after": { "input": "{{after}}" }, "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {} }
        }
        """;

    /// <summary>
    /// Renders a plan with one resource change.
    /// </summary>
    /// <param name="resource">The resource change JSON.</param>
    /// <returns>The HTML.</returns>
    private static string Render(string resource)
    {
        var plan = new TerraformPlanParser().Parse($$"""
            { "format_version": "1.2", "terraform_version": "1.14.0", "resource_changes": [ {{resource}} ] }
            """);
        return HtmlTestSupport.Render(plan, mappingPath: null).Html;
    }

    [GeneratedRegex("<div class=\"value-popover\" popover=\"hint\" id=\"lvp-[^\"]+\"[^>]*>.*?</div>", RegexOptions.Singleline, 1000)]
    private static partial Regex PreviewRegex();

    [GeneratedRegex("<span>([^<]*)\n</span>", RegexOptions.None, 1000)]
    private static partial Regex LineRegex();
}
