using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Reporting.Networks;

/// <summary>
/// Tests the names of networks and addresses in both reports, composed as on the command line.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§3, §5, §6).
/// </summary>
public class NetworkNameReportTests
{
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";
    private const string AzApi = "registry.terraform.io/azure/azapi";

    /// <summary>
    /// Each kind of resource that owns an address gives it a name.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="values">The attributes besides the name.</param>
    /// <param name="address">The address.</param>
    [Test]
    [Arguments("azurerm_virtual_network", """ "address_space": ["10.1.0.0/16"] """, "10.1.0.0/16")]
    [Arguments("azurerm_subnet", """ "address_prefixes": ["10.1.0.0/16"], "virtual_network_name": "v" """, "10.1.0.0/16")]
    [Arguments("azurerm_subnet", """ "address_prefix": "10.1.0.0/16" """, "10.1.0.0/16")]
    [Arguments("azurerm_virtual_network", """ "address_space": [], "subnet": [{ "name": "NAME", "address_prefixes": ["10.1.0.0/16"] }] """, "10.1.0.0/16")]
    [Arguments("azurerm_network_interface", """ "ip_configuration": [{ "private_ip_address": "10.1.0.4" }, { "private_ip_address": "10.1.0.5" }] """, "10.1.0.5")]
    [Arguments("azurerm_private_endpoint", """ "private_service_connection": [{ "private_ip_address": "10.1.0.4" }] """, "10.1.0.4")]
    [Arguments("azurerm_public_ip", """ "ip_address": "203.0.113.4" """, "203.0.113.4/32")]
    [Arguments("azurerm_public_ip_prefix", """ "ip_prefix": "203.0.113.0/28" """, "203.0.113.0/28")]
    [Arguments("azurerm_lb", """ "frontend_ip_configuration": [{ "private_ip_address": "10.1.0.4" }] """, "10.1.0.4")]
    [Arguments("azurerm_firewall", """ "ip_configuration": [{ "private_ip_address": "10.1.0.4" }] """, "10.1.0.4")]
    [Arguments("azurerm_local_network_gateway", """ "gateway_address": "203.0.113.9", "address_space": ["172.16.0.0/12"] """, "172.16.0.0/12")]
    [Arguments("azapi_resource", """ "type": "Microsoft.Network/virtualNetworks@2024-05-01", "body": { "properties": { "addressSpace": { "addressPrefixes": ["10.1.0.0/16"] } } } """, "10.1.0.0/16")]
    [Arguments("azapi_resource", """ "type": "Microsoft.Network/virtualNetworks/subnets@2024-05-01", "parent_id": "/a/v", "body": "{\"properties\":{\"addressPrefix\":\"10.1.0.0/16\"}}" """, "10.1.0.0/16")]
    public void Render_OwnerInPlan_NamesAddress(string type, string values, string address)
    {
        // An unchanged resource has no card, but still names the address.
        var state = "{ \"name\": \"NAME\"," + values + "}";
        var plan = Plan(Change(type, "owner", "no-op", state, state), Route(address));

        Markdown(plan).Should().Contain($"🌐\u00A0{address}\u00A0(NAME)");
        Html(plan).Should().Contain($"{address}</code><small class=\"net-name\">NAME</small>");
    }

    /// <summary>
    /// Data sources are only in the state before the plan.
    /// </summary>
    [Test]
    public void Render_DataSource_NamesAddress()
    {
        var plan = Plan(Route("10.1.0.9"));
        var json = JsonNode.Parse(plan)!;
        json["prior_state"] = JsonNode.Parse("""
            { "format_version": "1.0", "values": { "root_module": { "child_modules": [{ "resources": [
              { "address": "module.n.data.azurerm_subnet.s", "mode": "data", "type": "azurerm_subnet", "values": { "name": "snet-data", "address_prefixes": ["10.1.0.0/24"] } },
              { "address": "module.n.data.azurerm_subnet.t", "mode": "data", "type": "azurerm_subnet", "values": { "name": "snet-data", "address_prefixes": ["10.1.0.0/24"] } } ] }] } } }
            """);

        Markdown(json.ToJsonString()).Should().Contain("🌐\u00A010.1.0.9\u00A0(in snet-data)");
    }

    /// <summary>
    /// Without names, both reports are as before. Every added name can be taken out again without a trace.
    /// </summary>
    [Test]
    public void Render_AllExamplePlans_OnlyAddNames()
    {
        var named = 0;
        var plans = AttributeCompletenessTestSupport.LoadValidTestPlans().ToList();
        plans.Should().HaveCountGreaterThan(20);
        foreach (var (_, name, plan, _) in plans)
        {
            var without = AttributeCompletenessTestSupport.RenderWithCliPipeline(plan, null, "--hide-metadata", "--no-network-names").Markdown;
            var with = AttributeCompletenessTestSupport.RenderWithCliPipeline(plan, null, "--hide-metadata").Markdown;
            named += with == without ? 0 : 1;

            Regex.Replace(with, "(🌐\u00A0(?:[0-9a-fA-F.:/]|</?span[^>]*>)+)\u00A0\\([^)]*\\)", "$1", RegexOptions.None, TimeSpan.FromSeconds(5)).Should().Be(without, name);
        }

        named.Should().BePositive();
    }

    /// <summary>
    /// The HTML report without names has no trace of the feature. With names, only names and popovers are added to its text.
    /// </summary>
    [Test]
    public void Render_AllExamplePlansAsHtml_OnlyAddNames()
    {
        var named = 0;
        Parallel.ForEach(AttributeCompletenessTestSupport.LoadValidTestPlans(), item =>
        {
            var without = Body(HtmlOf(item.Plan, "--hide-metadata", "--no-network-names"));
            without.Should().NotContain("net-name", item.PlanName).And.NotContain("net-popover", item.PlanName);
            var with = Body(HtmlOf(item.Plan, "--hide-metadata"));
            if (with.Contains("net-name", StringComparison.Ordinal))
            {
                System.Threading.Interlocked.Increment(ref named);
            }

            TextOf(with).Should().Be(TextOf(without), item.PlanName);
        });
        named.Should().BePositive();

        static string Body(string html) => html[html.IndexOf("<body", StringComparison.Ordinal)..html.LastIndexOf("<script", StringComparison.Ordinal)];

        static string TextOf(string html)
        {
            var limit = TimeSpan.FromSeconds(20);
            var text = Regex.Replace(html, "<small class=\"net-name\">.*?</small>| \\(<span class=\"net-name\">.*?</span>\\)", string.Empty, RegexOptions.Singleline, limit);
            text = Regex.Replace(text, "<div class=\"value-popover[^>]*id=\"ex-.*?</div>", string.Empty, RegexOptions.Singleline, limit);
            text = Regex.Replace(Regex.Replace(text, "<[^>]*>", string.Empty, RegexOptions.None, limit), "\\s+", " ", RegexOptions.None, limit);

            // The heading of a card is plain text.
            return Regex.Replace(text, "(🌐 [0-9a-fA-F.:/]+) \\([^)]*\\)", "$1", RegexOptions.None, limit);
        }
    }

    /// <summary>
    /// The traffic matrix names its rows and captions, and a review note names the addresses that it is about.
    /// </summary>
    [Test]
    public void Render_TrafficMatrixAndNote_ShowNames()
    {
        var folder = Path.Combine("TestData", "Html");
        var plan = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "network-names-plan.json")))!.ToJsonString();
        var html = Html(plan, "--network-mapping", Path.Combine(folder, "network-names-mapping.json"));
        var matrix = html[html.IndexOf("Inbound traffic to ", StringComparison.Ordinal)..];

        matrix.Should().StartWith("Inbound traffic to <code>10.20.1.0/24</code> (<span class=\"net-name\">snet-web</span>)");
        matrix.Should().Contain("<code>10.10.5.20/32</code><small class=\"net-name\">vm-build-01</small>").And.Contain("<code>10.20.9.0/24</code><small class=\"net-name\">snet-batch, removed</small>");

        var named = WithMapping("""{ "networks": [ { "range": "198.51.100.24", "name": "somebody" } ] }""", path => Html(plan, "--network-mapping", path));
        named.Should().Contain("opens port 22 (SSH) to public addresses").And.MatchRegex("198\\.51\\.100\\.24/32</code>[^.]{0,40}\\(.{0,30}somebody");
    }

    /// <summary>
    /// The name of the network around a subnet comes from the plan as well, and may not break a table.
    /// </summary>
    [Test]
    public void Render_LineBreakInParentName_StaysOneLine()
    {
        string Subnet(string name, string parent) => Change("azurerm_subnet", name, "no-op", State(parent), State(parent));
        string State(string parent) => $$"""{ "name": "default", "virtual_network_name": "{{parent}}", "address_prefixes": ["10.1.0.0/24"] }""";

        var markdown = Markdown(Plan(Subnet("a", "vnet\\n| x |\\u202e a"), Subnet("b", "vnet-b"), Route("10.1.0.0/24")));

        markdown.Should().Contain("vnet ¦ x ¦ a/default or vnet-b/default)`");
    }

    /// <summary>
    /// A sensitive address gets no name, and a sensitive name or address of a network is no source.
    /// </summary>
    [Test]
    public void Render_SensitiveValues_NoNameAnywhere()
    {
        var hiddenRange = Change("azurerm_subnet", "a", "no-op", """{ "name": "snet-a", "address_prefixes": ["10.1.0.0/24"] }""", """{ "name": "snet-a", "address_prefixes": ["10.1.0.0/24"] }""", """{ "address_prefixes": true }""");
        var hiddenName = Change("azurerm_subnet", "b", "no-op", """{ "name": "snet-b", "address_prefixes": ["10.2.0.0/24"] }""", """{ "name": "snet-b", "address_prefixes": ["10.2.0.0/24"] }""", """{ "name": true }""");
        var open = Change("azurerm_subnet", "c", "no-op", """{ "name": "snet-c", "address_prefixes": ["10.3.0.0/24"] }""", """{ "name": "snet-c", "address_prefixes": ["10.3.0.0/24"] }""");
        var hiddenRoute = Change("azurerm_route", "hidden", "create", "null", """{ "name": "r", "address_prefix": "10.3.0.0/24" }""", """{ "address_prefix": true }""");
        var plan = Plan(hiddenRange, hiddenName, open, hiddenRoute, Route("10.1.0.0/24"), Route("10.2.0.0/24"));

        foreach (var report in new[] { Markdown(plan, "--debug"), Html(plan, "--debug") })
        {
            report.Should().NotContain("snet-a").And.NotContain("snet-b").And.NotContain("snet-c").And.NotContain("10.3.0.0");
            report.Should().Contain("10.1.0.0/24").And.Contain("10.2.0.0/24");
        }
    }

    /// <summary>
    /// Random plans in which any name and any address can be sensitive: each open address has the name of its open network,
    /// and nothing hidden is anywhere in the reports.
    /// </summary>
    [Test]
    public void Render_RandomSensitivePlans_NamesOnlyWhatIsOpen()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var random = new Random(seed);
            var subnets = Enumerable.Range(0, 6).Select(index => (Name: $"net-{seed}-{index}x", Range: $"10.{seed}.{index}", HidesName: random.Next(3) == 0, HidesRange: random.Next(3) == 0)).ToList();
            var routes = subnets.ConvertAll(subnet => (subnet, IsHidden: random.Next(3) == 0, Host: random.Next(1, 250)));
            var changes = subnets.Select((subnet, index) =>
            {
                var state = $$"""{ "name": "{{subnet.Name}}", "address_prefixes": ["{{subnet.Range}}.0/24"] }""";
                var isNew = random.Next(2) == 0;
                return Change("azurerm_subnet", $"s{index}", isNew ? "create" : "no-op", isNew ? "null" : state, state, $$"""{ "name": {{(subnet.HidesName ? "true" : "false")}}, "address_prefixes": {{(subnet.HidesRange ? "true" : "[false]")}} }""");
            }).Concat(routes.Select((route, index) => Change("azurerm_route", $"r{index}", "create", "null", $$"""{ "name": "route", "address_prefix": "{{route.subnet.Range}}.{{route.Host}}" }""", $$"""{ "address_prefix": {{(route.IsHidden ? "true" : "false")}} }""")));
            var plan = Plan([.. changes]);

            foreach (var report in new[] { Markdown(plan, "--debug"), Html(plan, "--debug") })
            {
                foreach (var (subnet, isHidden, host) in routes)
                {
                    var isNamed = !isHidden && !subnet.HidesName && !subnet.HidesRange;
                    report.Contains("in " + subnet.Name, StringComparison.Ordinal).Should().Be(isNamed, $"seed {seed}, {subnet}");
                    report.Contains($"{subnet.Range}.{host}", StringComparison.Ordinal).Should().Be(!isHidden, $"seed {seed}, {subnet}");
                    if (subnet.HidesName)
                    {
                        report.Should().NotContain(subnet.Name);
                    }
                }
            }
        }
    }

    /// <summary>
    /// The report has nothing of the file that it does not need.
    /// </summary>
    [Test]
    public void Render_EntriesWithoutAddressInReport_StayOut()
    {
        var plan = Plan(Route("10.1.0.4"));
        const string Mapping = """
            { "networks": [ { "range": "10.1.0.0/24", "name": "used", "description": "Shown text" }, { "range": "10.1.0.0/16", "name": "around" },
              { "range": "10.1.1.0/24", "name": "neighbour", "description": "Private text" }, { "range": "192.168.0.0/16", "name": "elsewhere" } ] }
            """;

        var html = WithMapping(Mapping, path => Html(plan, "--network-mapping", path));
        html.Should().Contain("in used").And.Contain("Shown text").And.Contain("around (10.1.0.0/16)").And.Contain("Source: ");
        html.Should().NotContain("neighbour").And.NotContain("Private text").And.NotContain("elsewhere");
        WithMapping(Mapping, path => Markdown(plan, "--network-mapping", path)).Should().Contain("(in used)").And.NotContain("Shown text");
        WithMapping(Mapping, path => Html(plan, "--network-mapping", path, "--no-html-value-explanations")).Should().Contain("in used").And.NotContain("Shown text");
        WithMapping(Mapping, path => Html(plan, "--network-mapping", path, "--no-network-names")).Should().NotContain("in used");
    }

    /// <summary>
    /// No character of a name can break a table, start a tag or notify somebody.
    /// </summary>
    [Test]
    public void Render_SpecialCharacters_StayText()
    {
        const string Name = "a|b `c` <img src=x> \"q\" @oocx #12 *x* [l](http://e.com)";
        var mapping = new JsonObject { ["networks"] = new JsonArray(new JsonObject { ["range"] = "10.1.0.0/24", ["name"] = Name + "\r\n| x |" }) }.ToJsonString();
        var plan = Plan(Route("10.1.0.4"), Change("azurerm_route", "changed", "update", """{ "name": "r", "address_prefix": "10.1.0.0/25" }""", """{ "name": "r", "address_prefix": "10.1.0.0/26" }"""));

        var html = WithMapping(mapping, path => Html(plan, "--network-mapping", path));
        html.Should().Contain($"<small class=\"net-name\">in {WebUtility.HtmlEncode(Name).Replace("&quot;", "\"", StringComparison.Ordinal)} | x |</small>").And.NotContain("<img");

        var markdown = WithMapping(mapping, path => Markdown(plan, "--network-mapping", path));
        var rows = markdown.Split('\n').Where(line => line.Contains("🌐", StringComparison.Ordinal)).ToList();
        rows.Should().NotBeEmpty();
        markdown.Should().NotContain("| x |");
        Regex.Replace(markdown, "`[^`\n]*`", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(5)).Should().NotContain("<img", "a tag is only text inside a code span");
        foreach (var row in rows.Where(row => row.StartsWith('|')))
        {
            row.Count(character => character == '|').Should().Be(row.Contains("10.1.0.0/25", StringComparison.Ordinal) ? 4 : 3, row);
            (row.Count(character => character == '`') % 2).Should().Be(0, row);
        }
    }

    /// <summary>
    /// The debug information counts the names and lists the addresses without one.
    /// </summary>
    [Test]
    public void Render_Debug_ListsNamesAndUnnamedAddresses()
    {
        var plan = Plan(Change("azurerm_subnet", "s", "no-op", """{ "name": "snet", "address_prefixes": ["10.2.0.0/24"] }""", """{ "name": "snet", "address_prefixes": ["10.2.0.0/24"] }"""), Route("10.1.0.4"), Route("10.2.0.4"), Route("10.9.0.4"));
        const string Mapping = """{ "networks": [ { "range": "10.1.0.0/24", "name": "used" }, { "range": "10.7.0.0/24", "name": "unused" } ] }""";

        var markdown = WithMapping(Mapping, path => Debug(plan, path, html: false));
        markdown.Should().Contain("Entries read from ").And.Contain(".json: 2").And.Contain(": 1: `used`").And.Contain("Names used from this plan: 1: `snet`").And.Contain("Addresses without a name: 1: `10.9.0.4`").And.NotContain("unused");
        WithMapping(Mapping, path => Debug(plan, path, html: true)).Should().Contain("Network names").And.Contain("Addresses without a name: 1").And.NotContain("unused");
    }

    /// <summary>
    /// The popover tells the source, what the plan does and which networks are inside a wide range.
    /// </summary>
    [Test]
    public void Render_Popover_DescribesNetwork()
    {
        var plan = Plan(
            Change("azurerm_subnet", "old", "delete", """{ "name": "snet-old", "virtual_network_name": "vnet", "address_prefixes": ["10.2.0.0/24"] }""", "null"),
            Change("azurerm_subnet", "new", "create", "null", """{ "name": "snet-new", "virtual_network_name": "vnet", "address_prefixes": ["10.3.0.0/24"] }"""),
            Route("10.2.0.0/24"),
            Route("10.3.0.0/24"),
            Route("10.0.0.0/8"));

        var html = Html(plan);
        html.Should().Contain("snet-old, removed</small>").And.Contain("❌ Removed by this plan").And.Contain("➕ Added by this plan").And.Contain("Subnet vnet/snet-new");
        html.Should().Contain("Contains these named networks and addresses:").And.Contain("<li>snet-old (10.2.0.0/24)</li>").And.Contain("Source: this plan");
    }

    /// <summary>
    /// A comparison marks changed characters with tags inside the address.
    /// </summary>
    /// <param name="markdown">The markdown, with <c>~</c> for the space after the icon.</param>
    /// <param name="expected">The markdown with a name.</param>
    [Test]
    [Arguments("- 🌐~10.0.<span style=\"x\">1</span>.0/24</span>", "- 🌐~10.0.<span style=\"x\">1</span>.0/24~(web)</span>")]
    [Arguments("🌐~10.0.1.0/2<span>4</span></span>, b", "🌐~10.0.1.0/2<span>4</span>~(web)</span>, b")]
    [Arguments("🌐~10.0.1.0/24<span>, 🌐~10.0.1.4</span>", "🌐~10.0.1.0/24~(web)<span>, 🌐~10.0.1.4~(in web)</span>")]
    [Arguments("🌐~10.0.1.0/2<span>5</span>", "🌐~10.0.1.0/2<span>5</span>~(in web)")]
    [Arguments("`🌐~10.0.1.4-10.0.1.9`", "`🌐~10.0.1.4-10.0.1.9`")]
    [Arguments("`🌐~10.0.1.4<span>-10.0.1.9</span>`", "`🌐~10.0.1.4<span>-10.0.1.9</span>`")]
    [Arguments("🌐~10.0.1.4.example.org", "🌐~10.0.1.4.example.org")]
    [Arguments("🌐~", "🌐~")]
    public void Insert_TagsInAddress_NameAfterIt(string markdown, string expected)
    {
        var names = Oocx.TfPlan2Md.Reporting.Networks.NetworkNames.Create([new(Oocx.TfPlan2Md.Reporting.Networks.AddressRange.TryParse("10.0.1.0/24")!, "web", null, null, null)], []);

        Oocx.TfPlan2Md.MarkdownGeneration.Rendering.NetworkNameInserter.Insert(markdown.Replace('~', '\u00A0'), names, card: null).Should().Be(expected.Replace('~', '\u00A0'));
    }

    private static string Route(string address) => Change("azurerm_route", "r" + address.Replace('.', '_').Replace('/', '_'), "create", "null", $$"""{ "name": "route", "address_prefix": "{{address}}" }""");

    private static string Change(string type, string name, string action, string before, string after, string sensitive = "{}")
        => $$"""
            { "address": "{{type}}.{{name}}", "mode": "managed", "type": "{{type}}", "name": "{{name}}", "provider_name": "{{(type.StartsWith("azapi", StringComparison.Ordinal) ? AzApi : AzureRm)}}",
              "change": { "actions": ["{{action}}"], "before": {{before}}, "after": {{after}}, "after_unknown": {}, "before_sensitive": {{(before == "null" ? "false" : sensitive)}}, "after_sensitive": {{(after == "null" ? "false" : sensitive)}} } }
            """;

    private static string Plan(params string[] changes) => $$"""{ "format_version": "1.2", "terraform_version": "1.17.0", "resource_changes": [{{string.Join(',', changes)}}] }""";

    private static string Markdown(string plan, params string[] args) => AttributeCompletenessTestSupport.RenderWithCliPipeline(new TerraformPlanParser().Parse(plan), null, args).Markdown;

    private static string Html(string plan, params string[] args) => HtmlOf(new TerraformPlanParser().Parse(plan), args);

    private static string HtmlOf(TerraformPlan plan, params string[] args)
    {
        var services = new CompositionRoot(CliParser.Parse([.. args, "--format", "html", "plan.json"])).ComposeServices();
        return services.HtmlRenderer!.Render(services.ModelBuilder.Build(plan), services.DiagnosticContext?.CreateSnapshot());
    }

    private static string Debug(string plan, string mapping, bool html)
    {
        if (html)
        {
            return Html(plan, "--debug", "--network-mapping", mapping);
        }

        var services = new CompositionRoot(CliParser.Parse(["--debug", "--network-mapping", mapping, "plan.json"])).ComposeServices();
        var model = services.ModelBuilder.Build(new TerraformPlanParser().Parse(plan));
        return services.Renderer.Render(model) + Oocx.TfPlan2Md.Diagnostics.DiagnosticMarkdownFormatter.Format(services.DiagnosticContext!.CreateSnapshot(), model.NetworkNames.Usage);
    }

    private static string WithMapping(string content, Func<string, string> render)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tfplan2md-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        try
        {
            return render(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
