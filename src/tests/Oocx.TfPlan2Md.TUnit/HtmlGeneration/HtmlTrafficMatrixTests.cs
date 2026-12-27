using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the traffic matrix of network security groups with single examples. <see cref="HtmlTrafficMatrixPacketTests"/>
/// compares random rules with single packets.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </summary>
public class HtmlTrafficMatrixTests
{
    private const string Subscription = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/";
    private const string Group = "azurerm_network_security_group.app";

    [Test]
    public void ChangedRules_ShowBothResults_AndTheDecidingRule()
    {
        var html = InsightPlans.Render(
        [
            Nsg("app", "update", [Rule("https", 100, "443", "Internet"), Rule("ssh", 110, "22", "203.0.113.0/24")], [Rule("https", 100, "443", "Internet"), Rule("ssh", 110, "22", "*")]),
        ]);
        var text = InsightPlans.Text(InsightPlans.ViewMarkup(html, Group));

        text.Should().Contain("Inbound traffic").And.NotContain("Outbound traffic")
            .And.Contain("🚫 Blocked → ✅ Allowed").And.Contain("now rule 110").And.Contain("rule 65000")
            .And.Contain("Internet\nall other addresses").And.Contain("203.0.113.0/24").And.Contain("VirtualNetwork").And.Contain("AzureLoadBalancer")
            .And.Contain("Routes, other security groups and rules outside this plan can change the result.");
        InsightPlans.Notes(html).Should().Equal("⚠️ This plan opens port 22 (SSH) to the Internet. Allowed by rule 110 ssh.");
        InsightPlans.SectionText(html, "verdict").Should().Contain("🔎 1 review note: azurerm_network_security_group.app");
    }

    /// <summary>
    /// The port is in a list, in a range or part of <c>*</c>, and the source has one of the forms that mean the Internet.
    /// </summary>
    /// <param name="ports">The ports.</param>
    /// <param name="source">The source.</param>
    /// <param name="expected">The ports in the note.</param>
    /// <param name="target">What the note calls the source.</param>
    [Test]
    [Arguments("22", "*", "port 22 (SSH)", "the Internet")]
    [Arguments("3389", "0.0.0.0/0", "port 3389 (RDP)", "the Internet")]
    [Arguments("5985,5986", "Internet", "ports 5985 (WinRM), 5986 (WinRM)", "the Internet")]
    [Arguments("20-30", "internet", "port 22 (SSH)", "the Internet")]
    [Arguments("80,3000-4000", "Any", "port 3389 (RDP)", "the Internet")]
    [Arguments("*", "*", "ports 22 (SSH), 3389 (RDP), 5985 (WinRM), 5986 (WinRM)", "the Internet")]
    [Arguments("22", "203.0.113.0/24", "port 22 (SSH)", "public addresses: 203.0.113.0/24")]
    [Arguments("22", "198.51.100.7,10.0.0.0/8", "port 22 (SSH)", "public addresses: 198.51.100.7")]
    public void ManagementPort_ToTheInternet_IsNoted(string ports, string source, string expected, string target)
        => InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], [Rule("mgmt", 100, ports, source)])]))
            .Should().Equal($"⚠️ This plan opens {expected} to {target}. Allowed by rule 100 mgmt.");

    [Test]
    [Arguments("23", "*")]
    [Arguments("23-3388", "*")]
    [Arguments("22", "10.0.0.0/8")]
    [Arguments("22", "192.168.1.7")]
    [Arguments("22", "VirtualNetwork")]
    [Arguments("22", "AzureLoadBalancer")]
    [Arguments("22", "100.64.0.0/10")]
    [Arguments("22", "Storage")]
    [Arguments("22", "fd00::/8")]
    public void OtherPortsAndSources_AreNotNoted(string ports, string source)
        => InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], [Rule("mgmt", 100, ports, source)])])).Should().BeEmpty();

    /// <summary>
    /// Equal neighbours are one cell, and equal explanations are in the report once, also if two groups need them.
    /// </summary>
    [Test]
    public void EqualResults_ShareACellAndAnExplanation()
    {
        var html = InsightPlans.Render([.. Enumerable.Range(0, 2).Select(index => Nsg(index == 0 ? "app" : "web", "update", [], [Rule("a", 100, "81", "10.0.0.0/8"), Rule("b", 110, "82", "10.0.0.0/8")]))]);
        var row = InsightPlans.ViewMarkup(html, Group).Split("<tr>").Single(part => part.StartsWith("<th scope=\"row\">Internet", StringComparison.Ordinal));

        row.Split("<td").Should().HaveCount(2);
        row.Should().Contain("<td colspan=\"2\"><button");
        html.Split("<p>Rule 100 ").Should().HaveCount(2, because: "both groups open the same popover");
        html.IndexOf("id=\"tm-", StringComparison.Ordinal).Should().BeGreaterThan(html.IndexOf("</main>", StringComparison.Ordinal), because: "a popover inside a closed card cannot open");
    }

    [Test]
    public void PortThatIsBlockedOrWasOpen_IsNotNoted()
    {
        var deny = Rule("deny", 90, "0-65535", "*", access: "Deny", protocol: "*");
        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [deny], [deny.DeepClone().AsObject(), Rule("ssh", 100, "22", "*", protocol: "*")])]))
            .Should().NotContain(note => note.Contains("opens", StringComparison.Ordinal), because: "an earlier rule blocks the port");
        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [Rule("all", 200, "*", "Internet")], [Rule("ssh", 100, "22", "*")])]))
            .Should().BeEmpty(because: "the port was open before");
        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "delete", [Rule("ssh", 100, "22", "*")], null)])).Should().BeEmpty();
        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], [Rule("ssh", 100, "22", "*", direction: "Outbound")])])).Should().BeEmpty();
        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], [Rule("ah", 100, "22", "*", protocol: "Ah")])])).Should().BeEmpty();
    }

    [Test]
    public void IneffectiveRule_IsNoted_AlsoWhenSeveralRulesCoverIt()
    {
        var one = InsightPlans.Render([Nsg("app", "update", [Rule("deny", 100, "*", "*", access: "Deny", protocol: "*")], [Rule("deny", 100, "*", "*", access: "Deny", protocol: "*"), Rule("web", 200, "443", "10.0.0.0/8")])]);
        InsightPlans.Notes(one).Should().Equal("⚠️ Rule 200 web (inbound) never takes effect, because an earlier rule covers all its traffic: rule 100 deny.");

        var two = InsightPlans.Render([Nsg("app", "update", [], [Rule("low", 100, "1-1000", "10.0.0.0/8"), Rule("high", 110, "1001-2000", "10.0.0.0/8"), Rule("web", 200, "443-1500", "10.1.0.0/16")])]);
        InsightPlans.Notes(two).Should().Equal("⚠️ Rule 200 web (inbound) never takes effect, because earlier rules together cover all its traffic: rule 100 low, rule 110 high.");
    }

    /// <summary>
    /// The earlier rule leaves out a part of the traffic, or the plan does not show whether it does.
    /// </summary>
    /// <param name="ports">The ports of the earlier rule.</param>
    /// <param name="source">Its source.</param>
    /// <param name="protocol">Its protocol.</param>
    /// <param name="target">Its destination.</param>
    /// <param name="direction">Its direction.</param>
    [Test]
    [Arguments("443", "10.0.0.0/9", "Tcp", "*", "Inbound")]
    [Arguments("440-442", "10.0.0.0/8", "Tcp", "*", "Inbound")]
    [Arguments("443", "10.0.0.0/8", "Udp", "*", "Inbound")]
    [Arguments("443", "10.0.0.0/8", "Tcp", "10.0.0.4", "Inbound")]
    [Arguments("443", "10.0.0.0/8", "Tcp", "*", "Outbound")]
    [Arguments("443", "VirtualNetwork", "Tcp", "*", "Inbound")]
    [Arguments("444-65535", "10.0.0.0/8", "Tcp", "*", "Inbound")]
    public void RuleWithRemainingTraffic_IsNotNoted(string ports, string source, string protocol, string target, string direction)
        => InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], [Rule("first", 100, ports, source, protocol: protocol, destination: target, direction: direction), Rule("web", 200, "443", "10.0.0.0/8")])]))
            .Should().BeEmpty();

    [Test]
    public void AllPortsButTheFirst_AreNotAllPorts()
    {
        JsonObject[] rules = [Rule("most", 100, "2-65535", "*"), Rule("all", 200, "*", "*")];
        JsonObject[] whole = [Rule("most", 100, "1-65535", "*"), Rule("all", 200, "*", "*")];

        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], rules)])).Should().NotContain(note => note.Contains("never takes effect", StringComparison.Ordinal));
        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], whole)])).Should().Contain(note => note.Contains("never takes effect", StringComparison.Ordinal));
    }

    /// <summary>
    /// The first rule covers the IPv6 addresses of both application security groups. Only one of them is in the second
    /// rule, whose traffic from an IPv4 address reaches it.
    /// </summary>
    [Test]
    public void RuleForAGroup_ThatIsCoveredOnlyForIpv6_IsNotNoted()
    {
        string Id(string name) => $"{Subscription}rg/providers/Microsoft.Network/applicationSecurityGroups/{name}";
        var other = Rule("other", 90, "443", "*", protocol: "Udp", destination: string.Empty);
        other["destination_application_security_group_ids"] = new JsonArray(Id("asg-a"));
        var web = Rule("web", 110, "443", "2600::/16,203.0.113.0/24", destination: "2001:db8:1::/48");
        web["destination_application_security_group_ids"] = new JsonArray(Id("asg-b"));

        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], [other, Rule("first", 100, "443", "2600::/16"), web])])).Should().BeEmpty();
    }

    [Test]
    public void RangeWithPublicAndPrivateAddresses_IsNotCertainlyTheInternet()
    {
        var html = InsightPlans.Render([Nsg("app", "update", [], [Rule("web", 100, "443", "Internet"), Rule("deny", 110, "443", "8.0.0.0/5", access: "Deny")])]);

        var text = InsightPlans.Text(InsightPlans.ViewMarkup(html, Group));
        var row = text[text.IndexOf("8.0.0.0/5", StringComparison.Ordinal)..text.IndexOf("AzureLoadBalancer", StringComparison.Ordinal)];
        row.Should().Contain("❔ Not certain").And.NotContain("✅ Allowed", because: "10.0.0.0/8 is a part of the range and private");
    }

    [Test]
    public void PortThatMayHaveBeenOpen_IsNotedWithoutTheClaimThatThePlanOpensIt()
    {
        var odd = Rule("odd", 90, "not a port", "*", access: "Deny");
        var ssh = Rule("ssh", 100, "22", "*");

        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [odd, ssh], [ssh.DeepClone().AsObject()])]))
            .Should().Equal("⚠️ After this plan, it is possible to reach port 22 (SSH) from the Internet. Whether that was so before is not certain. Allowed by rule 100 ssh.");
        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [], [odd.DeepClone().AsObject(), ssh.DeepClone().AsObject()])]))
            .Should().BeEmpty(because: "the earlier rule may block the port");
    }

    [Test]
    public void RulesInsideANewGroup_MatterOnlyIfTheConfigurationHasThem()
    {
        string Text(params (string Address, string Attribute, string Reference)[] references) => InsightPlans.Text(InsightPlans.ViewMarkup(
            InsightPlans.RenderWithReferences([Nsg("app", "create", null, [], unknown: """{"security_rule":true}"""), Separate("web", "create", "app", null, Rule("web", 100, "443", "*"))], references), Group));

        Text((Group, "name", "var.name")).Should().Contain("✅ Allowed").And.NotContain("Not certain", because: "Terraform calls the attribute unknown also without such a rule");
        Text((Group, "security_rule", "var.rules")).Should().Contain("❔ Not certain").And.NotContain("🚫 Blocked");
    }

    [Test]
    public void UnchangedIneffectiveRule_IsNotNoted()
    {
        JsonObject[] rules = [Rule("deny", 100, "*", "*", access: "Deny", protocol: "*"), Rule("web", 200, "443", "*")];

        InsightPlans.Notes(InsightPlans.Render([Nsg("app", "update", [.. rules, Rule("x", 300, "1", "*")], rules)])).Should().BeEmpty(because: "the plan did not make the rule ineffective by changing it");
    }

    [Test]
    public void SeparateRules_AndInlineRules_AreOneGroup()
    {
        var html = InsightPlans.Render(
        [
            Nsg("app", "no-op", [Rule("https", 100, "443", "Internet")], [Rule("https", 100, "443", "Internet")]),
            Separate("ssh", "create", "app", null, Rule("ssh", 110, "22", "203.0.113.0/24")),
            Separate("deny", "delete", "app", Rule("deny", 120, "*", "*", access: "Deny", protocol: "*"), null),
        ]);

        var text = InsightPlans.Text(InsightPlans.ViewMarkup(html, Group));
        text.Should().Contain("Inbound traffic").And.Contain("443").And.Contain("rule 100").And.Contain("🚫 Blocked → ✅ Allowed").And.Contain("now rule 110");
        html.Split("class=\"traffic-matrix\"").Should().HaveCount(2, because: "the cards of the rules do not repeat the matrix");
        InsightPlans.Notes(html).Should().Equal("⚠️ This plan opens port 22 (SSH) to public addresses: 203.0.113.0/24. Allowed by rule 110 ssh.");
    }

    [Test]
    public void SeparateRule_BelongsToTheGroupOfItsResourceGroup()
    {
        var html = InsightPlans.Render(
        [
            Nsg("app", "update", [Rule("a", 100, "80", "*")], [Rule("a", 100, "81", "*")]),
            Nsg("other", "update", [Rule("a", 100, "82", "*")], [Rule("a", 100, "83", "*")], resourceGroup: "rg-2", name: "nsg-app"),
            Separate("ssh", "create", "app", null, Rule("ssh", 110, "22", "*"), resourceGroup: "RG-2"),
        ]);

        InsightPlans.ViewMarkup(html, Group).Should().Contain("traffic-matrix").And.NotContain("rule 110");
        InsightPlans.ViewMarkup(html, "azurerm_network_security_group.other").Should().Contain("rule 110").And.Contain("opens port 22");
    }

    /// <summary>
    /// The first group is unchanged and has no card, so the rule that leaves it shows both.
    /// </summary>
    [Test]
    public void RuleThatMovesToAnotherGroup_ShowsTheOldGroupToo()
    {
        var before = Rule("ssh", 110, "22", "*");
        before["network_security_group_name"] = "nsg-app";
        before["resource_group_name"] = "rg";
        var after = before.DeepClone().AsObject();
        after["network_security_group_name"] = "nsg-other";
        var html = InsightPlans.Render(
        [
            Nsg("app", "no-op", [], []),
            Nsg("other", "no-op", [], []),
            InsightPlans.Change("azurerm_network_security_rule.ssh", "replace", before.ToJsonString(), after.ToJsonString()),
        ]);

        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_network_security_group.other")).Should().Contain("🚫 Blocked → ✅ Allowed");
        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_network_security_rule.ssh")).Should().Contain("✅ Allowed → 🚫 Blocked").And.Contain("Traffic of azurerm_network_security_group.app, which has no card of its own:");
        InsightPlans.Notes(html).Should().Equal("⚠️ This plan opens port 22 (SSH) to the Internet. Allowed by rule 110 ssh.");
    }

    /// <summary>
    /// The plan does not show the resource group of the rule, so the rule may belong to each of the groups.
    /// </summary>
    [Test]
    public void RuleThatMayBelongToSeveralGroups_MakesResultsUncertain()
    {
        var rule = Rule("ssh", 110, "22", "*");
        rule["network_security_group_name"] = "nsg-app";
        var html = InsightPlans.Render(
        [
            Nsg("app", "update", [Rule("a", 100, "80", "*")], [Rule("a", 100, "81", "*")]),
            Nsg("other", "update", [Rule("a", 100, "82", "*")], [Rule("a", 100, "83", "*")], resourceGroup: "rg-2", name: "nsg-app"),
            InsightPlans.Change("azurerm_network_security_rule.ssh", "create", null, rule.ToJsonString(), """{"resource_group_name":true}"""),
        ]);

        foreach (var address in new[] { Group, "azurerm_network_security_group.other" })
        {
            InsightPlans.Text(InsightPlans.ViewMarkup(html, address)).Should().Contain("❔ Not certain").And.Contain("depends on rule 110")
                .And.Contain("azurerm_network_security_rule.ssh may belong to this security group. The plan does not say it, so the results that depend on it are not certain.");
        }

        InsightPlans.Notes(html).Should().BeEmpty();
    }

    /// <summary>
    /// The plan hides the group of a rule that exists before the change. So the rule may have allowed the traffic already.
    /// </summary>
    /// <param name="action">What happens to the rule.</param>
    /// <param name="hasId">Whether the rule has an ID, and the group a sensitive one.</param>
    [Test]
    [Arguments("delete", false)]
    [Arguments("no-op", false)]
    [Arguments("delete", true)]
    public void OldRuleThatMayBelongToTheGroup_MakesTheOldResultsUncertain(string action, bool hasId)
    {
        const string marks = """{"network_security_group_name":true}""";
        var old = Separate("old", "delete", "app", Rule("old", 200, "22", "*"), null)["change"]!["before"]!.AsObject();
        var group = Nsg("app", "update", [], [Rule("ssh", 100, "22", "*")]);
        if (hasId)
        {
            old["id"] = $"{Subscription}rg/providers/Microsoft.Network/networkSecurityGroups/nsg-app/securityRules/old";
            group["change"]!["before_sensitive"] = new JsonObject { ["id"] = true, ["name"] = true };
            group["change"]!["after_sensitive"] = new JsonObject { ["id"] = true, ["name"] = true };
        }

        var html = InsightPlans.Render([group, InsightPlans.Change("azurerm_network_security_rule.old", action, old.ToJsonString(), action == "delete" ? null : old.ToJsonString(), beforeSensitive: marks, afterSensitive: action == "delete" ? "{}" : marks)]);

        InsightPlans.Text(InsightPlans.ViewMarkup(html, Group)).Should().Contain("❔ Not certain → ✅ Allowed").And.NotContain("🚫 Blocked → ✅ Allowed")
            .And.Contain("azurerm_network_security_rule.old may belong to this security group");
        InsightPlans.Notes(html).Should().ContainSingle().Which.Should().Contain("Whether that was so before is not certain.");
    }

    /// <summary>
    /// Only the configuration says to which group the rule belongs, and it is about the state after the change.
    /// </summary>
    [Test]
    public void UnchangedRuleWithAHiddenGroup_IsInTheGroupOfItsReferenceOnBothSides()
    {
        const string marks = """{"network_security_group_name":true}""";
        var rule = Separate("ssh", "delete", "app", Rule("ssh", 200, "22", "*"), null)["change"]!["before"]!.ToJsonString();
        var html = HtmlTestSupport.Render(InsightPlans.Parse(
        [
            Nsg("app", "update", [Rule("web", 100, "80", "*")], [Rule("web", 100, "81", "*")]),
            InsightPlans.Change("azurerm_network_security_rule.ssh", "no-op", rule, rule, beforeSensitive: marks, afterSensitive: marks),
        ],
        [("azurerm_network_security_rule.ssh", "network_security_group_name", Group + ".name")]), mappingPath: null).Html;

        InsightPlans.Text(InsightPlans.ViewMarkup(html, Group)).Should().Contain("rule 200").And.NotContain("Not certain").And.NotContain("may belong");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    public void RuleOfAnotherExistingGroup_DoesNotBelongToANewOne()
    {
        var old = Separate("old", "delete", "app", Rule("old", 200, "22", "*"), null)["change"]!["before"]!.AsObject();
        old["id"] = $"{Subscription}rg/providers/Microsoft.Network/networkSecurityGroups/nsg-old/securityRules/old";
        var group = InsightPlans.Change(Group, "create", null, Nsg("app", "create", null, [Rule("web", 100, "443", "*")])["change"]!["after"]!.ToJsonString(), """{"id":true,"name":true}""");
        group["change"]!["after"]!.AsObject().Remove("name");
        group["change"]!["after"]!.AsObject().Remove("id");

        var html = InsightPlans.Render([group, InsightPlans.Change("azurerm_network_security_rule.old", "no-op", old.ToJsonString(), old.ToJsonString())]);

        InsightPlans.Text(InsightPlans.ViewMarkup(html, Group)).Should().Contain("✅ Allowed").And.NotContain("may belong");
    }

    /// <summary>
    /// The addresses of a part of a service tag are not in the row of the whole tag.
    /// </summary>
    [Test]
    public void ServiceTagInsideAnother_HasARowOfItsOwn()
    {
        var html = InsightPlans.Render([Nsg("app", "update", [], [Rule("west", 100, "443", "Storage.WestUS", access: "Deny"), Rule("storage", 110, "443", "Storage")])]);

        var text = InsightPlans.Text(InsightPlans.ViewMarkup(html, Group));
        text.Should().MatchRegex(@"Storage\s+all other addresses \| 🚫 Blocked → ✅ Allowed\s+now rule 110").And.MatchRegex(@"Storage\.WestUS\s+service tag \| 🚫 Blocked\s+rule 100");
    }

    [Test]
    public void NewDestroyedAndReplacedGroups_HaveTheResultsOfTheirSides()
    {
        var html = InsightPlans.Render(
        [
            Nsg("new", "create", null, [Rule("web", 100, "443", "*")]),
            Nsg("old", "delete", [Rule("web", 100, "443", "*")], null),
            Nsg("app", "replace", [Rule("web", 100, "443", "*")], [Rule("web", 100, "443", "Internet", access: "Deny")]),
        ]);

        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_network_security_group.new")).Should().Contain("✅ Allowed").And.NotContain("→");
        InsightPlans.Text(InsightPlans.ViewMarkup(html, "azurerm_network_security_group.old")).Should().Contain(", before the security group is destroyed").And.NotContain("→");
        InsightPlans.Text(InsightPlans.ViewMarkup(html, Group)).Should().Contain("✅ Allowed → 🚫 Blocked").And.Contain("now rule 100");
    }

    [Test]
    public void UnchangedRules_HaveNoMatrix()
    {
        var html = InsightPlans.Render([Nsg("app", "update", [Rule("web", 100, "443", "*")], [Rule("web", 100, "443", "*")], tags: true), Nsg("empty", "create", null, [])]);

        html.Should().Contain($"data-address=\"{Group}\"").And.NotContain("class=\"traffic-matrix\"");
    }

    [Test]
    public void DifferentTargets_HaveAMatrixEach()
    {
        var text = InsightPlans.Text(InsightPlans.ViewMarkup(
            InsightPlans.Render([Nsg("app", "update", [], [Rule("web", 100, "443", "Internet", destination: "10.0.1.0/24"), Rule("sql", 110, "1433", "10.0.1.0/24", destination: "10.0.2.0/24"), Rule("out", 100, "*", "*", access: "Deny", direction: "Outbound", destination: "Internet")])]),
            Group));

        text.Should().Contain("Inbound traffic to 10.0.1.0/24").And.Contain("Inbound traffic to 10.0.2.0/24").And.Contain("Outbound traffic")
            .And.Contain("No rule of this group names the protocols, ports and own addresses that are not shown. The default rules of Azure decide them.");
    }

    /// <summary>
    /// 12 rows, 12 columns and 6 matrices are shown, one more is not.
    /// </summary>
    /// <param name="part">What the rules have many of.</param>
    /// <param name="last">The highest number that is shown.</param>
    [Test]
    [Arguments("source", 9)]
    [Arguments("port", 12)]
    [Arguments("target", 6)]
    public void TooManyParts_ShowOnlyTheRules(string part, int last)
    {
        const string Hint = "A traffic matrix for these rules needs more than 12 rows, 12 columns or 6 tables per direction, so only the rules are shown.";
        string Render(int count) => InsightPlans.ViewMarkup(
            InsightPlans.Render([Nsg("app", "update", [], [.. Enumerable.Range(0, count).Select(index => Rule(
                "r" + index,
                100 + index,
                part == "port" ? (1000 + (index * 10)).ToString(System.Globalization.CultureInfo.InvariantCulture) : "443",
                part == "source" ? $"203.0.113.{index}" : "*",
                destination: part == "target" ? $"10.0.0.{index}" : "*"))])]),
            Group);

        Render(last).Should().Contain("class=\"traffic-matrix\"").And.NotContain(Hint);
        Render(last + 1).Should().NotContain("class=\"traffic-matrix\"").And.Contain(Hint);
    }

    [Test]
    public void ApplicationSecurityGroup_ThatIsNew_IsFoundByReference()
    {
        var rule = Rule("web", 100, "443", null);
        rule["network_security_group_name"] = "nsg-app";
        rule["resource_group_name"] = "rg";
        var html = InsightPlans.RenderWithReferences(
            [
                Nsg("app", "no-op", [], []),
                InsightPlans.Change("azurerm_application_security_group.web", "create", null, """{"name":"asg-web","resource_group_name":"rg"}""", """{"id":true}"""),
                InsightPlans.Change("azurerm_network_security_rule.web", "create", null, rule.ToJsonString(), """{"source_application_security_group_ids":true}"""),
            ],
            ("azurerm_network_security_rule.web", "source_application_security_group_ids", "azurerm_application_security_group.web.id"),
            ("azurerm_network_security_rule.web", "source_application_security_group_ids", "azurerm_application_security_group.web"));

        InsightPlans.Text(InsightPlans.ViewMarkup(html, Group)).Should().Contain("asg-web").And.Contain("rule 100; before: rule 65000");
        InsightPlans.Text(html[html.LastIndexOf("</main>", StringComparison.Ordinal)..]).Should().Contain("an application security group is known only after apply");
    }

    /// <summary>
    /// A value that the plan hides never leads to a certain result, and never appears.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="isSensitive">Whether it is sensitive; otherwise it is known only after apply.</param>
    [Test]
    [Arguments("access", true)]
    [Arguments("access", false)]
    [Arguments("priority", true)]
    [Arguments("priority", false)]
    [Arguments("source_address_prefix", true)]
    [Arguments("source_address_prefix", false)]
    [Arguments("destination_port_range", true)]
    [Arguments("destination_port_range", false)]
    [Arguments("protocol", true)]
    [Arguments("direction", true)]
    public void HiddenValue_IsNotCertain(string attribute, bool isSensitive)
    {
        var marks = $$"""{"security_rule":[{"{{attribute}}":true},{}]}""";
        var hidden = Rule("hidden", 1234, "4321", "192.0.2.99");
        var html = InsightPlans.Render(
        [
            Nsg("app", "update", [], [hidden, Rule("deny", 2000, "*", "*", access: "Deny", protocol: "*")], unknown: isSensitive ? "{}" : marks, afterSensitive: isSensitive ? marks : "{}"),
        ]);
        var view = InsightPlans.ViewMarkup(html, Group);

        InsightPlans.Text(view).Should().Contain("❔ Not certain").And.NotContain("→ ✅ Allowed");
        var explanations = InsightPlans.Text(html[html.LastIndexOf("</main>", StringComparison.Ordinal)..]);
        explanations.Should().Contain(isSensitive ? " sensitive" : "known only after apply").And.NotContain("ICMPv6");
        InsightPlans.Notes(html).Should().BeEmpty();
        if (isSensitive && attribute.Contains('r', StringComparison.Ordinal) && attribute is not ("protocol" or "direction"))
        {
            html.Should().NotContain(hidden[attribute]!.ToString());
        }
    }

    [Test]
    public void MissingAndUnexpectedValues_AreNotCertain()
    {
        var html = InsightPlans.Render(
        [
            InsightPlans.Change(Group, "update", """{"name":"nsg-app","resource_group_name":"rg","security_rule":"none"}""", """{"name":"nsg-app","resource_group_name":"rg","security_rule":[7,{"name":"r"},{"name":["x"],"priority":"first","access":"Maybe","direction":"Inbound","protocol":{},"destination_port_ranges":[{"a":1}],"source_address_prefix":12}]}"""),
        ]);

        var text = InsightPlans.Text(InsightPlans.ViewMarkup(html, Group));
        text.Should().Contain("❔ Not certain").And.NotContain("→ ✅ Allowed").And.NotContain("→ 🚫 Blocked");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    [Test]
    public void SwitchedOff_LeavesOutTheMatrixAndItsNotes()
    {
        JsonObject[] plan = [Nsg("app", "update", [], [Rule("ssh", 100, "22", "*"), Rule("ssh-2", 200, "22", "*")])];

        InsightPlans.Notes(InsightPlans.Render(plan.Select(change => change.DeepClone().AsObject()))).Should().HaveCount(2);
        var off = InsightPlans.Render(plan, "--no-html-traffic-matrix");
        off.Should().NotContain("class=\"traffic-matrix\"").And.NotContain("review note");
        InsightPlans.Notes(off).Should().BeEmpty();
    }

    [Test]
    [Timeout(30_000)]
    public void TooManyRulesForTheNotes_TheCardSaysSo(CancellationToken cancellationToken)
    {
        JsonObject[] Rules(int count) => [.. Enumerable.Range(0, count).Select(rule => Rule($"r{rule}", 100 + rule, "22", $"150.{rule / 200}.{rule % 200}.0/24", destination: $"10.{rule / 200}.{rule % 200}.0/24"))];

        cancellationToken.ThrowIfCancellationRequested();
        var few = InsightPlans.Render([Nsg("a", "create", null, Rules(100))]);
        var html = InsightPlans.Render([Nsg("a", "create", null, Rules(400))]);

        few.Should().NotContain("too many rules for all checks");
        InsightPlans.Notes(few).Should().ContainSingle().Which.Should().Contain("port 22 (SSH)");
        html.Should().Contain("too many rules for all checks", because: "a missing note must not look like a good result");
        InsightPlans.Notes(html).Should().BeEmpty();
    }

    /// <summary>Creates a security group whose changed rules no other group has.</summary>
    internal static JsonObject Changed(int index)
        => Nsg($"g{index}", "update", [Rule("web", 100, "443", $"10.{index}.0.0/16"), Rule("ssh", 110, "22", $"10.{index}.1.0/24")], [Rule("web", 100, "443", $"10.{index}.0.0/16"), Rule("ssh", 110, "22,3389", $"10.{index}.0.0/20")]);

    /// <summary>Creates a security group.</summary>
    internal static JsonObject Nsg(string id, string action, JsonObject[]? before, JsonObject[]? after, string resourceGroup = "rg", string? name = null, bool tags = false, string unknown = "{}", string afterSensitive = "{}")
    {
        return InsightPlans.Change($"azurerm_network_security_group.{id}", action, State(before, "a"), State(after, tags ? "b" : "a"), unknown, afterSensitive: afterSensitive);

        string? State(JsonObject[]? rules, string tag) => rules is null ? null : new JsonObject
        {
            ["id"] = $"{Subscription}{resourceGroup}/providers/Microsoft.Network/networkSecurityGroups/{name ?? "nsg-" + id}",
            ["name"] = name ?? "nsg-" + id,
            ["resource_group_name"] = resourceGroup,
            ["tags"] = new JsonObject { ["t"] = tag },
            ["security_rule"] = new JsonArray([.. rules.Select(rule => rule.DeepClone())]),
        }.ToJsonString();
    }

    /// <summary>Creates a rule with a resource of its own.</summary>
    private static JsonObject Separate(string id, string action, string group, JsonObject? before, JsonObject? after, string resourceGroup = "rg")
    {
        return InsightPlans.Change($"azurerm_network_security_rule.{id}", action, State(before), State(after));

        string? State(JsonObject? rule)
        {
            if (rule is null)
            {
                return null;
            }

            rule["network_security_group_name"] = "nsg-" + group;
            rule["resource_group_name"] = resourceGroup;
            return rule.ToJsonString();
        }
    }

    /// <summary>Creates a rule as the provider writes it: a list for several ports or addresses, otherwise a single value.</summary>
    internal static JsonObject Rule(string name, int priority, string ports, string? source, string access = "Allow", string protocol = "Tcp", string direction = "Inbound", string destination = "*", string description = "")
    {
        var rule = new JsonObject
        {
            ["name"] = name,
            ["priority"] = priority,
            ["access"] = access,
            ["direction"] = direction,
            ["protocol"] = protocol,
            ["description"] = description,
            ["source_port_range"] = "*",
            ["source_application_security_group_ids"] = new JsonArray(),
            ["destination_address_prefix"] = destination,
        };
        Add("destination_port_range", ports, "s");
        Add("source_address_prefix", source ?? string.Empty, "es");
        return rule;

        void Add(string attribute, string value, string plural)
        {
            var values = value.Split(',');
            rule[attribute] = values.Length == 1 ? value : string.Empty;
            rule[attribute + plural] = new JsonArray(values.Length == 1 ? [] : [.. values.Select(item => JsonValue.Create(item))]);
        }
    }
}
