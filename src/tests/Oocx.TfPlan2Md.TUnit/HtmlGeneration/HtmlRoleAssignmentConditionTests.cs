using System.Text.Json.Nodes;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the ABAC condition of an updated role assignment, which no TestData plan covers: the raw condition is a line
/// diff, and a condition with a warning opens its card, so a reviewer cannot miss it.
/// Related feature: docs/features/171-html-output/specification.md (§2.4, provider views).
/// </summary>
public class HtmlRoleAssignmentConditionTests
{
    [Test]
    public void ChangedCondition_ShowsALineDiff()
    {
        var html = RenderUpdate(condition => condition.Replace("'ServicePrincipal'", "'User'", StringComparison.Ordinal));

        html.Should().Contain("<p>Changes:</p>");
        html.Should().MatchRegex("<del[^>]*>[^\n]*StringEqualsIgnoreCase [^\n]*ServicePrincipal").And.MatchRegex("<ins[^>]*>[^\n]*StringEqualsIgnoreCase [^\n]*User");
    }

    [Test]
    public void RemovedCondition_ShowsAWarning_AndOpensTheCard()
    {
        var html = RenderUpdate(_ => null);

        html.Should().Contain("<ul class=\"condition-warnings\"><li data-severity=\"high\">⚠️\u00A0<strong>High:</strong>");
        html.Should().MatchRegex("<article[^>]*data-address=\"azurerm_role_assignment.constrained_rbac_admin\"[^>]*><details[^>]* open");
    }

    [Test]
    public void ChangedConditionWithoutWarning_LeavesTheCardClosed()
        => RenderUpdate(condition => condition.Replace("'ServicePrincipal'", "'User'", StringComparison.Ordinal))
            .Should().NotContain("condition-warnings").And.NotMatchRegex("<article[^>]*><details[^>]* open");

    /// <summary>
    /// Renders the created role assignment of the TestData plan as an update whose condition changes.
    /// </summary>
    /// <param name="change">Returns the new condition for the old one, or <c>null</c> when it is removed.</param>
    /// <returns>The HTML.</returns>
    private static string RenderUpdate(Func<string, string?> change)
    {
        var plan = JsonNode.Parse(File.ReadAllText(Path.Combine("TestData", "issue-695-condition-plan.json")))!;
        var resource = plan["resource_changes"]![0]!["change"]!;
        var after = resource["after"]!;
        resource["actions"] = new JsonArray("update");
        resource["before"] = after.DeepClone();
        resource["after_unknown"] = new JsonObject();
        after["condition"] = change(after["condition"]!.GetValue<string>());
        return HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan.ToJsonString()), mappingPath: null).Html;
    }
}
