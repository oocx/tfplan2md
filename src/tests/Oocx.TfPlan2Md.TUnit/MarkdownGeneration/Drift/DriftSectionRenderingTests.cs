using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift.DriftClassificationTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests rendering classified drift and the drift section order (C4–C7, C9, C12, R5, O1).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 7).
/// </summary>
public class DriftSectionRenderingTests
{
    [Test]
    public void Render_MatchedRoute_OmitsPerAttributeScalarGroups()
    {
        var markdown = Build(Plan(
            [RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")])],
            [RouteState("azurerm_route.route_b", "route-b")])).Markdown;

        markdown.Should().Contain(
            $"<details><summary>🔁{Nbsp}1 azurerm_route_table resource — <code>route</code> drift matches managed <code>azurerm_route</code> resources</summary>\n\n" +
            $"- <code>azurerm_route_table.hub</code>: ➕{Nbsp}<code>route-b</code> (<code>azurerm_route.route_b</code>)\n\n</details>");
        markdown.Should().NotContain("address_prefix").And.NotContain("🌀" + Nbsp + "1 azurerm_route_table");
    }

    [Test]
    public void Render_MatchedRemoved_SaysNoChildManagesItAnyMore()
    {
        var markdown = Build(Plan(
            [RouteTable("azurerm_route_table.spoke", [RouteJson("route-a"), RouteJson("route-old")], [RouteJson("route-a")])],
            [RouteState("azurerm_route.route_a", "route-a")])).Markdown;

        markdown.Should().Contain($"- <code>azurerm_route_table.spoke</code>: ❌{Nbsp}<code>route-old</code> (no <code>azurerm_route</code> manages it any more)");
    }

    [Test]
    public void Render_RemovedNotManaged_SaysRemovedNotManaged()
    {
        var markdown = Build(Plan([Nsg("azurerm_network_security_group.legacy", [RuleJson("allow-old")], [])])).Markdown;

        markdown.Should().Contain(
            $"- ❌{Nbsp}<code>security_rule[\"allow-old\"]</code> — removed; not managed by any <code>azurerm_network_security_rule</code> in this state\n" +
            "  - <code>access</code>: <code>Allow</code>");
    }

    [Test]
    public void Render_AttentionNotManaged_SummaryNamesTypeAddressCollectionAndElement()
    {
        var markdown = Build(Plan([Nsg("azurerm_network_security_group.legacy", [], [RuleJson("allow-rdp"), RuleJson("allow-ssh")])])).Markdown;

        markdown.Should().Contain(
            $"<summary>🚩{Nbsp}azurerm_network_security_group <code>azurerm_network_security_group.legacy</code> — <code>nsg</code> — 2 <code>security_rule</code> elements " +
            "not managed by any <code>azurerm_network_security_rule</code> in this state: <code>allow-rdp</code>, <code>allow-ssh</code></summary>");
        markdown.Should().Contain($"- ➕{Nbsp}<code>security_rule[\"allow-rdp\"]</code>\n  - <code>access</code>: <code>Allow</code>");
    }

    [Test]
    public void Render_AttentionAttributeWithEmptyValue_HasNoTrailingSpace()
    {
        var rule = "{\"name\":\"allow-rdp\",\"priority\":100,\"access\":\"Allow\",\"description\":\"\"}";
        var markdown = Build(Plan([Nsg("azurerm_network_security_group.legacy", [], [rule])])).Markdown;

        markdown.Should().Contain("  - <code>description</code>:\n");
        markdown.Should().NotContain("<code>description</code>: \n");
    }

    [Test]
    public void Render_Differs_ShowsChildAddressAndManagedValue()
    {
        var markdown = Build(Plan(
            [RouteTable("azurerm_route_table.shared", [RouteJson("route-c", "10.0.0.4")], [RouteJson("route-c", "10.0.0.5")])],
            [RouteState("azurerm_route.route_c", "route-c", nextHop: "10.0.0.4")])).Markdown;

        markdown.Should().Contain(
            $"<summary>🚩{Nbsp}azurerm_route_table <code>azurerm_route_table.shared</code> — <code>rt</code> — 1 <code>route</code> differs from its managed <code>azurerm_route</code>: <code>route-c</code></summary>\n\n" +
            $"- 🔄{Nbsp}<code>route[\"route-c\"]</code> — differs from managed <code>azurerm_route.route_c</code>\n" +
            "  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code> → <code>10.0.0.5</code> (managed resource has <code>10.0.0.4</code>)\n");
    }

    [Test]
    [Arguments("null")]
    [Arguments("\"\"")]
    public void Render_DiffersFromEmptyManagedValue_SaysManagedResourceHasNoValue(string managedValue)
    {
        var table = RouteTable("azurerm_route_table.shared", [RouteJson("route-c", "10.0.0.4")], [RouteJson("route-c", "10.0.0.5")]);
        var child = State("azurerm_route.route_c", "azurerm_route",
            $"{{\"name\":\"route-c\",\"route_table_name\":\"rt\",\"resource_group_name\":\"{Rg}\",\"address_prefix\":\"10.250.0.0/24\",\"next_hop_type\":\"VirtualAppliance\",\"next_hop_in_ip_address\":{managedValue}}}");

        var markdown = Build(Plan([table], [child])).Markdown;

        markdown.Should().Contain(
            "  - <code>next_hop_in_ip_address</code>: <code>10.0.0.4</code> → <code>10.0.0.5</code> (managed resource has no value)\n");
        markdown.Should().NotContain("managed resource has )");
    }

    [Test]
    public void Render_MixedAttention_NeedsReviewWithPerElementReasons()
    {
        var markdown = Build(Plan(
            [RouteTable("azurerm_route_table.shared", [RouteJson("route-c", "10.0.0.4"), RouteJson("route-x")], [RouteJson("route-c", "10.0.0.5"), RouteJson("route-y")])],
            [RouteState("azurerm_route.route_c", "route-c", nextHop: "10.0.0.4"), RouteState("azurerm_route.route_x", "route-x")])).Markdown;

        markdown.Should().Contain("— 3 <code>route</code> elements need review: <code>route-c</code>, <code>route-x</code>, <code>route-y</code></summary>");
        markdown.Should().Contain($"- ❌{Nbsp}<code>route[\"route-x\"]</code> — removed, but still managed by <code>azurerm_route.route_x</code>");
        markdown.Should().Contain($"- ➕{Nbsp}<code>route[\"route-y\"]</code> — not managed by any <code>azurerm_route</code> in this state");
    }

    [Test]
    public void Render_AllDiffer_UsesPluralVerdict()
    {
        var markdown = Build(Plan(
            [RouteTable("azurerm_route_table.shared", [RouteJson("a"), RouteJson("b")], [])],
            [RouteState("azurerm_route.a", "a"), RouteState("azurerm_route.b", "b")])).Markdown;

        markdown.Should().Contain("— 2 <code>route</code> elements differ from their managed <code>azurerm_route</code> resources: <code>a</code>, <code>b</code></summary>");
    }

    [Test]
    public void Render_DiffersOnSensitiveAttribute_MasksManagedValue()
    {
        var table = RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b", "10.0.0.9")]);
        var child = State("azurerm_route.route_b", "azurerm_route",
            $"{{\"name\":\"route-b\",\"route_table_name\":\"rt\",\"resource_group_name\":\"{Rg}\",\"next_hop_in_ip_address\":\"SECRET-HOP\"}}",
            "{\"next_hop_in_ip_address\":true}");

        var markdown = Build(Plan([table], [child])).Markdown;

        markdown.Should().Contain("(managed resource has <code>(sensitive)</code>)");
        markdown.Should().NotContain("SECRET-HOP");
    }

    [Test]
    public void Render_AttentionElementWithSpecialCharacters_EscapesInSummaryAndLines()
    {
        var markdown = Build(Plan([Nsg("azurerm_network_security_group.legacy", [], [RuleJson("allow|<b>v2")])])).Markdown;

        markdown.Should().Contain("in this state: <code>allow&#124;&lt;b&gt;v2</code></summary>");
        markdown.Should().Contain("<code>security_rule[\"allow&#124;&lt;b&gt;v2\"]</code>");
        markdown.Should().NotContain("<b>v2");
    }

    [Test]
    public void Render_MixedDrift_OrdersAttentionScalarMatchedReadBackIgnored()
    {
        var plan = Plan(
            [
                RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")]),
                Nsg("azurerm_network_security_group.legacy", [], [RuleJson("allow-rdp")]),
                Res(["update"], "{\"url\":null}", "{\"url\":\"https://st/data\"}", "azurerm_storage_container.data", "azurerm_storage_container"),
                Res(["update"], "{\"size\":1}", "{\"size\":2}", "azuredevops_git_repository.api", "azuredevops_git_repository"),
                Res(["update"], "{\"a\":1}", "{\"a\":2}", "aaa_type.one", "aaa_type")
            ],
            [RouteState("azurerm_route.route_b", "route-b")]);

        var markdown = Build(plan, "--drift-ignore", "azuredevops_git_repository.size").Markdown;

        int[] positions =
        [
            markdown.IndexOf("🚩", StringComparison.Ordinal),
            markdown.IndexOf("🌀" + Nbsp + "1 aaa_type", StringComparison.Ordinal),
            markdown.IndexOf("🔁", StringComparison.Ordinal),
            markdown.IndexOf("📖", StringComparison.Ordinal),
            markdown.IndexOf("🔕", StringComparison.Ordinal)
        ];
        positions.Should().OnlyContain(position => position > 0).And.BeInAscendingOrder();
        markdown.Should().NotContain("###");
    }

    [Test]
    public void Render_MatchedGroups_OrderedByParentTypeThenCollection()
    {
        var team = Res(["update"],
            "{\"id\":\"team-1\",\"members\":[],\"administrators\":[]}",
            "{\"id\":\"team-1\",\"members\":" + L("aad.one") + ",\"administrators\":" + L("aad.lead") + "}",
            "azuredevops_team.platform", "azuredevops_team");
        var plan = Plan(
            [team, RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")])],
            [
                RouteState("azurerm_route.route_b", "route-b"),
                State("azuredevops_team_members.platform", "azuredevops_team_members", "{\"team_id\":\"team-1\",\"members\":" + L("aad.one") + "}"),
                State("azuredevops_team_administrators.platform", "azuredevops_team_administrators", "{\"team_id\":\"team-1\",\"administrators\":" + L("aad.lead") + "}")
            ]);

        var model = Build(plan).Model;

        model.MatchedDrift.Select(group => (group.ParentType, group.Collection)).Should().Equal(
            ("azuredevops_team", "administrators"),
            ("azuredevops_team", "members"),
            ("azurerm_route_table", "route"));
    }

    [Test]
    public void Build_RelevantMode_ClassifiesOnlyResourcesWithPlannedChange()
    {
        var plannedHub = RouteTable("azurerm_route_table.hub", [], [RouteJson("route-z")], extraAfter: ",\"tags\":{\"a\":\"b\"}");
        var plan = Plan(
            [
                RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")]),
                RouteTable("azurerm_route_table.spoke", [], [RouteJson("route-c")], name: "spoke")
            ],
            [RouteState("azurerm_route.route_b", "route-b")],
            [plannedHub]);

        var model = Build(plan, "--drift", "relevant").Model;

        model.MatchedDrift.Should().ContainSingle().Which.Parents.Select(parent => parent.Address).Should().Equal("azurerm_route_table.hub");
        model.AttentionDrift.Should().BeEmpty();
    }
}
