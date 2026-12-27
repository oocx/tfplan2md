using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift.DriftClassificationTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests classifying object collection drift against managed child resources (C1–C7, C11–C16, I5, I6).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5).
/// </summary>
public class DriftCollectionClassifierTests
{
    private static ClassifiedDriftElement SingleMatched(ReportModel model)
        => model.MatchedDrift.Should().ContainSingle().Subject.Parents.Should().ContainSingle().Subject.Elements.Should().ContainSingle().Subject;

    private static ClassifiedDriftElement SingleAttention(ReportModel model)
        => model.AttentionDrift.Should().ContainSingle().Subject.Elements.Should().ContainSingle().Subject;

    [Test]
    public void Classify_AddedRouteMatchingChild_GroupsAsMatched()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [RouteJson("route-a")], [RouteJson("route-a"), RouteJson("route-b")])],
            [RouteState("azurerm_route.route_a", "route-a"), RouteState("azurerm_route.route_b", "route-b")]);

        var (model, _) = Build(plan);

        var element = SingleMatched(model);
        (element.Change, element.Name, element.ChildAddress).Should().Be((DriftElementChange.Added, "route-b", "azurerm_route.route_b"));
        model.AttentionDrift.Should().BeEmpty();
        model.Drift.Should().BeEmpty();
    }

    [Test]
    public void Classify_AddedSecurityRuleMatchingChild_GroupsAsMatched()
    {
        var plan = Plan(
            [Nsg("azurerm_network_security_group.hub", [], [RuleJson("allow-https")])],
            [RuleState("azurerm_network_security_rule.allow_https", "allow-https")]);

        var element = SingleMatched(Build(plan).Model);

        element.ChildAddress.Should().Be("azurerm_network_security_rule.allow_https");
    }

    [Test]
    public void Classify_AddedSubnetMatchingChild_GroupsAsMatched()
    {
        var plan = Plan(
            [Res(["update"],
                $"{{\"name\":\"vnet\",\"resource_group_name\":\"{Rg}\",\"subnet\":[]}}",
                $"{{\"name\":\"vnet\",\"resource_group_name\":\"{Rg}\",\"subnet\":[{{\"name\":\"app\",\"address_prefixes\":[\"10.0.1.0/24\"],\"security_group\":\"/nsg/app\"}}]}}",
                "azurerm_virtual_network.core", "azurerm_virtual_network")],
            [State("azurerm_subnet.app", "azurerm_subnet", $"{{\"name\":\"app\",\"virtual_network_name\":\"vnet\",\"resource_group_name\":\"{Rg}\",\"address_prefixes\":[\"10.0.1.0/24\"]}}")]);

        var element = SingleMatched(Build(plan).Model);

        (element.Name, element.ChildAddress).Should().Be(("app", "azurerm_subnet.app"));
    }

    [Test]
    public void Classify_ChangedSubnetSecurityGroup_ClassifiesAsDiffers()
    {
        var plan = Plan(
            [Res(["update"],
                $"{{\"name\":\"vnet\",\"resource_group_name\":\"{Rg}\",\"subnet\":[{{\"name\":\"data\",\"address_prefixes\":[\"10.0.2.0/24\"],\"security_group\":\"\"}}]}}",
                $"{{\"name\":\"vnet\",\"resource_group_name\":\"{Rg}\",\"subnet\":[{{\"name\":\"data\",\"address_prefixes\":[\"10.0.2.0/24\"],\"security_group\":\"/nsg/data\"}}]}}",
                "azurerm_virtual_network.core", "azurerm_virtual_network")],
            [State("azurerm_subnet.data", "azurerm_subnet", $"{{\"name\":\"data\",\"virtual_network_name\":\"vnet\",\"resource_group_name\":\"{Rg}\",\"address_prefixes\":[\"10.0.2.0/24\"]}}")]);

        var element = SingleAttention(Build(plan).Model);

        (element.Change, element.Class, element.ChildAddress).Should().Be((DriftElementChange.Changed, DriftElementClass.Differs, "azurerm_subnet.data"));
        var line = element.Attributes.Should().ContainSingle().Subject;
        (line.RelativeName, line.ManagedLacksAttribute).Should().Be(("security_group", true));
    }

    [Test]
    public void Classify_ChangedRouteMatchingChild_GroupsAsMatched()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [RouteJson("route-c", "10.0.0.4")], [RouteJson("route-c", "10.0.0.5")])],
            [RouteState("azurerm_route.route_c", "route-c", nextHop: "10.0.0.5")]);

        var element = SingleMatched(Build(plan).Model);

        (element.Change, element.ChildAddress).Should().Be((DriftElementChange.Changed, "azurerm_route.route_c"));
    }

    [Test]
    public void Classify_RemovedRouteNoChildLeft_GroupsAsMatchedRemoved()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.spoke", [RouteJson("route-a"), RouteJson("route-old")], [RouteJson("route-a")])],
            [RouteState("azurerm_route.route_a", "route-a")]);

        var element = SingleMatched(Build(plan).Model);

        (element.Change, element.Name, element.ChildAddress).Should().Be((DriftElementChange.Removed, "route-old", null));
    }

    [Test]
    public void Classify_ParentWithoutChildren_AddedElement_NotManaged()
    {
        var element = SingleAttention(Build(Plan([Nsg("azurerm_network_security_group.legacy", [], [RuleJson("allow-rdp")])])).Model);

        (element.Change, element.Class).Should().Be((DriftElementChange.Added, DriftElementClass.NotManaged));
        element.Attributes.Select(attribute => attribute.RelativeName).Should().Contain(["access", "priority", "destination_port_range"]).And.NotContain("name");
    }

    [Test]
    public void Classify_ParentWithoutChildren_ChangedElement_NotManaged()
    {
        var element = SingleAttention(Build(Plan([Nsg("azurerm_network_security_group.legacy", [RuleJson("allow-rdp", 100)], [RuleJson("allow-rdp", 110)])])).Model);

        (element.Change, element.Class).Should().Be((DriftElementChange.Changed, DriftElementClass.NotManaged));
    }

    [Test]
    public void Classify_ParentWithoutChildren_RemovedElement_NotManagedRemoved()
    {
        var element = SingleAttention(Build(Plan([Nsg("azurerm_network_security_group.legacy", [RuleJson("allow-old")], [])])).Model);

        (element.Change, element.Class).Should().Be((DriftElementChange.Removed, DriftElementClass.NotManaged));
    }

    [Test]
    public void Build_NoPriorState_ClassifiesAsNotManaged()
    {
        var plan = PlanJson([], [Nsg("azurerm_network_security_group.legacy", [], [RuleJson("allow-rdp")])]);

        SingleAttention(Build(plan).Model).Class.Should().Be(DriftElementClass.NotManaged);
    }

    [Test]
    public void Classify_AddedRuleWithoutChild_NotManaged()
    {
        var plan = Plan(
            [Nsg("azurerm_network_security_group.hub", [RuleJson("deny-all", 4096, "Deny")], [RuleJson("deny-all", 4096, "Deny"), RuleJson("allow-any-inbound")])],
            [RuleState("azurerm_network_security_rule.deny_all", "deny-all", priority: 4096, access: "Deny")]);

        var element = SingleAttention(Build(plan).Model);

        (element.Name, element.Class, element.ChildAddress).Should().Be(("allow-any-inbound", DriftElementClass.NotManaged, null));
    }

    [Test]
    public void Classify_AddedRouteWithDifferentNextHop_Differs()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b", "10.0.0.9")])],
            [RouteState("azurerm_route.route_b", "route-b", nextHop: "10.0.0.4")]);

        var element = SingleAttention(Build(plan).Model);

        element.Class.Should().Be(DriftElementClass.Differs);
        var line = element.Attributes.Single(attribute => attribute.RelativeName == "next_hop_in_ip_address");
        (line.Differs, line.ManagedValue).Should().Be((true, "10.0.0.4"));
        element.Attributes.Single(attribute => attribute.RelativeName == "address_prefix").Differs.Should().BeFalse();
    }

    [Test]
    public void Classify_AddedRuleSwappingEmptyAndNonEmptyPrefixes_Differs()
    {
        var added = "{\"name\":\"allow-web\",\"priority\":100,\"direction\":\"Inbound\",\"access\":\"Allow\",\"protocol\":\"*\"," +
            "\"source_address_prefix\":\"*\",\"source_address_prefixes\":[],\"destination_port_range\":\"*\"}";
        var child = State("azurerm_network_security_rule.allow_web", "azurerm_network_security_rule",
            $"{{\"name\":\"allow-web\",\"network_security_group_name\":\"nsg\",\"resource_group_name\":\"{Rg}\",\"priority\":100,\"direction\":\"Inbound\"," +
            "\"access\":\"Allow\",\"protocol\":\"*\",\"source_address_prefix\":\"\",\"source_address_prefixes\":[\"10.0.0.0/24\"],\"destination_port_range\":\"*\"}");

        var element = SingleAttention(Build(Plan([Nsg("azurerm_network_security_group.web", [], [added])], [child])).Model);

        element.Class.Should().Be(DriftElementClass.Differs);
        element.Attributes.Single(attribute => attribute.RelativeName == "source_address_prefix").Differs.Should().BeTrue();
    }

    [Test]
    public void Classify_ChangedRuleDiffersOnPrettyPrintedList_ShowsCompactManagedValue()
    {
        var plan = Plan(
            [Nsg("azurerm_network_security_group.web",
                ["{\"name\":\"allow-web\",\"priority\":100,\"source_address_prefixes\":[\"10.0.0.0/24\"]}"],
                ["{\"name\":\"allow-web\",\"priority\":100,\"source_address_prefixes\":[\"10.0.0.0/16\"]}"])],
            [State("azurerm_network_security_rule.allow_web", "azurerm_network_security_rule",
                $"{{\n  \"name\": \"allow-web\",\n  \"network_security_group_name\": \"nsg\",\n  \"resource_group_name\": \"{Rg}\",\n  \"priority\": 100,\n" +
                "  \"source_address_prefixes\": [\n    \"10.0.0.0/8\"\n  ]\n}")]);

        var element = SingleAttention(Build(plan).Model);

        element.Attributes.Should().Contain(attribute => attribute.Differs && attribute.ManagedValue == "[\"10.0.0.0/8\"]");
    }

    [Test]
    public void Classify_ChangedAttributeMissingOnChild_DiffersWithLacksAnnotation()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub",
                ["{\"name\":\"route-c\",\"address_prefix\":\"10.0.0.0/24\",\"next_hop_type\":\"Internet\",\"extra\":\"a\"}"],
                ["{\"name\":\"route-c\",\"address_prefix\":\"10.0.0.0/24\",\"next_hop_type\":\"Internet\",\"extra\":\"b\"}"])],
            [RouteState("azurerm_route.route_c", "route-c")]);

        var element = SingleAttention(Build(plan).Model);

        element.Class.Should().Be(DriftElementClass.Differs);
        element.Attributes.Should().ContainSingle().Which.ManagedLacksAttribute.Should().BeTrue();
    }

    [Test]
    public void Classify_RemovedRouteStillManaged_Differs()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.shared", [RouteJson("route-x")], [])],
            [RouteState("azurerm_route.route_x", "route-x")]);

        var element = SingleAttention(Build(plan).Model);

        (element.Change, element.Class, element.ChildAddress).Should().Be((DriftElementChange.Removed, DriftElementClass.Differs, "azurerm_route.route_x"));
    }

    [Test]
    public void Classify_ParentWithAttentionAndMatchedElements_ShowsEachElementOnce()
    {
        var plan = Plan(
            [Nsg("azurerm_network_security_group.hub", [RuleJson("deny-all", 4096)], [RuleJson("deny-all", 4000), RuleJson("allow-any-inbound")])],
            [RuleState("azurerm_network_security_rule.deny_all", "deny-all", priority: 4000)]);

        var (model, markdown) = Build(plan);

        SingleAttention(model).Name.Should().Be("allow-any-inbound");
        SingleMatched(model).Name.Should().Be("deny-all");
        markdown.Split("deny-all</code>").Length.Should().Be(2);
        markdown.Split("security_rule[\"allow-any-inbound\"]").Length.Should().Be(2);
    }

    [Test]
    public void Classify_MatchedGroupAcrossParents_ListsEveryParentAndElement()
    {
        var plan = Plan(
            [
                RouteTable("azurerm_route_table.spoke", [RouteJson("route-x"), RouteJson("route-old")], [RouteJson("route-x")], name: "spoke"),
                RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b"), RouteJson("route-c")], name: "hub")
            ],
            [RouteState("azurerm_route.route_x", "route-x", table: "spoke"), RouteState("azurerm_route.route_c", "route-c", table: "hub")],
            childModuleState: [RouteState("module.network.azurerm_route.route_b", "route-b", table: "hub")]);

        var group = Build(plan).Model.MatchedDrift.Should().ContainSingle().Subject;

        group.Parents.Select(parent => parent.Address).Should().Equal("azurerm_route_table.hub", "azurerm_route_table.spoke");
        group.Parents[0].Elements.Select(element => (element.Name, element.ChildAddress)).Should().Equal(
            ("route-b", "module.network.azurerm_route.route_b"),
            ("route-c", "azurerm_route.route_c"));
        group.Parents[1].Elements.Select(element => element.Name).Should().Equal("route-old");
    }

    [Test]
    public void Classify_ChildInChildModule_GroupsAsMatched()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")])],
            childModuleState: [RouteState("module.network.azurerm_route.route_b", "route-b")]);

        SingleMatched(Build(plan).Model).ChildAddress.Should().Be("module.network.azurerm_route.route_b");
    }

    [Test]
    public void Classify_ClassifiedParentTagsDrift_RendersAsScalarGroup()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")], extraBefore: ",\"tags\":{\"owner\":\"a\"}", extraAfter: ",\"tags\":{\"owner\":\"b\"}")],
            [RouteState("azurerm_route.route_b", "route-b")]);

        var model = Build(plan).Model;

        model.Drift.Should().ContainSingle().Which.AttributePath.Should().Be("tags.owner");
        model.MatchedDrift.Should().ContainSingle();
    }

    [Test]
    public void Classify_DuplicateRouteNames_RendersAsToday()
    {
        var plan = Plan([RouteTable("azurerm_route_table.hub", [RouteJson("dup")], [RouteJson("dup"), RouteJson("dup", "10.0.0.9")])]);

        var model = Build(plan).Model;

        model.AttentionDrift.Should().BeEmpty();
        model.MatchedDrift.Should().BeEmpty();
        model.Drift.Should().NotBeEmpty();
    }

    [Test]
    public void Classify_ChildResourceDrift_RendersAsToday()
    {
        var child = Res(["update"], "{\"name\":\"route-c\",\"next_hop_in_ip_address\":\"10.0.0.4\"}", "{\"name\":\"route-c\",\"next_hop_in_ip_address\":\"10.0.0.5\"}", "azurerm_route.route_c", "azurerm_route");
        var plan = Plan([child, RouteTable("azurerm_route_table.hub", [], [RouteJson("route-c")])], [RouteState("azurerm_route.route_c", "route-c")]);

        var model = Build(plan).Model;

        model.Drift.Should().ContainSingle().Which.Addresses.Should().Equal("azurerm_route.route_c");
    }

    [Test]
    public void Classify_ClassifiedParent_PlannedChangesUnchanged()
    {
        var planned = RouteTable("azurerm_route_table.hub", [RouteJson("route-b")], [RouteJson("route-b", "10.0.0.7")]);
        var drift = RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")]);
        var withState = Plan([drift], [RouteState("azurerm_route.route_b", "route-b")], [planned]);
        var withoutDrift = Plan([], [RouteState("azurerm_route.route_b", "route-b")], [planned]);

        var withDriftMarkdown = Build(withState).Markdown;
        var plannedOnly = Build(withoutDrift).Markdown;

        withDriftMarkdown.Should().Contain("## 🌀");
        withDriftMarkdown[..withDriftMarkdown.IndexOf("## 🌀", StringComparison.Ordinal)].TrimEnd().Should().Be(plannedOnly.TrimEnd());
    }

    [Test]
    public void Classify_ChildInOtherResourceGroup_DoesNotManageElement()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")])],
            [RouteState("azurerm_route.route_b", "route-b", rg: "rg-other")]);

        SingleAttention(Build(plan).Model).Class.Should().Be(DriftElementClass.NotManaged);
    }

    [Test]
    public void Classify_ParentWithoutIdAttribute_TreatsAsNoChildren()
    {
        var table = Res(["update"], "{\"route\":[]}", "{\"route\":[" + RouteJson("route-b") + "]}", "azurerm_route_table.hub", "azurerm_route_table");
        var plan = Plan([table], [RouteState("azurerm_route.route_b", "route-b")]);

        SingleAttention(Build(plan).Model).Class.Should().Be(DriftElementClass.NotManaged);
    }

    [Test]
    public void Classify_TwoChildrenSameName_UsesFirstByAddress()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [], [RouteJson("route-b")])],
            [RouteState("azurerm_route.z_route_b", "route-b"), RouteState("azurerm_route.a_route_b", "route-b")]);

        SingleMatched(Build(plan).Model).ChildAddress.Should().Be("azurerm_route.a_route_b");
    }

    [Test]
    public void Classify_OrderOnlyChange_RendersAsToday()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [RouteJson("a"), RouteJson("b")], [RouteJson("b"), RouteJson("a")])],
            [RouteState("azurerm_route.a", "a")]);

        var model = Build(plan).Model;

        model.AttentionDrift.Should().BeEmpty();
        model.MatchedDrift.Should().BeEmpty();
        model.CollectionDrift.Should().ContainSingle().Which.Paths.Should().ContainSingle().Which.Path.Should().Be("route");
    }

    [Test]
    public void Classify_OrderRowWithClassifiedElement_IsConsumed()
    {
        var plan = Plan(
            [RouteTable("azurerm_route_table.hub", [RouteJson("a"), RouteJson("b")], [RouteJson("b"), RouteJson("a"), RouteJson("c")])],
            [RouteState("azurerm_route.a", "a"), RouteState("azurerm_route.b", "b"), RouteState("azurerm_route.c", "c")]);

        var model = Build(plan).Model;

        model.MatchedDrift.Should().ContainSingle();
        model.CollectionDrift.Should().BeEmpty();
    }

    [Test]
    public void Classify_CollectionIgnored_ProducesNoClassification()
    {
        var plan = Plan([Nsg("azurerm_network_security_group.legacy", [], [RuleJson("allow-rdp")])]);

        var model = Build(plan, "--drift-ignore", "azurerm_network_security_group.security_rule").Model;

        model.AttentionDrift.Should().BeEmpty();
        model.MatchedDrift.Should().BeEmpty();
        model.IgnoredDrift!.Rules.Should().ContainSingle().Which.Addresses.Should().Equal("azurerm_network_security_group.legacy");
    }

    [Test]
    public void Classify_IgnoredElementRows_ElementNotClassified()
    {
        var plan = Plan([Nsg("azurerm_network_security_group.legacy", [], [RuleJson("allow-rdp"), RuleJson("allow-ssh")])]);

        var model = Build(plan, "--drift-ignore", "azurerm_network_security_group.security_rule[\"allow-ssh\"]").Model;

        SingleAttention(model).Name.Should().Be("allow-rdp");
    }
}
