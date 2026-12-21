using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Behaviour of the Azure AD and Microsoft Graph HTML views: sensitive values, completeness and the identity options.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views, §3.4).
/// </summary>
public class HtmlEntraViewTests
{
    private const string AzureAdViews = "azuread-views-plan.json";
    private const string MsGraphViews = "msgraph-views-plan.json";
    private const string NewMemberId = "11111111-1111-4111-8111-111111111111";

    private static readonly string Mapping = Path.Combine("TestData", "Html", "azuread-views-principals.json");

    /// <summary>
    /// No value that Terraform marks sensitive on either side reaches the HTML: passwords, lists, members, URLs, body
    /// properties and whole bodies.
    /// </summary>
    [Test]
    [Arguments(AzureAdViews, "")]
    [Arguments(AzureAdViews, "--show-unchanged-values")]
    [Arguments(AzureAdViews, "--no-resolve-guids")]
    [Arguments(MsGraphViews, "")]
    [Arguments(MsGraphViews, "--show-unchanged-values")]
    [Arguments(MsGraphViews, "--no-resolve-guids")]
    public void EntraViewSecrets_NeverReachHtml(string planName, string extraArgs)
    {
        var plan = Load(planName);
        File.ReadAllText(Path.Combine("TestData", "Html", planName)).Should().Contain("SENTINEL-171");

        var (_, html) = HtmlTestSupport.Render(plan, Mapping, extraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        html.Should().NotContain("SENTINEL-171").And.Contain("(sensitive");
    }

    /// <summary>Every known, non-sensitive value of the view plans is shown.</summary>
    [Test]
    [Arguments(AzureAdViews)]
    [Arguments(MsGraphViews)]
    public void EntraViews_RenderAllKnownNonSensitiveLeafValues(string planName)
    {
        var plan = Load(planName);
        var (model, html) = HtmlTestSupport.Render(plan, Mapping, "--show-unchanged-values");

        // A value marked sensitive on one side only is hidden on both, as in markdown.
        var hidden = planName == AzureAdViews
            ? "azuread_user.jane | after.password"
            : "msgraph_resource.hook | after.body.notificationUrl";

        AttributeCompletenessTestSupport.FindUnexpectedMissingLeaves(
                planName,
                plan,
                model,
                HtmlTestSupport.ResourceTextByAddress(html),
                AzureMappingFileLoader.Load(Mapping, diagnosticContext: null),
                showUnchangedValues: false)
            .Select(f => $"{f.ResourceAddress} | {f.Side}.{f.Path}")
            .Should().Equal(hidden);
    }

    /// <summary>With identity resolution off, a mapped member shows its name and its ID side by side.</summary>
    [Test]
    public void GroupMembers_WithoutIdentityResolution_ShowNameAndId()
    {
        var table = Members(Mapping, "--no-resolve-guids");

        table.Should().Contain("Break Glass Account</code> <code>" + NewMemberId + "</code>")
            .And.NotContain("popovertarget", because: "no popover hides the ID");
    }

    /// <summary>Without a mapping, a member the plan does not name shows its ID.</summary>
    [Test]
    public void GroupMembers_WithoutMapping_ShowTheId()
        => Members(mappingPath: null).Should().Contain(NewMemberId + "</code>");

    /// <summary>A mapped ID that is no GUID resolves by the mapping, as on the summary lines.</summary>
    [Test]
    public void GroupMembers_ResolveMappedIdsThatAreNoGuids()
    {
        var plan = Load(Path.Combine("..", "azuread-group-members-plan.json"));

        var (_, html) = HtmlTestSupport.Render(plan, Path.Combine("TestData", "principal-mapping-azuread.json"));

        var table = html[html.IndexOf("<section class=\"member-table\"", StringComparison.Ordinal)..];
        table = table[..table.IndexOf("</section>", StringComparison.Ordinal)];
        table.Should().Contain("John Smith").And.Contain("Priya Patel").And.Contain("1 unchanged member not shown.");
    }

    private static string Members(string? mappingPath, params string[] args)
    {
        var (_, html) = HtmlTestSupport.Render(Load(AzureAdViews), mappingPath, args);
        var start = html.IndexOf("aria-label=\"Members of azuread_group.platform\"", StringComparison.Ordinal);
        start.Should().BeGreaterThan(0);
        return html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)];
    }

    private static TerraformPlan Load(string planName)
        => new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", planName)));
}
