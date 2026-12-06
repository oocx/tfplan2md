using AwesomeAssertions;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureRM;

/// <summary>
/// Tests for the <c>azurerm_firewall_policy_rule_collection_group</c> template (layout T1, F1–F15).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
public class FirewallPolicyRuleCollectionGroupTemplateTests
{
    private const string Type = "azurerm_firewall_policy_rule_collection_group";
    private const string Provider = "registry.terraform.io/hashicorp/azurerm";
    private const string Ipg = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.Network/ipGroups/";
    private const string NetworkHeader = "| Change | Rule | Protocols | Source | Destination | Ports | Description |";

    private static string NetRule(string name, string protocol = "TCP", string port = "443", string destinations = "\"10.0.0.4\"", string extra = "")
        => $$"""{"name":"{{name}}","protocols":["{{protocol}}"],"source_addresses":["10.1.0.0/16"],"source_ip_groups":[],"destination_addresses":[{{destinations}}],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["{{port}}"],"description":null{{extra}}}""";

    private static string Coll(string name, int priority, string rules, string action = "Allow")
        => $$"""{"name":"{{name}}","priority":{{priority}},"action":"{{action}}","rule":[{{rules}}]}""";

    private static string Group(string network = "", string application = "", string nat = "", int priority = 500)
        => $$"""{"name":"rcg","priority":{{priority}},"firewall_policy_id":"x","nat_rule_collection":[{{nat}}],"network_rule_collection":[{{network}}],"application_rule_collection":[{{application}}]}""";

    private static string Render(string[] actions, string? before, string? after, string? afterUnknown = null, string? afterSensitive = null, params string[] args)
        => RenderWithSensitivity(actions, before, after, afterUnknown, afterSensitive, afterSensitive, args);

    private static string RenderWithSensitivity(
        string[] actions,
        string? before,
        string? after,
        string? afterUnknown = null,
        string? beforeSensitive = null,
        string? afterSensitive = null,
        params string[] args)
        => RenderWithCliDefaults(
            PlanJson([Res(actions, before, after, address: $"{Type}.g", type: Type, provider: Provider, afterUnknown: afterUnknown, afterSensitive: afterSensitive, beforeSensitive: beforeSensitive)]),
            args).Markdown;

    private static string Update(string before, string after, params string[] args) => Render(["update"], before, after, null, null, args);

    private static string Line(string markdown, string start)
        => markdown.Split('\n').Single(line => line.StartsWith(start, StringComparison.Ordinal));

    [Test]
    public void Render_Update_UsesTemplate()
        => Update(Group(Coll("C", 100, NetRule("a"))), Group(Coll("C", 100, NetRule("a", port: "80"))))
            .Should().Contain("#### 🔄 Network rule collection `C` — priority `100`, `✅ Allow`").And.NotContain("network_rule_collection");

    [Test]
    public void Render_Create_UsesTemplate()
        => Render(["create"], null, Group(Coll("C", 100, NetRule("a")))).Should().Contain("#### Network rule collection `C` — priority `100`");

    [Test]
    public void Render_Replace_UsesTemplate()
        => Render(["delete", "create"], Group(Coll("C", 100, NetRule("a"))), Group(Coll("C", 100, NetRule("b"))))
            .Should().Contain("#### 🔄 Network rule collection `C`").And.Contain("| ➕ | `🆔 b` |").And.Contain("| ❌ | `🆔 a` |");

    [Test]
    public void Render_Delete_UsesTemplate()
        => Render(["delete"], Group(Coll("C", 100, NetRule("a"))), null).Should().Contain("#### Network rule collection `C` — priority `100`");

    [Test]
    public void Render_CollectionHeading_ContainsMarkerTypeNamePriorityAndAction()
    {
        var markdown = Update(Group(Coll("C", 160, NetRule("a"), "Deny")), Group(Coll("C", 160, NetRule("a", port: "80"), "Deny")));

        markdown.Should().Contain("#### 🔄 Network rule collection `C` — priority `160`, `⛔ Deny`");
    }

    [Test]
    public void Render_ChangedPriority_HeadingShowsBeforeAndAfter()
        => Update(Group(Coll("E", 170, NetRule("a"))), Group(Coll("E", 175, NetRule("a"))))
            .Should().Contain("— priority `170` → `175`, `✅ Allow`");

    [Test]
    public void Render_ChangedAction_HeadingShowsBeforeAndAfter()
        => Update(Group(Coll("E", 170, NetRule("a"), "Allow")), Group(Coll("E", 170, NetRule("a"), "Deny")))
            .Should().Contain("— priority `170`, `✅ Allow` → `⛔ Deny`");

    [Test]
    public void Render_CollectionLevelOnlyChange_HeadingAndNoRuleChangesText()
    {
        var markdown = Update(Group(Coll("E", 170, NetRule("a"))), Group(Coll("E", 175, NetRule("a"))));

        markdown.Should().Contain("No rule changes.");
        markdown.Should().NotContain(NetworkHeader);
    }

    [Test]
    public void Render_RuleInsertedInMiddle_OnlyInsertedRuleShown()
    {
        var markdown = Update(
            Group(Coll("C", 100, $"{NetRule("a")},{NetRule("c")},{NetRule("d")}")),
            Group(Coll("C", 100, $"{NetRule("a")},{NetRule("b")},{NetRule("c")},{NetRule("d")}")));

        markdown.Should().Contain("| ➕ | `🆔 b` |");
        markdown.Should().NotContain("🆔 a`").And.NotContain("🆔 c`").And.NotContain("🆔 d`");
    }

    [Test]
    public void Render_CollectionInsertedInMiddle_OtherCollectionsHidden()
    {
        var markdown = Update(
            Group($"{Coll("A", 100, NetRule("a"))},{Coll("C", 300, NetRule("c"))}"),
            Group($"{Coll("A", 100, NetRule("a"))},{Coll("B", 200, NetRule("b"))},{Coll("C", 300, NetRule("c"))}"));

        markdown.Should().Contain("#### ➕ Network rule collection `B`");
        markdown.Should().NotContain("collection `A`").And.NotContain("collection `C`");
    }

    [Test]
    public void Render_SameNameInDifferentCollectionTypes_MatchedWithinType()
    {
        var app = """{"name":"same","priority":100,"action":"Allow","rule":[{"name":"r","protocols":[{"type":"Https","port":443}],"source_addresses":["*"],"destination_fqdns":["a.example.com"]}]}""";
        var markdown = Update(Group(application: app), Group(Coll("same", 100, NetRule("r")), app));

        markdown.Should().Contain("#### ➕ Network rule collection `same`");
        markdown.Should().NotContain("Application rule collection");
    }

    [Test]
    public void Render_NetworkRules_HaveNetworkColumns()
        => Update(Group(Coll("C", 1, NetRule("a"))), Group(Coll("C", 1, NetRule("a", port: "80")))).Should().Contain(NetworkHeader);

    [Test]
    public void Render_ApplicationRules_HaveApplicationColumns()
    {
        var rule = """{"name":"r","protocols":[{"type":"Https","port":443}],"source_addresses":["*"],"destination_fqdns":["a.example.com"],"terminate_tls":true}""";
        Render(["create"], null, Group(application: Coll("A", 1, rule)))
            .Should().Contain("| Rule | Protocols | Source | Destination | TLS inspection | Description |")
            .And.Contain("| `🆔 r` | `Https:443` | `✳️` | `a.example.com` |");
    }

    [Test]
    public void Render_NatRules_HaveNatColumns()
    {
        var rule = """{"name":"web","protocols":["TCP"],"source_addresses":["*"],"destination_address":"20.1.2.3","destination_ports":["443"],"translated_address":"10.0.1.4","translated_port":"8443"}""";
        Render(["create"], null, Group(nat: Coll("N", 100, rule, "Dnat")))
            .Should().Contain("| Rule | Protocols | Source | Destination | Translated | Description |")
            .And.Contain("| `🌐 20.1.2.3`<br>`🔌 443` | `🌐 10.0.1.4`<br>`🔌 8443` |");
    }

    [Test]
    public void BuildSourceCell_AddressesAndIpGroups_MergedWithKindMarkers()
    {
        var rule = $$"""{"name":"r","protocols":["TCP"],"source_addresses":["10.0.0.0/24"],"source_ip_groups":["{{Ipg}}ipg-app"],"destination_ports":["1"]}""";
        Render(["create"], null, Group(Coll("C", 1, rule))).Should().Contain("| `🌐 10.0.0.0/24`<br>`🆔 ipg-app` |");
    }

    [Test]
    public void BuildDestinationCell_NetworkRule_MergesAddressesIpGroupsAndFqdns()
    {
        var rule = $$"""{"name":"r","protocols":["TCP"],"source_addresses":["*"],"destination_addresses":["10.0.0.4"],"destination_ip_groups":["{{Ipg}}ipg-db"],"destination_fqdns":["db.example.com"],"destination_ports":["1"]}""";
        Render(["create"], null, Group(Coll("C", 1, rule))).Should().Contain("| `🌐 10.0.0.4`<br>`🆔 ipg-db`<br>`db.example.com` |");
    }

    [Test]
    public void BuildDestinationCell_ApplicationRule_MergesAllFiveKinds()
    {
        var rule = """{"name":"r","protocols":[{"type":"Https","port":443}],"source_addresses":["*"],"destination_addresses":["10.0.0.4"],"destination_fqdns":["a.example.com"],"destination_urls":["a.example.com/x"],"destination_fqdn_tags":["WindowsUpdate"],"web_categories":["News"]}""";
        Render(["create"], null, Group(application: Coll("A", 1, rule)))
            .Should().Contain("| `🌐 10.0.0.4`<br>`a.example.com`<br>`📄 a.example.com/x`<br>`🏷️ WindowsUpdate`<br>`📚 News` |");
    }

    [Test]
    public void BuildIpGroupItem_AzureResourceId_ShowsResourceNameLabel()
        => FirewallPolicyRuleCells.BuildIpGroupItem(Ipg + "ipg-app").Should().Be("🆔 ipg-app");

    [Test]
    public void BuildIpGroupItem_NotAResourceId_ShowsRawValue()
        => FirewallPolicyRuleCells.BuildIpGroupItem("ipg-app").Should().Be("ipg-app");

    [Test]
    public void Render_ChangedRule_DiffsChangedCellsAndShowsSingleValuesInOthers()
    {
        var row = Line(
            Render(["update"], Group(Coll("C", 1, NetRule("a"))), Group(Coll("C", 1, NetRule("a", destinations: "\"10.0.0.5\",\"10.0.0.6\""))), null, null, "--render-target", "github"),
            "| 🔄 |");

        row.Should().Be("| 🔄 | `🆔 a` | `🔗 TCP` | `🌐 10.1.0.0/16` | - `🌐 10.0.0.4`<br>+ `🌐 10.0.0.5`<br>+ `🌐 10.0.0.6` | `🔌 443` | - |");
    }

    [Test]
    public void Render_HttpHeadersChange_VisibleInDescriptionCell()
    {
        static string App(string value) => $$"""{"name":"r","protocols":[{"type":"Https","port":443}],"source_addresses":["*"],"destination_fqdns":["a"],"http_headers":[{"name":"X","value":"{{value}}"}],"description":"d"}""";
        var row = Line(Render(["update"], Group(application: Coll("A", 1, App("1"))), Group(application: Coll("A", 1, App("2"))), null, null, "--render-target", "github"), "| 🔄 |");

        row.Should().EndWith("| `d`<br>- `http_headers: [{\"name\":\"X\",\"value\":\"1\"}]`<br>+ `http_headers: [{\"name\":\"X\",\"value\":\"2\"}]` |");
    }

    [Test]
    public void Render_KnownAfterApplyWithoutReferences_PlainPlaceholder()
    {
        var before = Group(Coll("C", 1, $$"""{"name":"a","protocols":["TCP"],"destination_ip_groups":["{{Ipg}}old"],"destination_ports":["1"]}"""));
        var after = Group(Coll("C", 1, """{"name":"a","protocols":["TCP"],"destination_ports":["1"]}"""));

        Render(["update"], before, after, """{"network_rule_collection":[{"rule":[{"destination_ip_groups":true}]}]}""", null, "--render-target", "github")
            .Should().Contain("- `🆔 old`<br>+ `(known after apply)`");
    }

    [Test]
    public void ResolveLabels_WholeAttributeUnknownWithReferences_OneLabelPerReferencedResource()
        => FirewallPolicyKnownAfterApplyLabels.ResolveLabels(["azurerm_ip_group.a.id", "azurerm_ip_group.a", "azurerm_ip_group.b.id"], wholeUnknown: true, 0)
            .Should().Equal("(known after apply: azurerm_ip_group.a)", "(known after apply: azurerm_ip_group.b)");

    [Test]
    public void ResolveLabels_UnknownElementsMatchingReferenceCount_AssignsByPosition()
        => FirewallPolicyKnownAfterApplyLabels.ResolveLabels(["azurerm_ip_group.a.id", "azurerm_ip_group.b.id"], wholeUnknown: false, 2)
            .Should().Equal("(known after apply: azurerm_ip_group.a)", "(known after apply: azurerm_ip_group.b)");

    [Test]
    public void ResolveLabels_SingleReference_UsedForEveryUnknownElement()
        => FirewallPolicyKnownAfterApplyLabels.ResolveLabels(["azurerm_ip_group.a.id"], wholeUnknown: false, 3)
            .Should().Equal(Enumerable.Repeat("(known after apply: azurerm_ip_group.a)", 3));

    [Test]
    public void ResolveLabels_NoReferences_PlainPlaceholder()
        => FirewallPolicyKnownAfterApplyLabels.ResolveLabels(null, wholeUnknown: true, 0).Should().Equal("(known after apply)");

    [Test]
    public void ResolveLabels_CountMismatch_PlainPlaceholders()
        => FirewallPolicyKnownAfterApplyLabels.ResolveLabels(["azurerm_ip_group.a.id", "azurerm_ip_group.b.id"], wholeUnknown: false, 3)
            .Should().Equal(Enumerable.Repeat("(known after apply)", 3));

    [Test]
    public void Render_UnchangedRulesAndCollections_HiddenByDefault()
    {
        var markdown = Update(
            Group($"{Coll("A", 100, NetRule("a"))},{Coll("C", 200, $"{NetRule("c1")},{NetRule("c2")}")}"),
            Group($"{Coll("A", 100, NetRule("a"))},{Coll("C", 200, $"{NetRule("c1")},{NetRule("c2", port: "80")}")}"));

        markdown.Should().NotContain("collection `A`").And.NotContain("`🆔 c1`").And.NotContain("⏺️");
        markdown.Should().Contain("| 🔄 | `🆔 c2` |");
    }

    [Test]
    public void Render_ShowUnchangedValues_UnchangedRulesAndCollectionsWithMarker()
    {
        var markdown = Update(
            Group($"{Coll("A", 100, NetRule("a"))},{Coll("C", 200, $"{NetRule("c1")},{NetRule("c2")}")}"),
            Group($"{Coll("A", 100, NetRule("a"))},{Coll("C", 200, $"{NetRule("c1")},{NetRule("c2", port: "80")}")}"),
            "--show-unchanged-values");

        markdown.Should().Contain("#### ⏺️ Network rule collection `A`").And.Contain("| ⏺️ | `🆔 a` |").And.Contain("| ⏺️ | `🆔 c1` |");
    }

    [Test]
    public void Render_Collections_OrderedNatNetworkApplicationThenPriorityThenName()
    {
        var nat = Coll("n", 900, """{"name":"r","protocols":["TCP"],"source_addresses":["*"],"destination_address":"1.2.3.4","destination_ports":["1"],"translated_address":"10.0.0.1","translated_port":"1"}""", "Dnat");
        var app = Coll("a", 50, """{"name":"r","protocols":[{"type":"Https","port":443}],"source_addresses":["*"],"destination_fqdns":["x"]}""");
        var markdown = Render(["create"], null, Group($"{Coll("net-b", 200, NetRule("r"))},{Coll("net-z", 100, NetRule("r"))},{Coll("net-a", 200, NetRule("r"))}", app, nat));

        var headings = markdown.Split('\n').Where(line => line.StartsWith("#### ", StringComparison.Ordinal) && line.Contains("rule collection", StringComparison.Ordinal)).ToList();
        headings.Select(h => h.Split('`')[1]).Should().Equal("n", "net-z", "net-a", "net-b", "a");
    }

    [Test]
    public void Render_Create_AllCollectionsAndRulesWithoutChangeColumn()
    {
        var markdown = Render(["create"], null, Group(Coll("C", 1, $"{NetRule("a")},{NetRule("b")}")));

        markdown.Should().Contain("| Rule | Protocols | Source | Destination | Ports | Description |").And.NotContain("| Change |");
        markdown.Should().Contain("| `🆔 a` |").And.Contain("| `🆔 b` |");
    }

    [Test]
    public void Render_Delete_AllCollectionsAndRulesWithoutChangeColumn()
    {
        var markdown = Render(["delete"], Group(Coll("C", 1, $"{NetRule("a")},{NetRule("b")}")), null);

        markdown.Should().Contain("| Rule | Protocols | Source | Destination | Ports | Description |").And.NotContain("| Change |");
        markdown.Should().Contain("| `🆔 a` |").And.Contain("| `🆔 b` |");
    }

    [Test]
    public void Render_DuplicateRuleNames_FallsBackToGenericRenderer()
    {
        var markdown = Update(Group(Coll("C", 1, $"{NetRule("a")},{NetRule("a")}")), Group(Coll("C", 1, $"{NetRule("a")},{NetRule("a", port: "80")}")));

        markdown.Should().NotContain("rule collection `C`");
        markdown.Should().Contain("rule[1].destination_ports");
    }

    [Test]
    public void Render_UnknownCollectionList_FallsBackToGenericRenderer()
    {
        var markdown = Render(["update"], Group(Coll("C", 1, NetRule("a"))), """{"name":"rcg","priority":500,"firewall_policy_id":"x"}""", """{"network_rule_collection":true}""");

        markdown.Should().NotContain("rule collection `C`");
        markdown.Should().Contain("network_rule_collection");
    }

    [Test]
    public void Render_GroupPriorityChange_ShownInAttributeTableWithoutCollectionRows()
    {
        var markdown = Update(Group(Coll("C", 1, NetRule("a")), priority: 500), Group(Coll("C", 1, NetRule("a", port: "80")), priority: 510));

        markdown.Should().Contain("| priority | `500` | `510` |");
        markdown.Should().NotContain("**network_rule_collection**").And.NotContain("network_rule_collection[");
    }

    [Test]
    public void Render_OnlyCollectionChanges_NoAttributeChangesMessageAbsent()
    {
        var markdown = Update(Group(Coll("C", 1, NetRule("a"))), Group(Coll("C", 1, NetRule("a", port: "80"))));

        markdown.Should().NotContain("No attribute changes").And.NotContain("| Attribute |");
    }

    [Test]
    public void Render_SensitiveRuleValue_MaskedWithoutShowSensitive()
    {
        var markdown = Render(
            ["update"],
            Group(Coll("C", 1, NetRule("a", extra: ",\"secret_note\":\"old\""))),
            Group(Coll("C", 1, NetRule("a", port: "80", extra: ",\"secret_note\":\"new\""))),
            null,
            """{"network_rule_collection":[{"rule":[{"description":true,"secret_note":true}]}]}""");

        markdown.Should().NotContain("old").And.NotContain("new\"");
        markdown.Should().Contain("`(sensitive)`");
    }

    [Test]
    public void Render_CreateWithUnknownNullCollectionList_FallsBackToGenericRenderer()
    {
        var after = """{"name":"rcg","priority":500,"firewall_policy_id":"x","nat_rule_collection":[],"network_rule_collection":null,"application_rule_collection":[]}""";
        var markdown = Render(["create"], null, after, """{"network_rule_collection":true}""");

        markdown.Should().Contain("| network_rule_collection | `(known after apply)` |");
    }

    [Test]
    public void Render_CreateWithUnknownNullRuleList_FallsBackToGenericRenderer()
    {
        var after = """{"name":"rcg","priority":500,"firewall_policy_id":"x","nat_rule_collection":[],"network_rule_collection":[{"name":"C","priority":100,"action":"Allow","rule":null}],"application_rule_collection":[]}""";
        var markdown = Render(["create"], null, after, """{"network_rule_collection":[{"rule":true}]}""");

        markdown.Should().NotContain("#### Network rule collection `C`");
        markdown.Should().Contain("**network_rule_collection** `C`");
        markdown.Should().Contain("rule | `(known after apply)` |");
    }

    [Test]
    public void Render_OrderOnlyCollectionChange_FallsBackToGenericRenderer()
    {
        var before = Group($"{Coll("A", 100, NetRule("a"))},{Coll("B", 200, NetRule("b"))}");
        var after = Group($"{Coll("B", 200, NetRule("b"))},{Coll("A", 100, NetRule("a"))}");
        var markdown = Update(before, after);

        markdown.Should().NotContain("rule collection");
        markdown.Should().Contain("| network_rule_collection |").And.Contain("🔀\u00A0order changed");
    }

    [Test]
    public void Render_OrderOnlyRuleChange_FallsBackToGenericRenderer()
    {
        var before = Group(Coll("C", 100, $"{NetRule("a")},{NetRule("b")}"));
        var after = Group(Coll("C", 100, $"{NetRule("b")},{NetRule("a")}"));
        var markdown = Update(before, after);

        markdown.Should().NotContain("No rule changes.");
        markdown.Should().Contain("**network_rule_collection** `C`").And.Contain("rule |").And.Contain("🔀\u00A0order changed");
    }

    [Test]
    public void Render_OrderOnlyRulePrimitiveAttribute_KeepsTemplate()
    {
        var beforeRule = """{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16","10.2.0.0/16"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["443"],"description":null}""";
        var afterRule = """{"name":"a","protocols":["TCP"],"source_addresses":["10.2.0.0/16","10.1.0.0/16"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["443"],"description":null}""";
        var markdown = Render(["update"], Group(Coll("C", 1, beforeRule)), Group(Coll("C", 1, afterRule)), null, null, "--render-target", "github");

        markdown.Should().Contain("#### 🔄\u00A0Network rule collection `C`");
        markdown.Should().Contain("| 🔄 | `🆔\u00A0a` |");
    }

    [Test]
    public void Render_MultilineRuleDescription_InlineDiff_KeepsValidTableRow()
    {
        var before = Group(Coll("C", 1, """{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["443"],"description":"line 1\nline 2"}"""));
        var after = Group(Coll("C", 1, """{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["443"],"description":"line 1\r\nline|2"}"""));

        var row = Line(Render(["update"], before, after, null, null, "--render-target", "azuredevops"), "| 🔄 |");

        row.Should().Contain("- line 1<br>line 2</span>");
        row.Should().Contain("+ line 1<br>line&#124;2</span>");
    }

    [Test]
    public void Render_NatRuleWithTranslatedFqdn_ShowsFqdnInTranslatedColumn()
    {
        var beforeRule = """{"name":"ssh","protocols":["TCP"],"source_addresses":["203.0.113.0/24"],"destination_address":"20.1.2.4","destination_ports":["22"],"translated_address":null,"translated_fqdn":"jump.old.example.com","translated_port":"22"}""";
        var afterRule = """{"name":"ssh","protocols":["TCP"],"source_addresses":["203.0.113.0/24"],"destination_address":"20.1.2.4","destination_ports":["22"],"translated_address":null,"translated_fqdn":"jump.new.example.com","translated_port":"22"}""";

        var createMarkdown = Render(["create"], null, Group(nat: Coll("dnat-ssh", 110, beforeRule, "Dnat")));
        createMarkdown.Should().Contain("| `🆔 ssh` | `🔗 TCP` | `🌐 203.0.113.0/24` | `🌐 20.1.2.4`<br>`🔌 22` | `jump.old.example.com`<br>`🔌 22` | - |");

        var updateMarkdown = Render(["update"], Group(nat: Coll("dnat-ssh", 110, beforeRule, "Dnat")), Group(nat: Coll("dnat-ssh", 110, afterRule, "Dnat")), null, null, "--render-target", "github");
        updateMarkdown.Should().Contain("- `jump.old.example.com`<br>- `🔌 22`<br>+ `jump.new.example.com`<br>+ `🔌 22`");
    }

    [Test]
    public void Render_KnownAfterApplyWithConfigurationReferences_ShowsReferencedResources()
    {
        var planJson = $$"""
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "{{Type}}.g",
                  "mode": "managed",
                  "type": "{{Type}}",
                  "name": "g",
                  "provider_name": "{{Provider}}",
                  "change": {
                    "actions": ["update"],
                    "before": {
                      "name": "rcg",
                      "priority": 500,
                      "firewall_policy_id": "x",
                      "nat_rule_collection": [],
                      "network_rule_collection": [
                        {
                          "name": "C",
                          "priority": 100,
                          "action": "Allow",
                          "rule": [
                            {
                              "name": "whole-unknown",
                              "protocols": ["TCP"],
                              "source_addresses": ["10.1.0.0/16"],
                              "source_ip_groups": [],
                              "destination_addresses": [],
                              "destination_ip_groups": ["{{Ipg}}old-a"],
                              "destination_fqdns": [],
                              "destination_ports": ["443"],
                              "description": null
                            },
                            {
                              "name": "partial-unknown",
                              "protocols": ["TCP"],
                              "source_addresses": ["10.1.0.0/16"],
                              "source_ip_groups": [],
                              "destination_addresses": [],
                              "destination_ip_groups": ["{{Ipg}}old-b"],
                              "destination_fqdns": [],
                              "destination_ports": ["443"],
                              "description": null
                            }
                          ]
                        }
                      ],
                      "application_rule_collection": []
                    },
                    "after": {
                      "name": "rcg",
                      "priority": 500,
                      "firewall_policy_id": "x",
                      "nat_rule_collection": [],
                      "network_rule_collection": [
                        {
                          "name": "C",
                          "priority": 100,
                          "action": "Allow",
                          "rule": [
                            {
                              "name": "whole-unknown",
                              "protocols": ["TCP"],
                              "source_addresses": ["10.1.0.0/16"],
                              "source_ip_groups": [],
                              "destination_addresses": [],
                              "destination_ip_groups": null,
                              "destination_fqdns": [],
                              "destination_ports": ["443"],
                              "description": null
                            },
                            {
                              "name": "partial-unknown",
                              "protocols": ["TCP"],
                              "source_addresses": ["10.1.0.0/16"],
                              "source_ip_groups": [],
                              "destination_addresses": [],
                              "destination_ip_groups": ["{{Ipg}}kept", null],
                              "destination_fqdns": [],
                              "destination_ports": ["443"],
                              "description": null
                            }
                          ]
                        }
                      ],
                      "application_rule_collection": []
                    },
                    "after_unknown": {
                      "network_rule_collection": [
                        {
                          "rule": [
                            { "destination_ip_groups": true },
                            { "destination_ip_groups": [false, true] }
                          ]
                        }
                      ]
                    },
                    "before_sensitive": {},
                    "after_sensitive": {}
                  }
                }
              ],
              "configuration": {
                "root_module": {
                  "resources": [
                    {
                      "address": "{{Type}}.g",
                      "mode": "managed",
                      "type": "{{Type}}",
                      "name": "g",
                      "expressions": {
                        "network_rule_collection": [
                          {
                            "name": { "constant_value": "C" },
                            "rule": [
                              {
                                "name": { "constant_value": "whole-unknown" },
                                "destination_ip_groups": {
                                  "references": ["azurerm_ip_group.new_a.id", "azurerm_ip_group.new_a"]
                                }
                              },
                              {
                                "name": { "constant_value": "partial-unknown" },
                                "destination_ip_groups": {
                                  "references": ["azurerm_ip_group.new_b.id", "azurerm_ip_group.new_b"]
                                }
                              }
                            ]
                          }
                        ]
                      }
                    }
                  ]
                }
              }
            }
            """;

        var markdown = RenderWithCliDefaults(planJson, "--render-target", "github").Markdown;

        Line(markdown, "| 🔄 | `🆔 whole-unknown`").Should().Contain("- `🆔 old-a`<br>+ `(known after apply: azurerm_ip_group.new_a)`");
        Line(markdown, "| 🔄 | `🆔 partial-unknown`").Should().Contain("- `🆔 old-b`<br>+ `🆔 kept`<br>+ `(known after apply: azurerm_ip_group.new_b)`");
    }

    [Test]
    public void Render_PerElementSourceAddressesAndIpGroupsSensitivity_MasksOnlySensitiveElements()
    {
        var beforeRule = $$"""{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16","10.9.9.0/24"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":["{{Ipg}}ipg-ok","{{Ipg}}ipg-secret-old"],"destination_fqdns":[],"destination_ports":["443"],"description":null}""";
        var afterRule = $$"""{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16","10.8.8.0/24"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":["{{Ipg}}ipg-ok","{{Ipg}}ipg-secret-new"],"destination_fqdns":[],"destination_ports":["8443"],"description":null}""";
        var unchangedSensitiveRule = $$"""{"name":"b","protocols":["TCP"],"source_addresses":["10.2.0.0/16","10.7.7.0/24"],"source_ip_groups":[],"destination_addresses":["10.0.0.5"],"destination_ip_groups":["{{Ipg}}ipg-ok","{{Ipg}}ipg-secret-unchanged"],"destination_fqdns":[],"destination_ports":["443"],"description":null}""";
        var unchangedSensitiveRuleAfter = $$"""{"name":"b","protocols":["TCP"],"source_addresses":["10.2.0.0/16","10.7.7.0/24"],"source_ip_groups":[],"destination_addresses":["10.0.0.5"],"destination_ip_groups":["{{Ipg}}ipg-ok","{{Ipg}}ipg-secret-unchanged"],"destination_fqdns":[],"destination_ports":["8443"],"description":null}""";
        var sensitive = """{"network_rule_collection":[{"rule":[{"source_addresses":[false,true],"destination_ip_groups":[false,true]},{"source_addresses":[false,true],"destination_ip_groups":[false,true]}]}]}""";

        var maskedMarkdown = Render(
            ["update"],
            Group(Coll("C", 1, $"{beforeRule},{unchangedSensitiveRule}")),
            Group(Coll("C", 1, $"{afterRule},{unchangedSensitiveRuleAfter}")),
            null,
            sensitive,
            "--render-target",
            "github");

        var changedRow = Line(maskedMarkdown, "| 🔄 | `🆔 a`");
        changedRow.Should().Contain("| - `🌐 10.1.0.0/16`<br>- `(sensitive)`<br>+ `🌐 10.1.0.0/16`<br>+ `(sensitive)` |");
        changedRow.Should().Contain("| - `🌐 10.0.0.4`<br>- `🆔 ipg-ok`<br>- `(sensitive)`<br>+ `🌐 10.0.0.4`<br>+ `🆔 ipg-ok`<br>+ `(sensitive)` |");
        changedRow.Should().NotContain("10.9.9.0/24").And.NotContain("10.8.8.0/24");
        changedRow.Should().NotContain("ipg-secret-old").And.NotContain("ipg-secret-new");
        changedRow.Should().NotContain("🌐 (sensitive)").And.NotContain("🆔 (sensitive)");

        var unchangedColumnRow = Line(maskedMarkdown, "| 🔄 | `🆔 b`");
        unchangedColumnRow.Should().Contain("| `🌐 10.2.0.0/16`<br>`(sensitive)` |");
        unchangedColumnRow.Should().Contain("| `🌐 10.0.0.5`<br>`🆔 ipg-ok`<br>`(sensitive)` |");
        unchangedColumnRow.Should().NotContain("10.7.7.0/24").And.NotContain("ipg-secret-unchanged");

        var unmaskedMarkdown = Render(
            ["update"],
            Group(Coll("C", 1, $"{beforeRule},{unchangedSensitiveRule}")),
            Group(Coll("C", 1, $"{afterRule},{unchangedSensitiveRuleAfter}")),
            null,
            sensitive,
            "--show-sensitive",
            "--render-target",
            "github");
        var unmaskedRow = Line(unmaskedMarkdown, "| 🔄 | `🆔 a`");
        unmaskedRow.Should().Contain("10.8.8.0/24").And.Contain("ipg-secret-new");
    }

    [Test]
    public void Render_ApplicationProtocolsDescendantSensitivity_MasksSensitiveProtocolOnly()
    {
        var rule = """{"name":"app","protocols":[{"type":"Https","port":443},{"type":"Http","port":80}],"source_addresses":["*"],"destination_fqdns":["a.example.com"]}""";
        var sensitive = """{"application_rule_collection":[{"rule":[{"protocols":[{"port":true},{"port":false}]}]}]}""";

        var maskedMarkdown = Render(["create"], null, Group(application: Coll("A", 100, rule)), null, sensitive);
        var maskedRow = Line(maskedMarkdown, "| `🆔 app`");
        maskedRow.Should().Contain("| `(sensitive)`<br>`Http:80` |");
        maskedRow.Should().NotContain("443").And.NotContain("Https");

        var unmaskedMarkdown = Render(["create"], null, Group(application: Coll("A", 100, rule)), null, sensitive, "--show-sensitive");
        Line(unmaskedMarkdown, "| `🆔 app`").Should().Contain("| `Https:443`<br>`Http:80` |");
    }

    [Test]
    public void Render_HttpHeadersUnchangedSensitiveSibling_MasksHttpHeadersInDescriptionCell()
    {
        static string App(string envValue)
            => $$"""{"name":"r","protocols":[{"type":"Https","port":443}],"source_addresses":["*"],"destination_fqdns":["a.example.com"],"http_headers":[{"name":"X-Auth","value":"top-secret-token"},{"name":"X-Env","value":"{{envValue}}"}],"description":"desc"}""";

        var sensitive = """{"application_rule_collection":[{"rule":[{"http_headers":[{"value":true},{"value":false}]}]}]}""";

        var maskedMarkdown = RenderWithSensitivity(
            ["update"],
            Group(application: Coll("A", 100, App("staging"))),
            Group(application: Coll("A", 100, App("prod"))),
            afterUnknown: null,
            beforeSensitive: sensitive,
            afterSensitive: sensitive,
            "--render-target",
            "github");
        var maskedRow = Line(maskedMarkdown, "| 🔄 | `🆔 r`");
        maskedRow.Should().NotContain("top-secret-token");
        maskedRow.Should().EndWith("| `desc`<br>- `http_headers: (sensitive)`<br>+ `http_headers: (sensitive)` |");

        // Also ensure asymmetric sensitivity on only one side does not leak the sensitive sibling.
        var asymmetricMasked = RenderWithSensitivity(
            ["update"],
            Group(application: Coll("A", 100, App("staging"))),
            Group(application: Coll("A", 100, App("prod"))),
            afterUnknown: null,
            beforeSensitive: "{}",
            afterSensitive: sensitive,
            "--render-target",
            "github");
        Line(asymmetricMasked, "| 🔄 | `🆔 r`").Should().NotContain("top-secret-token");

        var unmaskedMarkdown = RenderWithSensitivity(
            ["update"],
            Group(application: Coll("A", 100, App("staging"))),
            Group(application: Coll("A", 100, App("prod"))),
            afterUnknown: null,
            beforeSensitive: sensitive,
            afterSensitive: sensitive,
            "--show-sensitive",
            "--render-target",
            "github");
        Line(unmaskedMarkdown, "| 🔄 | `🆔 r`").Should().Contain("top-secret-token").And.Contain("prod");
    }

    [Test]
    public void ItemText_KnownAfterApplyAndSensitivePlaceholders_AreNotPrefixedWithKindMarkers()
    {
        string[] attributes =
        [
            "source_addresses",
            "destination_addresses",
            "destination_address",
            "translated_address",
            "destination_urls",
            "destination_fqdn_tags",
            "web_categories",
        ];

        foreach (var attribute in attributes)
        {
            FirewallPolicyRuleCells.ItemText(attribute, "(known after apply)", FirewallPolicyRuleType.Network, Provider)
                .Should().Be("(known after apply)");
            FirewallPolicyRuleCells.ItemText(attribute, "(known after apply: azurerm_public_ip.fw)", FirewallPolicyRuleType.Nat, Provider)
                .Should().Be("(known after apply: azurerm_public_ip.fw)");
            FirewallPolicyRuleCells.ItemText(attribute, "(sensitive)", FirewallPolicyRuleType.Application, Provider)
                .Should().Be("(sensitive)");
        }
    }

    [Test]
    public void Render_UnknownAddressesTranslatedAddressAndUrls_DoNotPrependKindMarkers()
    {
        var planJson = $$"""
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "{{Type}}.g",
                  "mode": "managed",
                  "type": "{{Type}}",
                  "name": "g",
                  "provider_name": "{{Provider}}",
                  "change": {
                    "actions": ["create"],
                    "before": null,
                    "after": {
                      "name": "rcg",
                      "priority": 500,
                      "firewall_policy_id": "x",
                      "nat_rule_collection": [
                        {
                          "name": "N",
                          "priority": 100,
                          "action": "Dnat",
                          "rule": [
                            {
                              "name": "nat-unknown",
                              "protocols": ["TCP"],
                              "source_addresses": ["10.1.0.0/16"],
                              "destination_address": null,
                              "destination_ports": ["443"],
                              "translated_address": null,
                              "translated_port": "8443"
                            }
                          ]
                        }
                      ],
                      "network_rule_collection": [
                        {
                          "name": "C",
                          "priority": 200,
                          "action": "Allow",
                          "rule": [
                            {
                              "name": "net-unknown",
                              "protocols": ["TCP"],
                              "source_addresses": null,
                              "source_ip_groups": [],
                              "destination_addresses": ["10.0.0.4", null],
                              "destination_ip_groups": [],
                              "destination_fqdns": [],
                              "destination_ports": ["443"]
                            }
                          ]
                        }
                      ],
                      "application_rule_collection": [
                        {
                          "name": "A",
                          "priority": 300,
                          "action": "Allow",
                          "rule": [
                            {
                              "name": "app-unknown",
                              "protocols": [{"type": "Https", "port": 443}],
                              "source_addresses": ["*"],
                              "destination_urls": null,
                              "destination_fqdn_tags": null,
                              "web_categories": null
                            }
                          ]
                        }
                      ]
                    },
                    "after_unknown": {
                      "nat_rule_collection": [
                        {
                          "rule": [
                            { "destination_address": true, "translated_address": true }
                          ]
                        }
                      ],
                      "network_rule_collection": [
                        {
                          "rule": [
                            { "source_addresses": true, "destination_addresses": [false, true] }
                          ]
                        }
                      ],
                      "application_rule_collection": [
                        {
                          "rule": [
                            { "destination_urls": true, "destination_fqdn_tags": true, "web_categories": true }
                          ]
                        }
                      ]
                    },
                    "before_sensitive": {},
                    "after_sensitive": {}
                  }
                }
              ],
              "configuration": {
                "root_module": {
                  "resources": [
                    {
                      "address": "{{Type}}.g",
                      "mode": "managed",
                      "type": "{{Type}}",
                      "name": "g",
                      "expressions": {
                        "nat_rule_collection": [
                          {
                            "name": { "constant_value": "N" },
                            "rule": [
                              {
                                "name": { "constant_value": "nat-unknown" },
                                "translated_address": { "references": ["azurerm_linux_virtual_machine.jump.private_ip_address", "azurerm_linux_virtual_machine.jump"] }
                              }
                            ]
                          }
                        ],
                        "network_rule_collection": [
                          {
                            "name": { "constant_value": "C" },
                            "rule": [
                              {
                                "name": { "constant_value": "net-unknown" },
                                "destination_addresses": { "references": ["azurerm_public_ip.fw.ip_address", "azurerm_public_ip.fw"] }
                              }
                            ]
                          }
                        ],
                        "application_rule_collection": [
                          {
                            "name": { "constant_value": "A" },
                            "rule": [
                              {
                                "name": { "constant_value": "app-unknown" },
                                "destination_urls": { "references": ["azurerm_storage_account.logs.primary_blob_endpoint", "azurerm_storage_account.logs"] }
                              }
                            ]
                          }
                        ]
                      }
                    }
                  ]
                }
              }
            }
            """;

        var markdown = RenderWithCliDefaults(planJson, "--render-target", "github").Markdown;

        var natRow = Line(markdown, "| `🆔 nat-unknown`");
        natRow.Should().Contain("| `(known after apply)`<br>`🔌 443` | `(known after apply: azurerm_linux_virtual_machine.jump)`<br>`🔌 8443` |");
        natRow.Should().NotContain("🌐 (known after apply");

        var netRow = Line(markdown, "| `🆔 net-unknown`");
        netRow.Should().Contain("| `(known after apply)` | `🌐 10.0.0.4`<br>`(known after apply: azurerm_public_ip.fw)` |");
        netRow.Should().NotContain("🌐 (known after apply");

        var appRow = Line(markdown, "| `🆔 app-unknown`");
        appRow.Should().Contain("| `(known after apply: azurerm_storage_account.logs)`<br>`(known after apply)`<br>`(known after apply)` |");
        appRow.Should().NotContain("📄 (known after apply").And.NotContain("🏷️ (known after apply").And.NotContain("📚 (known after apply");
    }

    [Test]
    public void Render_UnknownCollectionPriorityAndAction_ShowsKnownAfterApplyInHeading()
    {
        var before = Group(Coll("C", 170, NetRule("a"), "Allow"));
        var after = """{"name":"rcg","priority":500,"firewall_policy_id":"x","nat_rule_collection":[],"network_rule_collection":[{"name":"C","priority":null,"action":null,"rule":[{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["443"],"description":null}]}],"application_rule_collection":[]}""";
        var afterUnknown = """{"network_rule_collection":[{"priority":true,"action":true}]}""";

        var updateMarkdown = Render(["update"], before, after, afterUnknown);
        updateMarkdown.Should().Contain("#### 🔄 Network rule collection `C` — priority `170` → `(known after apply)`, `✅ Allow` → `(known after apply)`");

        var createMarkdown = Render(["create"], null, after, afterUnknown);
        createMarkdown.Should().Contain("#### Network rule collection `C` — priority `(known after apply)`, `(known after apply)`");
    }

    [Test]
    public void Render_ScalarAttributeDescendantSensitivity_MasksWithoutPrefix()
    {
        var rule = """{"name":"web","protocols":["TCP"],"source_addresses":["10.1.0.0/16"],"destination_address":"20.1.2.3","destination_ports":["443"],"translated_address":"10.0.1.4","translated_port":"8443"}""";
        var sensitive = """{"nat_rule_collection":[{"rule":[{"translated_address":{"nested":true}}]}]}""";

        var markdown = Render(["create"], null, Group(nat: Coll("N", 100, rule, "Dnat")), null, sensitive);
        var row = Line(markdown, "| `🆔 web`");
        row.Should().Contain("| `(sensitive)`<br>`🔌 8443` |");
        row.Should().NotContain("10.0.1.4").And.NotContain("🌐 (sensitive)");
    }

    /// <summary>
    /// Verifies that uncolumned rule attributes such as <c>http_headers</c> are also surfaced on added,
    /// removed, created, and deleted rules rather than only on changed rules.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_AddedAndRemovedRulesWithHttpHeaders_SurfacesUncolumnedAttributes()
    {
        static string AppRule(string name, string headerVal) =>
            $$"""{"name":"{{name}}","protocols":[{"type":"Https","port":443}],"source_addresses":["*"],"destination_fqdns":["a.example.com"],"http_headers":[{"name":"X-Env","value":"{{headerVal}}"}],"description":"d"}""";

        var updateMarkdown = Render(
            ["update"],
            Group(application: Coll("A", 100, AppRule("old-rule", "staging"))),
            Group(application: Coll("A", 100, AppRule("new-rule", "prod"))),
            null,
            null,
            "--render-target",
            "github");

        var addedRow = Line(updateMarkdown, "| ➕ |");
        addedRow.Should().Contain("http_headers");
        addedRow.Should().Contain("prod");

        var removedRow = Line(updateMarkdown, "| ❌ |");
        removedRow.Should().Contain("http_headers");
        removedRow.Should().Contain("staging");

        var createMarkdown = Render(
            ["create"],
            null,
            Group(application: Coll("A", 100, AppRule("created-rule", "dev"))),
            null,
            null,
            "--render-target",
            "github");
        var createRow = Line(createMarkdown, "| `🆔 created-rule`");
        createRow.Should().Contain("http_headers");
        createRow.Should().Contain("dev");
    }
}
