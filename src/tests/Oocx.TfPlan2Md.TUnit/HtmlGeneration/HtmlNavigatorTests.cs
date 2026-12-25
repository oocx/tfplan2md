using System.Text.Json.Nodes;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the entries of the HTML report's navigator: labels, change counts and findings marks.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 module/resource navigator).
/// </summary>
public class HtmlNavigatorTests
{
    [Test]
    public void Entry_LeadsWithTheName_AndLeavesOutOnlyTheMostCommonProviderPrefix()
    {
        var nav = Navigator(Plan(
            Resource("azurerm_subnet.app", "azurerm_subnet"),
            Resource("azurerm_subnet.db[\"a.b\"]", "azurerm_subnet"),
            Resource("random_password.db", "random_password"),
            Resource("data.azurerm_client_config.me", "azurerm_client_config")));

        nav.Should().Contain("title=\"azurerm_subnet.app\"><span><em>app</em> <small>subnet</small></span></a>");
        nav.Should().Contain("<em>db[\"a.b\"]</em> <small>subnet</small>", because: "a dot in an instance key does not split the name");
        nav.Should().Contain("<em>db</em> <small>random_password</small>", because: "another provider's type keeps its prefix");
        nav.Should().Contain("<em>me</em> <small>data.client_config</small>", because: "the mode is not part of the prefix");
    }

    [Test]
    public void Entry_TypeWithoutPrefix_KeepsItsType()
        => Navigator(Plan(Resource("thing.one", "thing"))).Should().Contain("<em>one</em> <small>thing</small>");

    /// <summary>Verifies that the tooltip is the full address, so equal names in different modules can be told apart.</summary>
    [Test]
    public void Entry_Tooltip_IsTheFullAddress()
    {
        var resource = Resource("module.network.azurerm_subnet.app", "azurerm_subnet", "delete");
        resource["module_address"] = "module.network";
        resource["deposed"] = "abcd1234";

        Navigator(Plan(resource)).Should().Contain("title=\"module.network.azurerm_subnet.app (deposed abcd1234)\"");
    }

    [Test]
    public void Entry_DeposedObject_ShowsItsKey()
    {
        var resource = Resource("azurerm_subnet.app", "azurerm_subnet", "delete");
        resource["deposed"] = "abcd1234";

        Navigator(Plan(resource)).Should().Contain("<em>app (deposed abcd1234)</em> <small>subnet</small>");
    }

    [Test]
    public void Module_ShowsCountsAndMix_RiskiestFirst()
        => Navigator(Plan(Resource("a_b.one", "a_b"), Resource("a_b.two", "a_b"), Resource("a_b.old", "a_b", "delete")))
            .Should().Contain("<span class=\"counts\"><span data-action=\"delete\" title=\"Destroy\">1</span><span data-action=\"create\" title=\"Add\">2</span></span>"
                + "<span class=\"mix\" aria-hidden=\"true\"><i data-action=\"delete\" data-n=\"1\"></i><i data-action=\"create\" data-n=\"2\"></i></span></summary>");

    [Test]
    public void Findings_MarkTheEntryAndItsModule_WithTheHighestSeverity()
    {
        const string app = "azurerm_subnet.app";
        var nav = Navigator(Plan(Resource(app, "azurerm_subnet"), Resource("azurerm_subnet.db", "azurerm_subnet")), (app, "5.0"), (app, "9.5"), (app, "5.1"));

        const string mark = "<b data-severity=\"critical\" title=\"Findings: 1 critical, 2 medium\">3</b>";
        nav.Should().Contain("<em>app</em> <small>subnet</small></span>" + mark + "</a>");
        nav.Should().Contain("<em>db</em> <small>subnet</small></span></a>", because: "an entry without findings has no mark");
        nav.Should().Contain(mark + "<span class=\"mix\"", because: "the module sums up its entries");
    }

    [Test]
    public void Findings_OfAMergedChild_CountOnceInTheModule()
    {
        // The demo merges the subnet db into the card of its virtual network, which shows the subnet's findings too.
        var plan = File.ReadAllText(DemoPaths.DemoPlanPath);
        var nav = Navigator(plan, ("module.network.azurerm_subnet.db", "8.0"));

        const string mark = "<b data-severity=\"high\" title=\"Findings: 1 high\">1</b>";
        nav.Should().Contain("<em>spoke</em> <small>virtual_network</small></span>" + mark);
        nav.Should().Contain("<em>db</em> <small>subnet</small></span>" + mark);
        nav.Should().Contain(mark + "<span class=\"mix\"").And.NotContain("\">2</b>");
    }

    [Test]
    public void Findings_OnTheCard_ShowTheIconOfTheHighestSeverity()
        => Report(Plan(Resource("a_b.one", "a_b")), ("a_b.one", "2.0"), ("a_b.one", "9.5"))
            .Should().Contain("<small>🚨\u00A02 findings</small>").And.Contain("<b data-severity=\"critical\"");

    /// <summary>Renders a plan and returns the navigator's markup.</summary>
    /// <param name="planJson">The plan.</param>
    /// <param name="findings">The findings: a resource address and a SARIF security severity.</param>
    /// <returns>The markup.</returns>
    private static string Navigator(string planJson, params (string Address, string Severity)[] findings)
    {
        var html = Report(planJson, findings);
        var start = html.IndexOf("<nav class=\"navigator\"", StringComparison.Ordinal);
        return html[start..html.IndexOf("</nav>", start, StringComparison.Ordinal)].Replace("&quot;", "\"", StringComparison.Ordinal);
    }

    /// <summary>Renders a plan with findings to the HTML report.</summary>
    /// <param name="planJson">The plan.</param>
    /// <param name="findings">The findings: a resource address and a SARIF security severity.</param>
    /// <returns>The document.</returns>
    private static string Report(string planJson, params (string Address, string Severity)[] findings)
    {
        var sarif = Path.Combine(Path.GetTempPath(), $"tfplan2md-navigator-{Guid.NewGuid():N}.sarif");
        try
        {
            File.WriteAllText(sarif, Sarif(findings));
            return HtmlTestSupport.Render(new TerraformPlanParser().Parse(planJson), mappingPath: null, "--code-analysis-results", sarif).Html;
        }
        finally
        {
            File.Delete(sarif);
        }
    }

    private static string Sarif((string Address, string Severity)[] findings)
    {
        var results = new JsonArray();
        foreach (var (address, severity) in findings)
        {
            results.Add(new JsonObject
            {
                ["ruleId"] = "RULE-" + severity,
                ["message"] = new JsonObject { ["text"] = "Example" },
                ["properties"] = new JsonObject { ["security-severity"] = severity },
                ["locations"] = new JsonArray(new JsonObject { ["logicalLocations"] = new JsonArray(new JsonObject { ["fullyQualifiedName"] = address }) }),
            });
        }

        var run = new JsonObject { ["tool"] = new JsonObject { ["driver"] = new JsonObject { ["name"] = "Example" } }, ["results"] = results };
        return new JsonObject { ["version"] = "2.1.0", ["runs"] = new JsonArray(run) }.ToJsonString();
    }

    private static string Plan(params JsonNode[] resources) => new JsonObject
    {
        ["format_version"] = "1.2",
        ["terraform_version"] = "1.14.0",
        ["resource_changes"] = new JsonArray(resources),
    }.ToJsonString();

    private static JsonObject Resource(string address, string type, string action = "create")
    {
        var state = new JsonObject { ["name"] = "x" };
        return new JsonObject
        {
            ["address"] = address,
            ["mode"] = address.StartsWith("data.", StringComparison.Ordinal) ? "data" : "managed",
            ["type"] = type,
            ["name"] = address[(address.IndexOf(type, StringComparison.Ordinal) + type.Length + 1)..].Split('[')[0],
            ["provider_name"] = "registry.terraform.io/example/example",
            ["change"] = new JsonObject
            {
                ["actions"] = new JsonArray(action),
                ["before"] = action == "delete" ? state : null,
                ["after"] = action == "delete" ? null : state,
                ["after_unknown"] = new JsonObject(),
                ["before_sensitive"] = false,
                ["after_sensitive"] = false,
            },
        };
    }
}
