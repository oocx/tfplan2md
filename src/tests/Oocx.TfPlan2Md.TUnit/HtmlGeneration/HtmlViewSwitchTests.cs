using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the switches of the views in the rendered report: every view works as the only one, and the markdown report
/// never changes.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Feature flags, All views).
/// </summary>
public partial class HtmlViewSwitchTests
{
    /// <summary>Gets a part of the report that only the named view writes.</summary>
    private static readonly Dictionary<string, string> Marks = new()
    {
        ["change-map"] = "id=\"change-map-heading\"",
        ["same-changes"] = "id=\"sc-0\"",
        ["replacement-causes"] = "id=\"rc-0\"",
        ["network-map"] = "Address map of",
        ["traffic-matrix"] = "class=\"traffic-matrix\"",
        ["access-tree"] = "class=\"access-tree\"",
        ["conditional-access-flow"] = "class=\"flow\"",
        ["lifecycle-timeline"] = "Timeline of rule",
        ["resource-previews"] = "id=\"rp-0\"",
        ["value-explanations"] = "id=\"ex-0\"",
    };

    [Test]
    public void AllOff_WritesNoneOfTheViews()
    {
        var html = InsightPlans.RenderShop(InsightPlans.AllOff) + InsightPlans.RenderFile(InsightPlans.GroupsPlanPath, InsightPlans.AllOff) + InsightPlans.RenderFile(InsightPlans.ResourceViewsPlanPath, InsightPlans.AllOff)
            + InsightPlans.RenderFile(InsightPlans.SecurityPlanPath, InsightPlans.AllOff);

        Marks.Values.Should().OnlyContain(mark => !html.Contains(mark, StringComparison.Ordinal));
        html.Should().NotContain(" data-same").And.NotContain("id=\"fs\"");
    }

    [Test]
    [Arguments("change-map", "insight-views-plan.json")]
    [Arguments("same-changes", "insight-groups-plan.json")]
    [Arguments("replacement-causes", "insight-groups-plan.json")]
    [Arguments("network-map", "insight-resources-plan.json")]
    [Arguments("traffic-matrix", "insight-security-plan.json")]
    [Arguments("access-tree", "insight-security-plan.json")]
    [Arguments("conditional-access-flow", "insight-resources-plan.json")]
    [Arguments("lifecycle-timeline", "insight-resources-plan.json")]
    [Arguments("resource-previews", "insight-views-plan.json")]
    [Arguments("value-explanations", "insight-views-plan.json")]
    public void EachView_WorksAsTheOnlyOne(string name, string plan)
    {
        string[] options = [.. InsightPlans.AllOff, "--html-" + name];
        var html = InsightPlans.RenderFile(Path.Combine("TestData", "Html", plan), options);

        Marks.Should().OnlyContain(mark => html.Contains(mark.Value, StringComparison.Ordinal) == (mark.Key == name));
        LinkProblems(html).Should().BeEmpty();
    }

    [Test]
    [Arguments("change-map", "insight-views-plan.json")]
    [Arguments("same-changes", "insight-groups-plan.json")]
    [Arguments("replacement-causes", "insight-groups-plan.json")]
    [Arguments("network-map", "insight-resources-plan.json")]
    [Arguments("traffic-matrix", "insight-security-plan.json")]
    [Arguments("access-tree", "insight-security-plan.json")]
    [Arguments("conditional-access-flow", "insight-resources-plan.json")]
    [Arguments("lifecycle-timeline", "insight-resources-plan.json")]
    [Arguments("resource-previews", "insight-views-plan.json")]
    [Arguments("value-explanations", "insight-views-plan.json")]
    public void EachView_IsTheOnlyOneThatItsOptionSwitchesOff(string name, string plan)
    {
        var path = Path.Combine("TestData", "Html", plan);
        var all = InsightPlans.RenderFile(path);
        var html = InsightPlans.RenderFile(path, "--no-html-" + name);

        Marks.Should().OnlyContain(mark => html.Contains(mark.Value, StringComparison.Ordinal) == (mark.Key != name && all.Contains(mark.Value, StringComparison.Ordinal)));
        LinkProblems(html).Should().BeEmpty();
    }

    /// <summary>
    /// Checks the plans made for the HTML views. The invariant tests check that every plan shows all its values with the
    /// views on; rendering every plan twice more would take over a minute with code coverage.
    /// </summary>
    [Test]
    public void HtmlTestPlans_NoViewLosesACopyableValue()
    {
        var failures = new List<string>();
        foreach (var path in Directory.GetFiles(Path.Combine("TestData", "Html"), "*-plan.json"))
        {
            var plan = new TerraformPlanParser().Parse(File.ReadAllText(path));
            var on = HtmlTestSupport.Render(plan, mappingPath: null).Html;
            var off = HtmlTestSupport.Render(plan, mappingPath: null, InsightPlans.AllOff).Html;
            failures.AddRange(Copyable(off).Except(Copyable(on)).Select(value => $"{Path.GetFileName(path)}: '{value}' is lost"));
        }

        string.Join('\n', failures).Should().BeEmpty();
    }

    [Test]
    public void Markdown_IsTheSame_WithAndWithoutTheViews()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(InsightPlans.ShopPlanPath));

        var on = HtmlTestSupport.RenderBoth(plan, "--hide-metadata").Markdown;
        var off = HtmlTestSupport.RenderBoth(plan, ["--hide-metadata", .. InsightPlans.AllOff]).Markdown;

        on.Should().Be(off);
    }

    [Test]
    public void LargePlan_EachViewStaysSmall()
    {
        const int Resources = 100;
        var plan = new TerraformPlanParser().Parse(HtmlOutputSizeTests.LargePlan(Resources));
        int BytesPerResource(string view, int none) => (Size([.. InsightPlans.AllOff, "--html-" + view]) - none) / Resources;
        int Size(params string[] args) => Encoding.UTF8.GetByteCount(HtmlTestSupport.Render(plan, mappingPath: null, args).Html);

        var none = Size(InsightPlans.AllOff);

        // More views follow within 5 MB for 1,000 resources, so these guards sit about a tenth above the sizes measured
        // on 2026-12-26: 104 and 102 bytes. With 1,000 resources they take 73 and 98, because larger groups share more.
        BytesPerResource("change-map", none).Should().BeInRange(1, 114);
        BytesPerResource("value-explanations", none).Should().BeInRange(1, 112);
        BytesPerResource("resource-previews", none).Should().Be(0, because: "no resource of this plan links to another");
    }

    /// <summary>
    /// Guards the bytes that the two views of groups add, measured on 2026-12-26 with 100 resources and about a tenth of room.
    /// </summary>
    [Test]
    public void ManyEqualChangesAndReplacements_EachViewStaysSmall()
    {
        const int Resources = 100;
        var equal = Enumerable.Range(0, Resources).Select(index => InsightPlans.Change($"test_thing.t{index}", "update", "{\"tls\": \"1.0\"}", "{\"tls\": \"1.2\"}"));
        var replaced = Enumerable.Range(0, Resources).Select(index => InsightPlans.Change(
            $"test_app.a{index}", "replace", "{\"net_id\": \"1\"}", "{}", "{\"net_id\": true}", replacePaths: "[[\"net_id\"]]"));
        var source = InsightPlans.Change("test_net.a", "replace", "{\"id\": \"1\", \"name\": \"o\"}", "{\"name\": \"n\"}", "{\"id\": true}", replacePaths: "[[\"name\"]]");
        var references = Enumerable.Range(0, Resources).Select(index => ($"test_app.a{index}", "net_id", "test_net.a.id")).ToArray();
        var changes = equal.Concat(replaced).Append(source).ToList();
        int Size(params string[] args) => Encoding.UTF8.GetByteCount(InsightPlans.RenderWithReferences(changes.Select(change => change.DeepClone().AsObject()), references, args));

        var none = Size(InsightPlans.AllOff);

        ((Size([.. InsightPlans.AllOff, "--html-same-changes"]) - none) / Resources).Should().BeInRange(1, 190);
        ((Size([.. InsightPlans.AllOff, "--html-replacement-causes"]) - none) / Resources).Should().BeInRange(1, 510);
    }

    /// <summary>
    /// Guards the bytes of the views of networks, policies and storage rules with a tenth of a plan that has nothing else:
    /// 10 networks with 40 subnets and 10 peerings, 20 policies, and 60 rules that all delete earlier. Measured on
    /// 2026-12-26; with 1,000 resources the report has 4,998,548 bytes, so it is at the limit of 5 MB.
    /// </summary>
    [Test]
    public void ManyNetworksAndPolicies_EachViewStaysSmall()
    {
        var changes = Enumerable.Range(0, 10).SelectMany(NetworkChanges).Concat(Enumerable.Range(0, 20).SelectMany(PolicyChanges)).ToList();
        int Size(params string[] args) => Encoding.UTF8.GetByteCount(InsightPlans.Render(changes.Select(change => change.DeepClone().AsObject()), args));

        var none = Size(InsightPlans.AllOff);

        using var all = new AwesomeAssertions.Execution.AssertionScope();
        ((Size([.. InsightPlans.AllOff, "--html-network-map"]) - none) / 10).Should().BeInRange(1, 3_560);
        ((Size([.. InsightPlans.AllOff, "--html-conditional-access-flow"]) - none) / 20).Should().BeInRange(1, 2_490);
        ((Size([.. InsightPlans.AllOff, "--html-lifecycle-timeline"]) - none) / 60).Should().BeInRange(1, 3_850);
        Size().Should().BeLessThanOrEqualTo(585_000);
    }

    /// <summary>
    /// Guards the bytes of the views of access and traffic with 20 security groups that share no rule and 100 role
    /// assignments with 10 identities. Measured on 2026-12-26, with about a tenth of room.
    /// </summary>
    [Test]
    public void ManyRulesAndRoles_EachViewStaysSmall()
    {
        var changes = Enumerable.Range(0, 20).Select(HtmlTrafficMatrixTests.Changed)
            .Concat(Enumerable.Range(0, 100).Select(index => HtmlAccessTreeTests.Grant($"g{index}", null, ($"/subscriptions/s/resourceGroups/rg-{index / 4}", $"principal-{index % 10}", index % 2 == 0 ? "Reader" : "Contributor")))).ToList();
        int Size(params string[] args) => Encoding.UTF8.GetByteCount(InsightPlans.Render(changes.Select(change => change.DeepClone().AsObject()), args));

        var none = Size(InsightPlans.AllOff);

        using var all = new AwesomeAssertions.Execution.AssertionScope();
        ((Size([.. InsightPlans.AllOff, "--html-traffic-matrix"]) - none) / 20).Should().BeInRange(1, 4_620);
        ((Size([.. InsightPlans.AllOff, "--html-access-tree"]) - none) / 100).Should().BeInRange(1, 550);
    }

    /// <summary>
    /// Returns a network that grows, with four subnets and a peering.
    /// </summary>
    private static IEnumerable<System.Text.Json.Nodes.JsonObject> NetworkChanges(int index)
    {
        string Space(int length) => $$"""{"name": "vnet-{{index}}", "resource_group_name": "rg-net", "address_space": ["10.{{index}}.0.0/{{length}}"]}""";
        string Subnet(int subnet, int length) => $$"""{"name": "snet-{{subnet}}", "resource_group_name": "rg-net", "virtual_network_name": "vnet-{{index}}", "address_prefixes": ["10.{{index}}.{{subnet}}.0/{{length}}"]}""";

        yield return InsightPlans.Change($"azurerm_virtual_network.v{index}", "update", Space(22), Space(21));
        for (var subnet = 0; subnet < 4; subnet++)
        {
            yield return InsightPlans.Change($"azurerm_subnet.v{index}s{subnet}", "update", Subnet(subnet, 26), Subnet(subnet, 24));
        }

        yield return InsightPlans.Change($"azurerm_virtual_network_peering.p{index}", "create", null, $$"""{"name": "peer", "resource_group_name": "rg-net", "virtual_network_name": "vnet-{{index}}", "remote_virtual_network_id": "/subscriptions/s/resourceGroups/rg-net/providers/Microsoft.Network/virtualNetworks/vnet-{{(index + 1) % 10}}"}""");
    }

    /// <summary>
    /// Returns a policy that is switched to report-only and a storage policy whose three rules delete earlier.
    /// </summary>
    private static IEnumerable<System.Text.Json.Nodes.JsonObject> PolicyChanges(int index)
    {
        string Policy(string state, string control) => $$"""{"display_name": "Policy {{index}}", "state": "{{state}}", "conditions": [{"client_app_types": ["all"], "applications": [{"included_applications": ["All"]}], "users": [{"included_users": ["All"], "excluded_groups": ["00000000-0000-0000-0000-{{index:d12}}"]}]}], "grant_controls": [{"operator": "OR", "built_in_controls": [{{control}}]}]}""";
        string Rule(string name, int days) => $$"""{"name": "{{name}}", "enabled": true, "filters": [{"blob_types": ["blockBlob"], "prefix_match": ["{{name}}/"]}], "actions": [{"base_blob": [{"tier_to_cool_after_days_since_modification_greater_than": 30, "tier_to_archive_after_days_since_modification_greater_than": 90, "delete_after_days_since_modification_greater_than": {{days}}}], "snapshot": [{"delete_after_days_since_creation_greater_than": {{days}}}]}]}""";
        string Rules(int days) => $$"""{"storage_account_id": "st{{index}}", "rule": [{{Rule("logs", days)}}, {{Rule("exports", days + 20)}}, {{Rule("backup", days + 400)}}]}""";

        yield return InsightPlans.Change($"azuread_conditional_access_policy.c{index}", "update", Policy("enabled", "\"mfa\", \"compliantDevice\""), Policy("enabledForReportingButNotEnforced", "\"mfa\""));
        yield return InsightPlans.Change($"azurerm_storage_management_policy.l{index}", "update", Rules(400), Rules(300));
    }

    /// <summary>
    /// Returns the values with a copy button.
    /// </summary>
    private static HashSet<string> Copyable(string html) => CopyRegex().Matches(html).Select(match => match.Groups[1].Value).ToHashSet();

    /// <summary>
    /// Returns the targets of links and popover invokers that do not exist.
    /// </summary>
    private static List<string> LinkProblems(string html)
    {
        var ids = IdRegex().Matches(html).Select(match => match.Groups[1].Value).ToList();
        ids.Should().OnlyHaveUniqueItems();
        return TargetRegex().Matches(html).Select(match => match.Groups[1].Value).Except(ids).ToList();
    }

    [GeneratedRegex(" data-copy[^>]*>([^<]*)<", RegexOptions.None, 1000)]
    private static partial Regex CopyRegex();

    [GeneratedRegex(" id=\"([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex IdRegex();

    [GeneratedRegex(" (?:interestfor=\"|popovertarget=\"|href=\"#)([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex TargetRegex();
}
