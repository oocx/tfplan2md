using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the map of a virtual network and its review notes.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </summary>
public class HtmlNetworkMapTests
{
    private const string Subscription = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/";

    private const string PeeringNote = "Azure does not allow a peering between networks that overlap.";

    [Test]
    public void ChangedNetwork_HasBothSides_AndATableWithTheSameData()
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.20.0.0/23"], ["10.20.0.0/22"]),
            Subnet("web", "no-op", ["10.20.0.0/26"], ["10.20.0.0/26"]),
            Subnet("app", "update", ["10.20.0.128/26"], ["10.20.0.128/25"]),
            Subnet("old", "delete", ["10.20.1.0/25"], null),
            Subnet("aks", "create", null, ["10.20.2.0/24"]),
        ]);
        var view = InsightPlans.ViewMarkup(html, "azurerm_virtual_network.shop");
        var text = InsightPlans.Text(view);

        Drawings(view).Should().ContainSingle().Which.Should().Contain("Before").And.Contain("After").And.Contain("<title>old 10.20.1.0/25, 128 addresses</title>")
            .And.Contain("− old").And.Contain("+ aks").And.Contain("~ app").And.Contain(">10.20.3.0<").And.NotContain("clash");
        text.Should().Contain("Address space | 10.20.0.0/23, 10.20.0.0/22 | - | 🔄 Change")
            .And.Contain("web | 10.20.0.0/26 | 59 | No change")
            .And.Contain("app | 10.20.0.128/26, 10.20.0.128/25 | 123 | 🔄 Change")
            .And.Contain("old | 10.20.1.0/25 | 123 | ❌ Destroy")
            .And.Contain("aks | 10.20.2.0/24 | 251 | ➕ Add")
            .And.Contain("This shows only subnets in this plan. Other subnets can use space that looks empty.");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    public void NewAndDestroyedNetworks_HaveOneRow()
    {
        var html = InsightPlans.Render(
        [
            Network("a", "create", null, ["10.0.0.0/16"], inlineAfter: [("x", "10.0.0.0/24")]),
            Network("b", "delete", ["10.1.0.0/16"], null),
        ]);

        Drawings(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.a")).Should().ContainSingle().Which.Should().Contain(">New<").And.NotContain(">Before<").And.NotContain(">After<").And.Contain("<title>x 10.0.0.0/24, 256 addresses</title>", because: "the bar is too narrow for a label");
        Drawings(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.b")).Should().ContainSingle().Which.Should().Contain(">Destroyed<").And.NotContain(">After<");
    }

    [Test]
    public void NetworkWithOneNewSubnet_HasBothRows()
    {
        var html = InsightPlans.Render([Network("shop", "update", ["10.0.0.0/16"], ["10.0.0.0/16"]), Subnet("web", "no-op", ["10.0.0.0/24"], ["10.0.0.0/24"]), Subnet("aks", "create", null, ["10.0.1.0/24"])]);

        Drawings(html).Should().ContainSingle().Which.Should().Contain(">Before<").And.Contain(">After<");
    }

    [Test]
    public void SeveralRanges_HaveADrawingEach_AndIpv6IsListed()
    {
        var view = InsightPlans.ViewMarkup(
            InsightPlans.Render(
            [
                Network("shop", "update", ["10.0.0.0/24", "10.0.1.0/24", "fd00::/48"], ["10.0.0.0/23", "192.168.0.0/24", "fd00::/48"]),
                Subnet("dual", "create", null, ["192.168.0.0/28", "fd00::/64"]),
            ]),
            "azurerm_virtual_network.shop");

        Drawings(view).Should().HaveCount(2, because: "both old ranges are inside the first new one");
        InsightPlans.Text(view).Should().Contain("IPv6 ranges are only in the table.").And.Contain("dual | 192.168.0.0/28, fd00::/64 | 11 | ➕ Add").And.Contain("2 ranges");
    }

    [Test]
    public void OnlyIpv6_OpensTheTable()
    {
        var view = InsightPlans.ViewMarkup(InsightPlans.Render([Network("shop", "update", ["fd00::/48"], ["fd00::/47"])]), "azurerm_virtual_network.shop");

        view.Should().Contain("<details open><summary>Show as table");
        Drawings(view).Should().BeEmpty();
    }

    [Test]
    public void OverlappingSubnets_AreNoted_AlsoBetweenInlineAndSeparate()
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.0.0.0/16"], ["10.0.0.0/16"], inlineBefore: [("a", "10.0.0.0/24")], inlineAfter: [("a", "10.0.0.0/22")]),
            Subnet("b", "create", null, ["10.0.1.0/24"]),
        ]);

        InsightPlans.Notes(html).Should().Equal("⚠️ Subnets of vnet-shop overlap: b and a at 10.0.1.0/24. Azure does not allow that.");
        InsightPlans.SectionText(html, "verdict").Should().Contain("🔎 1 review note: azurerm_virtual_network.shop");
        Drawings(html).Should().ContainSingle().Which.Should().Contain("class=\"clash\"").And.Contain("url(#ht-0)").And.Contain("id=\"ht-0\"");
        InsightPlans.Text(html).Should().Contain("b | 10.0.1.0/24 | 251 | ➕ Add. Overlaps a at 10.0.1.0/24");
    }

    /// <summary>
    /// The provider lists a subnet with a resource of its own also inside the network.
    /// </summary>
    [Test]
    public void SubnetInBothPlaces_IsOneSubnet()
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.0.0.0/16"], ["10.0.0.0/15"], inlineBefore: [("a", "10.0.0.0/24"), ("B", "10.0.1.0/24")], inlineAfter: [("a", "10.0.0.0/24"), ("B", "10.0.1.0/24")]),
            Subnet("a", "no-op", ["10.0.0.0/24"], ["10.0.0.0/24"]),
            Subnet("b", "delete", ["10.0.1.0/24"], null),
            Subnet("c", "create", null, ["10.0.1.0/24"]),
        ]);

        InsightPlans.Notes(html).Should().BeEmpty(because: "b is destroyed, although the network still lists it");
        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.shop")).Split('\n').Count(line => line.StartsWith("a | ", StringComparison.Ordinal)).Should().Be(1);
    }

    [Test]
    public void SubnetOutsideTheAddressSpace_IsNoted_UnlessSeveralRangesContainIt()
    {
        InsightPlans.Notes(InsightPlans.Render([Network("shop", "update", ["10.0.0.0/22"], ["10.0.0.0/23"]), Subnet("a", "no-op", ["10.0.2.0/24"], ["10.0.2.0/24"])]))
            .Should().Equal("⚠️ Not inside the address space of vnet-shop: a 10.0.2.0/24. Azure does not allow a subnet there.");
        InsightPlans.Notes(InsightPlans.Render([Network("shop", "update", ["10.0.0.0/24"], ["10.0.0.0/24", "10.0.1.0/24"]), Subnet("a", "create", null, ["10.0.0.0/23"])]))
            .Should().BeEmpty();
    }

    [Test]
    [Arguments("{\"address_space\": [false, true]}", "{}", "sensitive")]
    [Arguments("{}", "{\"address_space\": [false, true]}", "known only after apply")]
    public void UnreadableAddressSpace_GivesNoClaim(string sensitive, string unknown, string reason)
    {
        var after = unknown == "{}" ? "[\"10.0.0.0/24\", \"10.7.0.0/24\"]" : "[\"10.0.0.0/24\", null]";
        var html = InsightPlans.Render(
        [
            InsightPlans.Change("azurerm_virtual_network.shop", "update", State("vnet-shop", "[\"10.0.0.0/24\"]"), State("vnet-shop", after), unknown, afterSensitive: sensitive),
            Subnet("a", "create", null, ["10.7.0.0/25"]),
        ]);

        InsightPlans.Notes(html).Should().BeEmpty();
        var text = InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.shop"));
        text.Should().Contain($"Ranges that are {reason} are not drawn and were not checked for overlaps.").And.NotContain("Outside").And.NotContain("10.7.0.0/24");
    }

    /// <summary>
    /// Each side follows its own mark; a value that is on both sides is hidden on both.
    /// </summary>
    [Test]
    public void SensitiveAddressSpace_HidesTheMarkedSide()
    {
        string Render(string after) => InsightPlans.Render(
        [
            InsightPlans.Change("azurerm_virtual_network.shop", "update", State("vnet-shop", "[\"10.0.0.0/24\"]"), State("vnet-shop", after), afterSensitive: "{\"address_space\": true}"),
            Subnet("a", "create", null, ["10.7.0.0/25"]),
        ]);

        var other = Render("[\"10.7.0.0/24\"]");

        InsightPlans.Text(InsightPlans.ViewMarkup(other, "azurerm_virtual_network.shop")).Should().Contain("Address space | 10.0.0.0/24, (sensitive) | - | Not compared, sensitive").And.NotContain("Outside");
        other.Should().NotContain("10.7.0.0/24");
        Render("[\"10.0.0.0/24\", \"10.7.0.0/24\"]").Should().NotContain("<div class=\"scale-drawing\"").And.NotContain("10.0.0.0/24").And.NotContain("10.7.0.0/24");
    }

    [Test]
    public void SensitiveSubnetRange_ShowsNothingAboutIt()
    {
        string Render(string range) => InsightPlans.Render(
        [
            Network("shop", "update", ["10.0.0.0/24"], ["10.0.0.0/23"]),
            Subnet("a", "no-op", ["10.0.0.0/25"], ["10.0.0.0/25"]),
            InsightPlans.Change("azurerm_subnet.s", "create", null, SubnetState("s", $"[{range}]"), afterSensitive: "{\"address_prefixes\": true}"),
        ], "--hide-metadata");

        var overlapping = Render("\"10.0.0.0/26\"");

        overlapping.Should().Be(Render("\"192.168.0.0/24\", \"192.168.1.0/24\""), because: "neither an overlap nor the number of ranges may show");
        InsightPlans.Text(overlapping).Should().Contain("s | (sensitive) | - | ➕ Add");
    }

    /// <summary>
    /// The state before the change can be read and the one after it not, or the other way round.
    /// </summary>
    [Test]
    public void SensitivityOfOneSide_HidesOnlyThatSide()
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.0.0.0/24"], ["10.0.0.0/23"]),
            InsightPlans.Change("azurerm_subnet.s", "update", SubnetState("s", "[\"10.0.0.0/26\"]"), SubnetState("s", "[\"10.0.0.128/26\"]"), afterSensitive: "{\"address_prefixes\": [true]}"),
        ]);

        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.shop")).Should().Contain("s | 10.0.0.0/26, (sensitive) | - |");
        html.Should().NotContain("10.0.0.128/26");
    }

    [Test]
    public void EqualNamesInOtherResourceGroups_StaySeparate()
    {
        var html = InsightPlans.Render(
        [
            Network("one", "update", ["10.0.0.0/24"], ["10.0.0.0/23"], name: "vnet", group: "rg-one"),
            Network("two", "update", ["10.0.0.0/24"], ["10.0.0.0/23"], name: "vnet", group: "rg-two"),
            Subnet("a", "create", null, ["10.0.1.0/24"], network: "VNET", group: "RG-one"),
            Subnet("b", "create", null, ["10.0.1.0/25"], network: "vnet", group: "rg-two"),
        ]);

        InsightPlans.Notes(html).Should().BeEmpty();
        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.one")).Should().Contain("a | 10.0.1.0/24").And.NotContain("b | ");
        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.two")).Should().Contain("b | 10.0.1.0/25").And.NotContain("a | ");
    }

    [Test]
    public void NetworkKnownAfterApply_IsFoundByItsReference_OrNamedAsPossible()
    {
        JsonObject[] Changes() =>
        [
            Network("shop", "create", null, ["10.0.0.0/16"]),
            InsightPlans.Change("azurerm_subnet.a", "create", null, "{\"name\": \"a\", \"resource_group_name\": \"rg-net\", \"address_prefixes\": [\"10.0.0.0/24\"]}", "{\"virtual_network_name\": true}"),
        ];

        InsightPlans.Text(InsightPlans.ViewMarkup(InsightPlans.RenderWithReferences(Changes(), ("azurerm_subnet.a", "virtual_network_name", "azurerm_virtual_network.shop.name")), "azurerm_virtual_network.shop"))
            .Should().Contain("a | 10.0.0.0/24 | 251 | ➕ Add").And.NotContain("may belong");
        InsightPlans.Text(InsightPlans.ViewMarkup(InsightPlans.Render(Changes()), "azurerm_virtual_network.shop"))
            .Should().NotContain("a | 10.0.0.0/24").And.Contain("azurerm_subnet.a may belong to this network. The plan does not say it, so they are not shown.");
    }

    [Test]
    public void PeeredNetworkInThePlan_IsCompared_AndNotedOnce()
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.20.0.0/23"], ["10.20.0.0/22"]),
            Network("data", "no-op", ["10.20.3.0/24"], ["10.20.3.0/24"]),
            Peering("shop", "data", "no-op"),
            Peering("data", "shop", "no-op"),
        ]);

        InsightPlans.Notes(html).Should().Equal("⚠️ The address space of vnet-shop overlaps the peered network vnet-data at 10.20.3.0/24. " + PeeringNote);
        InsightPlans.Text(html).Should().Contain("vnet-data (peered) | 10.20.3.0/24 | - | Overlaps at 10.20.3.0/24").And.NotContain("could not be compared");
        Drawings(html).Should().Contain(drawing => drawing.Contains(">vnet-data", StringComparison.Ordinal), because: "the peered network has a row");
    }

    [Test]
    public void NewPeering_WithoutCardsOfTheNetworks_HasTheNote()
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "no-op", ["10.20.0.0/22"], ["10.20.0.0/22"]),
            Network("data", "no-op", ["10.20.3.0/24"], ["10.20.3.0/24"]),
            Peering("shop", "data", "create"),
        ]);

        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().Contain(PeeringNote);
        InsightPlans.SectionText(html, "verdict").Should().Contain("🔎 1 review note: azurerm_virtual_network_peering.shop_data");
    }

    /// <summary>
    /// A note needs a card: the reader could not find it otherwise, although the summary counts it (review #19).
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public void OverlapOfUnchangedNetworks_IsNotedOnlyWithACard(bool hasChangedSubnet)
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "no-op", ["10.20.0.0/22"], ["10.20.0.0/22"]),
            Network("data", "no-op", ["10.20.3.0/24"], ["10.20.3.0/24"]),
            Peering("shop", "data", "no-op"),
            hasChangedSubnet ? Subnet("a", "update", ["10.20.0.0/25"], ["10.20.0.0/24"]) : InsightPlans.Change("test_thing.a", "create", null, "{}"),
        ]);

        InsightPlans.Notes(html).Should().HaveCount(hasChangedSubnet ? 1 : 0);
        if (hasChangedSubnet)
        {
            InsightPlans.SectionText(html, "verdict").Should().Contain("🔎 1 review note: azurerm_virtual_network.shop", because: "the changed subnet gives its network a card");
        }
        else
        {
            html.Should().NotContain("review note");
        }
    }

    [Test]
    public void PeeringWithSensitiveScope_IsNotCompared()
    {
        var peering = Peering("shop", "data", "no-op");
        peering["change"]!["after"]!["peer_complete_virtual_networks_enabled"] = false;
        peering["change"]!["after_sensitive"] = JsonNode.Parse("{\"peer_complete_virtual_networks_enabled\": true}");
        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.20.0.0/23"], ["10.20.0.0/22"]),
            Network("data", "no-op", ["10.20.3.0/24"], ["10.20.3.0/24"]),
            peering,
        ]);

        InsightPlans.Notes(html).Should().BeEmpty();
        InsightPlans.Text(html).Should().Contain("The peered network vnet-data may be peered only with single subnets, so the address spaces were not compared.");
    }

    [Test]
    public void SubnetThatMovesWithANewName_HidesNoOtherSubnet()
    {
        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.20.0.0/23"], ["10.20.0.0/22"], inlineBefore: [("new", "10.20.1.0/24")], inlineAfter: [("new", "10.20.1.0/24")]),
            Network("data", "no-op", ["10.30.0.0/24"], ["10.30.0.0/24"]),
            InsightPlans.Change("azurerm_subnet.a", "update", SubnetState("old", "[\"10.20.0.0/24\"]"), SubnetState("new", "[\"10.30.0.0/25\"]", "vnet-data")),
        ]);

        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_virtual_network.shop")).Should().Contain("new | 10.20.1.0/24 | 251 | No change");
    }

    [Test]
    public void PeeredNetworks_ThatAreNotCompared_AreNamed()
    {
        var subnetPeering = Peering("shop", "data", "no-op");
        foreach (var side in new[] { "before", "after" })
        {
            subnetPeering["change"]![side]!["peer_complete_virtual_networks_enabled"] = false;
        }

        var html = InsightPlans.Render(
        [
            Network("shop", "update", ["10.20.0.0/23"], ["10.20.0.0/22"]),
            Network("data", "no-op", ["10.20.3.0/24"], ["10.20.3.0/24"]),
            subnetPeering,
            Peering("shop", "hub", "no-op"),
            Peering("shop", "gone", "delete"),
        ]);

        InsightPlans.Notes(html).Should().BeEmpty();
        InsightPlans.Text(html).Should().Contain("The peered network vnet-hub is not in this plan, so its range could not be compared.")
            .And.Contain("The peered network vnet-data is peered only with single subnets, so the address spaces were not compared.").And.NotContain("The peered network vnet-gone");
    }

    [Test]
    public void NetworkWithoutAChangeOfRanges_HasNoMap()
    {
        var html = InsightPlans.Render(
        [
            InsightPlans.Change("azurerm_virtual_network.shop", "update", State("vnet-shop", "[\"10.0.0.0/24\"]", tag: "1"), State("vnet-shop", "[\"10.0.0.0/24\"]", tag: "2")),
            Subnet("a", "no-op", ["10.0.0.0/25"], ["10.0.0.0/25"]),
        ]);

        html.Should().NotContain("<div class=\"scale-drawing\"").And.NotContain("This shows only subnets");
    }

    [Test]
    public void UnexpectedForms_AreNamed_AndNeverEndTheRun()
    {
        var html = InsightPlans.Render(
        [
            InsightPlans.Change("azurerm_virtual_network.shop", "update", State("vnet-shop", "[\"10.0.0.0/24\"]"), "{\"name\": 5, \"address_space\": [\"10.0.0.0/24\", \"any\", 7, {\"x\": 1}, null, []], \"subnet\": [\"x\", {\"name\": [1]}, null, {\"address_prefixes\": \"10.0.0.0/25\"}]}"),
            InsightPlans.Change("azurerm_subnet.a", "create", null, "{}"),
            InsightPlans.Change("azurerm_virtual_network_peering.p", "create", null, "{\"remote_virtual_network_id\": 3}"),
        ]);

        InsightPlans.Notes(html).Should().BeEmpty();
        InsightPlans.Text(html).Should().Contain("Ranges that are missing or not understood are not drawn and were not checked for overlaps.");
    }

    private static List<string> Drawings(string html)
        => html.Split("<div class=\"scale-drawing\"").Skip(1).Select(part => part[..part.IndexOf("</svg>", StringComparison.Ordinal)]).ToList();

    private static string List(IEnumerable<string> values) => "[" + string.Join(", ", values.Select(value => $"\"{value}\"")) + "]";

    private static string State(string name, string space, string group = "rg-net", string tag = "1", (string Name, string Range)[]? inline = null)
        => $$"""{"id": "{{Subscription}}{{group}}/providers/Microsoft.Network/virtualNetworks/{{name}}", "name": "{{name}}", "resource_group_name": "{{group}}", "address_space": {{space}}, "tags": {"v": "{{tag}}"}, "subnet": [{{string.Join(", ", (inline ?? []).Select(subnet => $"{{\"name\": \"{subnet.Name}\", \"address_prefixes\": [\"{subnet.Range}\"]}}"))}}]}""";

    private static string SubnetState(string name, string ranges, string network = "vnet-shop", string group = "rg-net")
        => $$"""{"name": "{{name}}", "resource_group_name": "{{group}}", "virtual_network_name": "{{network}}", "address_prefixes": {{ranges}}}""";

    private static JsonObject Network(string key, string action, string[]? before, string[]? after, string? name = null, string group = "rg-net", (string, string)[]? inlineBefore = null, (string, string)[]? inlineAfter = null)
        => InsightPlans.Change(
            "azurerm_virtual_network." + key,
            action,
            before is null ? null : State(name ?? "vnet-" + key, List(before), group, inline: inlineBefore),
            after is null ? null : State(name ?? "vnet-" + key, List(after), group, inline: inlineAfter));

    private static JsonObject Subnet(string key, string action, string[]? before, string[]? after, string network = "vnet-shop", string group = "rg-net")
        => InsightPlans.Change("azurerm_subnet." + key, action, before is null ? null : SubnetState(key, List(before), network, group), after is null ? null : SubnetState(key, List(after), network, group));

    private static JsonObject Peering(string from, string to, string action)
    {
        var state = $$"""{"name": "to-{{to}}", "resource_group_name": "rg-net", "virtual_network_name": "vnet-{{from}}", "remote_virtual_network_id": "{{Subscription}}rg-net/providers/Microsoft.Network/virtualNetworks/vnet-{{to}}"}""";
        return InsightPlans.Change($"azurerm_virtual_network_peering.{from}_{to}", action, action == "create" ? null : state, action == "delete" ? null : state);
    }
}
