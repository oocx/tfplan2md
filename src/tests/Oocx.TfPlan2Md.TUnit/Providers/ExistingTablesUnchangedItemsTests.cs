using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.Providers;

/// <summary>
/// Tests that resource-specific item tables hide unchanged items on update and replace unless
/// <c>--show-unchanged-values</c> is set, and omit tables left empty (U1, U2).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 12).
/// </summary>
public class ExistingTablesUnchangedItemsTests
{
    private const string Azurerm = "registry.terraform.io/hashicorp/azurerm";
    private const string AzureDevOps = "registry.terraform.io/microsoft/azuredevops";

    private static string Render(string type, string provider, string before, string after, params string[] args)
        => RenderWithCliDefaults(PlanJson([Res(["update"], before, after, address: $"{type}.x", type: type, provider: provider)]), args).Markdown;

    private static string RenderReplace(string type, string provider, string before, string after, params string[] args)
        => RenderWithCliDefaults(PlanJson([Res(["delete", "create"], before, after, address: $"{type}.x", type: type, provider: provider)]), args).Markdown;

    private static string NetRule(string name, string port)
        => $$"""{"name":"{{name}}","protocols":["TCP"],"source_addresses":["10.0.0.0/24"],"destination_addresses":["10.1.0.0/24"],"destination_ports":["{{port}}"],"description":"d"}""";

    private static string NetCollection(params string[] rules)
        => $$"""{"name":"net","priority":100,"action":"Allow","rule":[{{string.Join(',', rules)}}]}""";

    private static string AppRule(string name, string fqdn)
        => $$"""{"name":"{{name}}","protocol":[{"type":"Https","port":443}],"source_addresses":["10.0.0.0/24"],"target_fqdns":["{{fqdn}}"],"fqdn_tags":[],"source_ip_groups":[],"description":"d"}""";

    private static string AppCollection(params string[] rules)
        => $$"""{"name":"app","priority":200,"action":"Allow","rule":[{{string.Join(',', rules)}}]}""";

    private static string Variables(params (string Name, string Value)[] variables)
        => "{\"name\":\"vg\",\"variable\":[" + string.Join(',', variables.Select(v => $$"""{"name":"{{v.Name}}","value":"{{v.Value}}","is_secret":false,"allow_override":true}""")) + "]}";

    [Test]
    public void Render_ClassicNetworkRuleUpdate_UnchangedRulesHiddenByDefault()
    {
        var markdown = Render("azurerm_firewall_network_rule_collection", Azurerm, NetCollection(NetRule("keep", "80")), NetCollection(NetRule("keep", "80"), NetRule("added", "443")));

        markdown.Should().Contain("#### Rule Changes").And.Contain("added").And.NotContain("keep").And.NotContain("⏺️");
    }

    [Test]
    public void Render_ClassicNetworkRuleUpdate_ShownWithShowUnchangedValues()
        => Render("azurerm_firewall_network_rule_collection", Azurerm, NetCollection(NetRule("keep", "80")), NetCollection(NetRule("keep", "80"), NetRule("added", "443")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_ClassicNetworkRuleUpdateAllUnchanged_RuleTableAndHeadingOmitted()
    {
        var before = NetCollection(NetRule("keep", "80"));
        var after = before.Replace("\"priority\":100", "\"priority\":110", StringComparison.Ordinal);

        var markdown = Render("azurerm_firewall_network_rule_collection", Azurerm, before, after);

        markdown.Should().NotContain("Rule Changes").And.NotContain("| Change |");
        markdown.Should().Contain("| priority | `100` | `110` |");
    }

    [Test]
    public void Render_ClassicApplicationRuleUpdate_UnchangedRulesHiddenByDefault()
        => Render("azurerm_firewall_application_rule_collection", Azurerm, AppCollection(AppRule("keep", "a.example.com")), AppCollection(AppRule("keep", "a.example.com"), AppRule("added", "b.example.com")))
            .Should().Contain("added").And.NotContain("keep").And.NotContain("⏺️");

    [Test]
    public void Render_ClassicApplicationRuleUpdate_ShownWithShowUnchangedValues()
        => Render("azurerm_firewall_application_rule_collection", Azurerm, AppCollection(AppRule("keep", "a.example.com")), AppCollection(AppRule("keep", "a.example.com"), AppRule("added", "b.example.com")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_ClassicApplicationRuleUpdateAllUnchanged_RuleTableAndHeadingOmitted()
    {
        var before = AppCollection(AppRule("keep", "a.example.com"));
        var after = before.Replace("\"priority\":200", "\"priority\":210", StringComparison.Ordinal);

        Render("azurerm_firewall_application_rule_collection", Azurerm, before, after).Should().NotContain("Rule Changes").And.NotContain("| Change |");
    }

    [Test]
    public void Render_VariableGroupUpdate_UnchangedVariablesHiddenByDefault()
        => Render("azuredevops_variable_group", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")))
            .Should().Contain("change").And.NotContain("keep").And.NotContain("⏺️");

    [Test]
    public void Render_VariableGroupUpdate_ShownWithShowUnchangedValues()
        => Render("azuredevops_variable_group", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_VariableGroupUpdateAllUnchanged_DoesNotFallBackToCreateTable()
    {
        var before = Variables(("keep", "1"));
        var after = before.Replace("\"name\":\"vg\"", "\"name\":\"vg2\"", StringComparison.Ordinal);

        var markdown = Render("azuredevops_variable_group", AzureDevOps, before, after);

        markdown.Should().NotContain("#### Variables").And.NotContain("keep");
    }

    [Test]
    public void Render_BuildDefinitionUpdate_UnchangedVariablesHiddenByDefault()
        => Render("azuredevops_build_definition", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")))
            .Should().Contain("change").And.NotContain("keep").And.NotContain("⏺️");

    [Test]
    public void Render_BuildDefinitionUpdate_ShownWithShowUnchangedValues()
        => Render("azuredevops_build_definition", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_BuildDefinitionUpdateAllUnchanged_VariablesTableAndHeadingOmitted()
    {
        var before = Variables(("keep", "1"));
        var after = before.Replace("\"name\":\"vg\"", "\"name\":\"vg2\"", StringComparison.Ordinal);

        Render("azuredevops_build_definition", AzureDevOps, before, after).Should().NotContain("#### Variables").And.NotContain("keep");
    }

    [Test]
    public void BuildInlineRows_UnchangedInlineChild_HiddenByDefault()
    {
        var markdown = Render("azurerm_network_security_group", Azurerm, Nsg(Rule("keep", 100), Rule("chg", 110)), Nsg(Rule("keep", 100), Rule("chg", 111)));

        markdown.Should().Contain("chg").And.NotContain("keep").And.NotContain("⏺️");
    }

    [Test]
    public void BuildInlineRows_UnchangedInlineChild_ShownWithShowUnchangedValues()
        => Render("azurerm_network_security_group", Azurerm, Nsg(Rule("keep", 100), Rule("chg", 110)), Nsg(Rule("keep", 100), Rule("chg", 111)), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void BuildInlineRows_AllInlineChildrenUnchanged_GroupNotAdded()
    {
        var before = Nsg(Rule("keep", 100));
        var after = before.Replace("\"name\":\"nsg\"", "\"name\":\"nsg2\"", StringComparison.Ordinal);

        var markdown = Render("azurerm_network_security_group", Azurerm, before, after);

        markdown.Should().NotContain("Security Rules").And.NotContain("keep").And.NotContain("security_rule");
    }

    [Test]
    public void RemoveInlineAttributeChanges_InlineNamedList_PrunesNamedElements()
    {
        var (model, markdown) = RenderWithCliDefaults(PlanJson([Res(
            ["update"],
            Nsg(Rule("keep", 100), Rule("chg", 110)),
            Nsg(Rule("keep", 100), Rule("chg", 111), Rule("new", 120)),
            address: "azurerm_network_security_group.x",
            type: "azurerm_network_security_group",
            provider: Azurerm)]));

        model.Changes.Single().NamedElements.Should().NotContain(element => element.ListPath == "security_rule");
        markdown.Should().NotContain("**security_rule**");
    }

    [Test]
    public void Render_ClassicNetworkRuleReplace_UnchangedRulesHiddenByDefault()
    {
        var markdown = RenderReplace("azurerm_firewall_network_rule_collection", Azurerm, NetCollection(NetRule("keep", "80")), NetCollection(NetRule("keep", "80"), NetRule("added", "443")));

        markdown.Should().Contain("#### Rule Changes").And.Contain("added").And.NotContain("keep").And.NotContain("⏺️");
    }

    [Test]
    public void Render_ClassicNetworkRuleReplace_ShownWithShowUnchangedValues()
        => RenderReplace("azurerm_firewall_network_rule_collection", Azurerm, NetCollection(NetRule("keep", "80")), NetCollection(NetRule("keep", "80"), NetRule("added", "443")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_ClassicApplicationRuleReplace_UnchangedRulesHiddenByDefault()
        => RenderReplace("azurerm_firewall_application_rule_collection", Azurerm, AppCollection(AppRule("keep", "a.example.com")), AppCollection(AppRule("keep", "a.example.com"), AppRule("added", "b.example.com")))
            .Should().Contain("added").And.NotContain("keep").And.NotContain("⏺️");

    [Test]
    public void Render_ClassicApplicationRuleReplace_ShownWithShowUnchangedValues()
        => RenderReplace("azurerm_firewall_application_rule_collection", Azurerm, AppCollection(AppRule("keep", "a.example.com")), AppCollection(AppRule("keep", "a.example.com"), AppRule("added", "b.example.com")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_NsgReplace_UnchangedRulesHiddenByDefault()
    {
        var markdown = RenderReplace("azurerm_network_security_group", Azurerm, Nsg(Rule("keep", 100), Rule("chg", 110)), Nsg(Rule("keep", 100), Rule("chg", 111)));

        markdown.Should().Contain("chg").And.NotContain("keep").And.NotContain("⏺️");
    }

    [Test]
    public void Render_NsgReplace_ShownWithShowUnchangedValues()
        => RenderReplace("azurerm_network_security_group", Azurerm, Nsg(Rule("keep", 100), Rule("chg", 110)), Nsg(Rule("keep", 100), Rule("chg", 111)), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_VariableGroupReplace_UnchangedVariablesHiddenByDefault()
        => RenderReplace("azuredevops_variable_group", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")))
            .Should().Contain("change").And.NotContain("keep").And.NotContain("⏺️");

    [Test]
    public void Render_VariableGroupReplace_ShownWithShowUnchangedValues()
        => RenderReplace("azuredevops_variable_group", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_BuildDefinitionReplace_UnchangedVariablesHiddenByDefault()
        => RenderReplace("azuredevops_build_definition", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")))
            .Should().Contain("change").And.NotContain("keep").And.NotContain("⏺️");

    [Test]
    public void Render_BuildDefinitionReplace_ShownWithShowUnchangedValues()
        => RenderReplace("azuredevops_build_definition", AzureDevOps, Variables(("keep", "1"), ("change", "a")), Variables(("keep", "1"), ("change", "b")), "--show-unchanged-values")
            .Should().Contain("| ⏺️ |").And.Contain("keep");

    [Test]
    public void Render_VNetInlineSubnetsUpdate_UnchangedSubnetsHiddenByDefault()
    {
        var before = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"), Subnet("added", "10.0.2.0/24"));
        var after = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"), Subnet("added", "10.0.2.0/24"), Subnet("extra", "10.0.3.0/24"));

        var markdown = Render("azurerm_virtual_network", Azurerm, before, after);

        markdown.Should().Contain("#### Subnets").And.Contain("extra").And.NotContain("keep").And.NotContain("⏺️");
    }

    [Test]
    public void Render_VNetInlineSubnetsUpdate_ShownWithShowUnchangedValues()
    {
        var before = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"));
        var after = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"), Subnet("extra", "10.0.3.0/24"));

        Render("azurerm_virtual_network", Azurerm, before, after, "--show-unchanged-values")
            .Should().Contain("#### Subnets").And.Contain("| ⏺️ |").And.Contain("keep");
    }

    [Test]
    public void Render_VNetInlineSubnetsUpdateAllUnchanged_HeadingOmittedAndExcludedFromGenericTable()
    {
        var before = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"));
        var after = VNet(["10.0.0.0/16", "10.1.0.0/16"], Subnet("keep", "10.0.1.0/24"));

        var (model, markdown) = RenderWithCliDefaults(PlanJson([Res(
            ["update"],
            before,
            after,
            address: "azurerm_virtual_network.vnet",
            type: "azurerm_virtual_network",
            provider: Azurerm)]));

        markdown.Should().NotContain("#### Subnets").And.NotContain("keep").And.NotContain("**subnet**").And.NotContain("subnet[");
        markdown.Should().Contain("address_space");
        model.Changes.Single().ChildResourceGroups.Should().BeEmpty();
        model.Changes.Single().NamedElements.Should().NotContain(element => element.ListPath == "subnet");
    }

    [Test]
    public void Render_VNetInlineSubnetsAllUnchangedWithSeparateSubnet_MixedSourcesWarningKept()
    {
        var vnetBefore = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"));
        var vnetAfter = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"));
        var subnetAfter = """{"name":"separate","virtual_network_name":"vnet","address_prefixes":["10.0.9.0/24"],"security_group":null,"delegation":[]}""";

        var (_, markdown) = RenderWithCliDefaults(PlanJson([
            Res(["update"], vnetBefore, vnetAfter, address: "azurerm_virtual_network.vnet", type: "azurerm_virtual_network", provider: Azurerm),
            Res(["create"], null, subnetAfter, address: "azurerm_subnet.separate", type: "azurerm_subnet", provider: Azurerm)
        ]));

        markdown.Should().Contain("#### Subnets").And.Contain("separate").And.NotContain("keep");
        markdown.Should().Contain("managed both inline and as separate resources");
    }

    [Test]
    public void Render_VNetInlineSubnetsReplace_UnchangedSubnetsHiddenByDefaultAndShownWithFlag()
    {
        var before = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"));
        var after = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"), Subnet("extra", "10.0.3.0/24"));

        var defaultMarkdown = RenderReplace("azurerm_virtual_network", Azurerm, before, after);
        defaultMarkdown.Should().Contain("#### Subnets").And.Contain("extra").And.NotContain("keep").And.NotContain("⏺️");

        var withFlag = RenderReplace("azurerm_virtual_network", Azurerm, before, after, "--show-unchanged-values");
        withFlag.Should().Contain("#### Subnets").And.Contain("| ⏺️ |").And.Contain("keep");
    }

    [Test]
    public void Render_VNetInlineSubnetsReplaceAllUnchanged_HeadingOmittedAndExcludedFromGenericTable()
    {
        var before = VNet(["10.0.0.0/16"], Subnet("keep", "10.0.1.0/24"));
        var after = VNet(["10.0.0.0/16", "10.1.0.0/16"], Subnet("keep", "10.0.1.0/24"));

        var markdown = RenderReplace("azurerm_virtual_network", Azurerm, before, after);

        markdown.Should().NotContain("#### Subnets").And.NotContain("keep").And.NotContain("**subnet**").And.NotContain("subnet[");
        markdown.Should().Contain("address_space");
    }

    private static string Rule(string name, int priority)
        => $$"""{"name":"{{name}}","priority":{{priority}},"direction":"Inbound","access":"Allow","protocol":"Tcp","source_address_prefix":"*","source_port_range":"*","destination_address_prefix":"*","destination_port_range":"443","description":"d"}""";

    private static string Nsg(params string[] rules)
        => $$"""{"name":"nsg","location":"westeurope","resource_group_name":"rg","security_rule":[{{string.Join(',', rules)}}]}""";

    private static string Subnet(string name, string prefix)
        => $$"""{"name":"{{name}}","address_prefixes":["{{prefix}}"],"security_group":null,"delegation":[]}""";

    private static string VNet(string[] addressSpace, params string[] subnets)
        => $$"""{"name":"vnet","location":"westeurope","resource_group_name":"rg","address_space":[{{string.Join(',', addressSpace.Select(a => $"\"{a}\""))}}],"subnet":[{{string.Join(',', subnets)}}]}""";
}
