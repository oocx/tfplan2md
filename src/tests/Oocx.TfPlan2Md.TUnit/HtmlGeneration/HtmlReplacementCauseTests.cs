using System.Text.Json.Nodes;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests which causes of a replacement the report draws, and what it says when the plan does not prove one.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </summary>
public class HtmlReplacementCauseTests
{
    /// <summary>The class of the section.</summary>
    private const string Section = "replacement-causes";

    /// <summary>Terraform's own references decide: this plan was made by Terraform, not written by hand.</summary>
    [Test]
    public void TerraformPlan_DrawsWhatTheConfigurationProves()
    {
        var lines = Lines(InsightPlans.RenderFile(InsightPlans.CausesPlanPath));

        var network = After(lines, "1 edit replaces 7 resources and changes 1 more");
        network.Should().ContainInOrder(
            "terraform_data network",
            "Start: triggers_replace net-1 → net-2",
            "terraform_data changed",
            "gets a new input, stays in place",
            "terraform_data direct",
            "terraform_data service in module.app",
            "terraform_data from_output",
            "terraform_data subnet in module.per[\"app\"]",
            "terraform_data from_each_output",
            "terraform_data subnet in module.per[\"data\"]");
        After(lines, "2 edits replace 4 resources").Should().ContainInOrder("terraform_data zone", "2 replaced instances: [0], [1]", "terraform_data per_zone[0]", "terraform_data per_zone[1]");
        After(lines, "1 edit replaces 2 resources").Should().ContainInOrder("terraform_data zone[0]", "terraform_data first_zone");
    }

    [Test]
    [Arguments("terraform_data through_local", "Through local.net_id. The plan does not say what it refers to.")]
    [Arguments("terraform_data triggered", "Because of replace_triggered_by. The plan does not name the resource.")]
    [Arguments("terraform_data projected in module.app", "triggers_replace can come from terraform_data.network or terraform_data.zone. The plan does not say which one.")]
    public void TerraformPlan_SaysWhichCausesItDoesNotName(string resource, string text)
        => After(Lines(InsightPlans.RenderFile(InsightPlans.CausesPlanPath)), "Replaced, but the plan does not name the full cause").Should().ContainInOrder(resource, text);

    [Test]
    public void ResourceWithTwoCauses_IsDrawnOnce_AndLinkedFromTheSecond()
    {
        var text = InsightPlans.SectionText(InsightPlans.RenderFile(InsightPlans.GroupsPlanPath), Section);

        text.Split("azurerm_role_assignment pull").Should().HaveCount(3);
        text.Split('\n').Should().ContainInOrder("azurerm_container_registry images", "gets a new scope", "and a new principal_id from another resource", "azurerm_user_assigned_identity jobs", "gets a new principal_id", "has several causes, shown with the first one");
    }

    [Test]
    public void ReferenceInABlock_OfAChangedResource_IsFollowedThroughTheModule()
        => After(Lines(InsightPlans.RenderFile(InsightPlans.GroupsPlanPath)), "1 edit replaces 4 resources and changes 2 more").Should().ContainInOrder(
            "azurerm_subnet app in module.network",
            "Start: name 🆔 snet-app → 🆔 snet-apps",
            "azurerm_network_interface worker in module.app",
            "gets a new ip_configuration[0].subnet_id, stays in place",
            "azurerm_private_endpoint sql in module.app",
            "azurerm_private_dns_a_record sql in module.app");

    [Test]
    public void Cards_LinkToTheDrawing_AndKeepTheirOwnReason()
    {
        var html = InsightPlans.RenderFile(InsightPlans.GroupsPlanPath);
        var cards = HtmlTestSupport.ResourceTextByAddress(html);

        cards.Where(card => card.Value.Contains("Shown in the replacement causes", StringComparison.Ordinal)).Should().HaveCount(17);
        cards["module.app.azurerm_private_endpoint.sql"].Should().Contain("Replacement forced by");
    }

    [Test]
    public void OwnEditsOnly_ShowNoSection()
        => InsightPlans.RenderWithReferences([Source()], ("test_net.a", "name", "var.name")).Should().NotContain("id=\"rc-0\"");

    [Test]
    public void DirectReference_IsACause_AndAnEqualIdAloneIsNot()
    {
        InsightPlans.RenderWithReferences([Source(), Result()], ("test_app.b", "net_id", "test_net.a.id")).Should().Contain("id=\"rc-0\"");
        InsightPlans.Render([Source(), Result()]).Should().NotContain("id=\"rc-0\"");
    }

    [Test]
    public void ReferenceToAKnownAttribute_IsNoCause()
        => InsightPlans.RenderWithReferences([Source(), Result()], ("test_app.b", "net_id", "test_net.a.name")).Should().NotContain("id=\"rc-0\"");

    /// <summary>The plan has two blocks and the configuration one, so the other one is <c>dynamic</c>, about which it says nothing.</summary>
    [Test]
    public void ReferenceInADynamicBlock_IsNotNamed()
    {
        var blocks = InsightPlans.Change(
            "test_app.c", "replace", "{\"rule\": [{\"net_id\": \"1\"}, {\"net_id\": \"2\"}]}", "{\"rule\": [{}, {}]}", "{\"rule\": [{\"net_id\": true}, {\"net_id\": true}]}", replacePaths: "[[\"rule\", 1, \"net_id\"]]");
        var changes = new[] { Source(), Result(), blocks };

        var lines = Lines(RenderWithExpressions(changes, "{\"test_app.b\": {\"net_id\": {\"references\": [\"test_net.a.id\"]}}, \"test_app.c\": {\"rule\": [{\"net_id\": {\"references\": [\"test_net.a.id\"]}}]}}"));

        After(lines, "Replaced, but the plan does not name the full cause").Should().ContainInOrder("test_app c", "The plan does not name the cause.");
    }

    [Test]
    public void SourceThatChangesInPlace_IsNamedAsOne()
    {
        var changed = InsightPlans.Change("test_key.k", "update", "{\"id\": \"1\", \"version\": \"1\"}", "{\"id\": \"1\"}", "{\"version\": true}");
        var both = InsightPlans.Change("test_app.c", "replace", "{\"net_id\": \"1\", \"key\": \"1\"}", "{}", "{\"net_id\": true, \"key\": true}", replacePaths: "[[\"net_id\"], [\"key\"]]");

        var html = InsightPlans.RenderWithReferences([Source(), changed, both], ("test_app.c", "net_id", "test_net.a.id"), ("test_app.c", "key", "test_key.k.version"));

        Lines(html).Should().ContainInOrder("test_net a", "test_app c", "gets a new net_id", "Through test_key.k, which is changed in place.");
    }

    [Test]
    public void SourceThatIsReadDuringApply_IsNamedOutsideTheChains()
    {
        var data = InsightPlans.Change("data.test_key.k", "read", null, "{}", "{\"id\": true}");
        data["mode"] = "data";
        data.Remove("module_address");
        var app = InsightPlans.Change("test_app.c", "replace", "{\"key\": \"1\"}", "{}", "{\"key\": true}", replacePaths: "[[\"key\"]]");

        var html = InsightPlans.RenderWithReferences([Source(), Result(), data, app], ("test_app.b", "net_id", "test_net.a.id"), ("test_app.c", "key", "data.test_key.k.id"));

        After(Lines(html), "Replaced, but the plan does not name the full cause").Should().ContainInOrder("test_app c", "Through data.test_key.k, which is read during apply.");
    }

    /// <summary>A path into a set names the element by its value, which can be a secret, and never by a position.</summary>
    [Test]
    public void ReferenceInASet_IsFollowed_WithoutTheValueThatSelectsTheElement()
    {
        var app = InsightPlans.Change(
            "test_app.b", "replace", "{\"rule\": [{\"net_id\": \"SENTINEL\"}]}", "{\"rule\": [{}]}", "{\"rule\": [{\"net_id\": true}]}", "{\"rule\": true}", "{\"rule\": true}", "[[\"rule\", {\"net_id\": \"SENTINEL\"}, \"net_id\"]]");

        var html = RenderWithExpressions([Source(), app], "{\"test_app.b\": {\"rule\": [{\"net_id\": {\"references\": [\"test_net.a.id\"]}}]}}");

        Lines(html).Should().ContainInOrder("test_net a", "test_app b", "gets a new rule");
        html.Should().NotContain("SENTINEL");
    }

    /// <summary>The change belongs to two chains, and the one that starts with an added resource replaces nothing.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void ChangeWithTwoCauses_IsDrawnForBoth_WhicheverComesFirst(bool addedFirst)
    {
        var added = InsightPlans.Change("test_key.k", "create", null, "{\"name\": \"k\"}", "{\"id\": true}");
        var changed = InsightPlans.Change("test_app.c", "update", "{\"net_id\": \"1\", \"key_id\": \"1\"}", "{}", "{\"net_id\": true, \"key_id\": true}");
        JsonObject[] changes = addedFirst ? [added, Source(), changed] : [Source(), added, changed];

        var lines = Lines(InsightPlans.RenderWithReferences(changes, ("test_app.c", "net_id", "test_net.a.id"), ("test_app.c", "key_id", "test_key.k.id")));

        lines.Should().ContainInOrder(
            "test_net a", "test_app c", "gets a new net_id, stays in place", "and a new key_id from another resource",
            "test_key k", "test_app c", "gets a new key_id, stays in place", "has several causes, shown with the first one");
    }

    /// <summary>
    /// A conditional such as <c>var.x ? test_net.a.id : local.other</c> has the same references as a text that contains both.
    /// </summary>
    [Test]
    [Arguments("[\"test_net.a.id\", \"test_net.a\", \"local.other\"]", "true", "net_id can come from test_net.a or local.other. The plan does not say which one.")]
    [Arguments("[\"test_net.a.id\", \"test_net.z.id\"]", "true", "net_id can come from test_net.a or test_net.z. The plan does not say which one.")]
    [Arguments("[\"test_net.a.id\", \"test_net.a.key\", \"test_net.z.id\"]", "[true, true]", "net_id can come from test_net.a or test_net.z. The plan does not say which one.")]
    [Arguments("[\"test_net.a.id\", \"test_net.z.id\", \"local.other\"]", "[true, true]", "net_id can come from test_net.a or test_net.z or local.other. The plan does not say which one.")]
    public void ValueThatCanComeFromSomethingElse_HasNoProvenCause(string references, string unknown, string text)
    {
        var app = InsightPlans.Change("test_app.c", "replace", "{\"net_id\": \"1\"}", "{}", $"{{\"net_id\": {unknown}}}", replacePaths: "[[\"net_id\"]]");

        var lines = Lines(RenderWithExpressions(
            [Net("a"), Net("z"), Result(), app],
            $"{{\"test_app.b\": {{\"net_id\": {{\"references\": [\"test_net.a.id\"]}}}}, \"test_app.c\": {{\"net_id\": {{\"references\": {references}}}}}}}"));

        After(lines, "Replaced, but the plan does not name the full cause").Should().ContainInOrder("test_app c", text);
    }

    [Test]
    public void ListWithAValueFromEachSource_HasBothAsCauses()
    {
        var app = InsightPlans.Change("test_app.c", "replace", "{\"net_ids\": [\"1\", \"2\"]}", "{}", "{\"net_ids\": [true, true]}", replacePaths: "[[\"net_ids\"]]");

        var lines = Lines(RenderWithExpressions([Net("a"), Net("z"), app], "{\"test_app.c\": {\"net_ids\": {\"references\": [\"test_net.a.id\", \"test_net.z.id\"]}}}"));

        lines.Should().ContainInOrder("test_net a", "test_app c", "gets a new net_ids", "test_net z", "test_app c", "has several causes, shown with the first one");
    }

    /// <summary>Every drawing has a table with the same data (rule 5 of the specification).</summary>
    [Test]
    public void EachDrawing_HasATable_WithEachResourceAndTheOneBeforeIt()
    {
        var html = InsightPlans.RenderFile(InsightPlans.GroupsPlanPath);

        var chains = html.Split("<ul class=\"chain\"").Skip(1).Where(part => !part.StartsWith(" data-single", StringComparison.Ordinal)).ToList();
        chains.Should().OnlyContain(part => part.Contains("<summary>Show as table</summary>", StringComparison.Ordinal));
        Lines(html).Should().ContainInOrder(
            "Show as table",
            "♻️ Replace module.network.azurerm_subnet.app | - |", "Start: name 🆔 snet-app → 🆔 snet-apps",
            "♻️ Replace module.app.azurerm_private_endpoint.sql | module.network.azurerm_subnet.app |", "gets a new subnet_id",
            "🔄 Change module.app.azurerm_private_dns_a_record.sql | module.app.azurerm_private_endpoint.sql |", "gets a new records, stays in place");
    }

    [Test]
    public void SensitiveEdit_StartsTheChain_WithoutItsValues()
    {
        var source = InsightPlans.Change("test_net.a", "replace", "{\"id\": \"1\", \"name\": \"SENTINEL-old\"}", "{\"name\": \"SENTINEL-new\"}", "{\"id\": true}", "{\"name\": true}", "{\"name\": true}", "[[\"name\"]]");

        var html = InsightPlans.RenderWithReferences([source, Result()], ("test_app.b", "net_id", "test_net.a.id"));

        Lines(html).Should().Contain("Start: name (sensitive) → (sensitive)");
        html.Should().NotContain("SENTINEL");
    }

    /// <summary>Instances whose edits differ only in a hidden value must not read differently from equal ones.</summary>
    [Test]
    public void InstancesWithSensitiveEdits_DoNotTellWhetherTheyAreEqual()
    {
        string Report(string second) => InsightPlans.SectionText(
            InsightPlans.RenderWithReferences(
                [Instance(0, "same"), Instance(1, second), Result()],
                ("test_app.b", "net_id", "test_net.a")),
            Section);

        Report("same").Should().Be(Report("other")).And.Contain("2 replaced instances").And.Contain("Start: name changes");

        static JsonObject Instance(int index, string name) => InsightPlans.Change(
            $"test_net.a[{index}]", "replace", "{\"id\": \"1\", \"name\": \"old\"}", $"{{\"name\": \"{name}\"}}", "{\"id\": true}", "{\"name\": true}", "{\"name\": true}", "[[\"name\"]]");
    }

    [Test]
    public void AddedResource_CanStartAChain()
    {
        var added = InsightPlans.Change("test_net.a", "create", null, "{\"name\": \"n\"}", "{\"id\": true}");
        var next = InsightPlans.Change("test_dns.d", "update", "{\"app\": \"1\"}", "{}", "{\"app\": true}");
        var app = Result();
        app["change"]!["after_unknown"]!["id"] = true;

        var lines = Lines(InsightPlans.RenderWithReferences([added, app, next], ("test_app.b", "net_id", "test_net.a.id"), ("test_dns.d", "app", "test_app.b.id")));

        lines.Should().ContainInOrder("1 added resource replaces 1 resource and changes 1 more", "➕ Add", "test_net a", "test_app b", "test_dns d");
    }

    [Test]
    public void LongChain_AndManyResults_StayReadable()
    {
        var changes = new List<JsonObject> { Source() };
        var references = new List<(string, string, string)>();
        for (var index = 0; index < 30; index++)
        {
            changes.Add(InsightPlans.Change($"test_app.w{index}", "replace", "{\"id\": \"1\", \"net_id\": \"1\"}", "{}", "{\"id\": true, \"net_id\": true}", replacePaths: "[[\"net_id\"]]"));
            references.Add(($"test_app.w{index}", "net_id", index < 20 ? "test_net.a.id" : $"test_app.w{index - 1}.id"));
        }

        var html = InsightPlans.RenderWithReferences(changes, [.. references]);

        Lines(html).Should().ContainInOrder("1 edit replaces 31 resources", "Show 9 more");
        html.Should().Contain("<ul class=\"chain\" data-rows>");
        html.Split(" id=\"rc-").Should().HaveCount(32, because: "every resource is drawn, also the ones that are folded");
    }

    /// <summary>
    /// Builds a replaced resource with an edit of its own and a new ID.
    /// </summary>
    private static JsonObject Source() => InsightPlans.Change(
        "test_net.a", "replace", "{\"id\": \"1\", \"name\": \"old\"}", "{\"name\": \"new\"}", "{\"id\": true}", replacePaths: "[[\"name\"]]");

    /// <summary>
    /// Builds a replaced resource with an edit of its own and two values that are known only after apply.
    /// </summary>
    private static JsonObject Net(string name) => InsightPlans.Change(
        $"test_net.{name}", "replace", "{\"id\": \"1\", \"key\": \"1\", \"name\": \"old\"}", "{\"name\": \"new\"}", "{\"id\": true, \"key\": true}", replacePaths: "[[\"name\"]]");

    /// <summary>
    /// Builds a resource that is replaced because of a new <c>net_id</c>.
    /// </summary>
    private static JsonObject Result() => InsightPlans.Change("test_app.b", "replace", "{\"net_id\": \"1\"}", "{}", "{\"net_id\": true}", replacePaths: "[[\"net_id\"]]");

    /// <summary>
    /// Renders a plan whose configuration has blocks.
    /// </summary>
    private static string RenderWithExpressions(IEnumerable<JsonObject> changes, string expressions)
    {
        var resources = JsonNode.Parse(expressions)!.AsObject().Select(resource => (JsonNode)new JsonObject
        {
            ["address"] = resource.Key,
            ["expressions"] = resource.Value!.DeepClone(),
        });
        var plan = new JsonObject
        {
            ["format_version"] = "1.2",
            ["terraform_version"] = "1.14.0",
            ["resource_changes"] = new JsonArray([.. changes]),
            ["configuration"] = new JsonObject { ["root_module"] = new JsonObject { ["resources"] = new JsonArray([.. resources]) } },
        };
        return HtmlTestSupport.Render(new Oocx.TfPlan2Md.Parsing.TerraformPlanParser().Parse(plan.ToJsonString()), mappingPath: null).Html;
    }

    /// <summary>
    /// Returns the lines of the section.
    /// </summary>
    private static string[] Lines(string html) => InsightPlans.SectionText(html, Section).Split('\n');

    /// <summary>
    /// Returns the lines after a heading, up to the next one.
    /// </summary>
    private static List<string> After(string[] lines, string heading)
    {
        lines.Should().Contain(heading);
        return lines.SkipWhile(line => line != heading).Skip(1)
            .TakeWhile(line => !(char.IsAsciiDigit(line[0]) && line.Contains(" edit", StringComparison.Ordinal)) && !line.StartsWith("Replaced, but", StringComparison.Ordinal))
            .ToList();
    }
}
